using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// The training loop: sessions of pitches with feedback after each one (pitch speed, spin and
    /// break; exit velocity, launch angle, bat speed, where on the bat; projected and measured
    /// distance; Statcast-style quality), target challenges, points for taking balls, and session
    /// statistics with a saved best score. Also starts/stops the "play for me" showcase.
    /// </summary>
    public class TrainingSession : MonoBehaviour
    {
        public enum State { Ready, Pitched, Batted, Result, Summary }
        public enum Difficulty { Easy, Normal, Pro }

        [Header("Systems")]
        public PitchingMachine Machine;
        public BallFlight Ball;
        public TrackedBat Bat;
        public FieldEnvironment Environment;
        public TrainerAudio Audio;
        public TrainerInput Input;

        [Header("Rig")]
        public Transform XROrigin;
        public Transform Head;

        [Header("Visuals")]
        public Material UnlitMaterial;
        public Renderer MachineLight;
        public LineRenderer StrikeZoneLines;
        public TrailRenderer Trail;
        public MeshFilter TargetWedge;
        public Transform ProjectedMarker;

        [Header("Session")]
        public int PitchesPerSession = 20;
        public bool AutoPitch = true;
        public bool ChallengeMode = true;
        public float ResultHoldTime = 2.0f;

        // Difficulty = hit assist. Easy/Normal slow both machine wheels (speed and spin scale together,
        // so the pitch still breaks the same) and widen the bat's hit zone. Pro is full MLB speed, real bat.
        public Difficulty Level = Difficulty.Easy;
        static readonly float[] SpeedScaleFor = { 0.70f, 0.85f, 1.00f };
        static readonly float[] HitZoneFor = { 0.06f, 0.03f, 0.00f };   // m of extra bat radius

        public State Current { get; private set; } = State.Ready;

        // ---------------------------------------------------------------- data
        public class HitResult
        {
            public ContactReport Contact;
            public float EvMph, LaunchAngle, Spray, BatSpeedMph, Smash;
            public float BackspinRpm, SidespinRpm;
            public float ProjectedFt, ProjectedHangTime;
            public bool Landed; public float CarryFt, HangTime, TotalFt, ApexFt;
            public string LandedOn;
            public bool Foul, HomeRun;
            public ContactQuality Quality;
            public Vector3 LandingPoint;
            public float ContactTime;
            public float CarryOrProjectedFt => Landed ? CarryFt : ProjectedFt;
        }

        struct Challenge
        {
            public string Name;
            public Func<HitResult, bool> Met;
            public float SprayMin, SprayMax, DistMin, DistMax; // wedge in pull-relative degrees (negative = pull side)
            public bool HasWedge;
        }

        Challenge[] challenges;
        int challengeIndex;
        Challenge activeChallenge;

        PitchInfo pitch;
        bool plateMeasured; float plateTime, plateSpeed; Vector3 platePos; bool wasStrike;
        float zoneBottom = 0.5f, zoneTop = 1.05f;
        HitResult hit;
        float stateTime, restTimer;
        int beepsPlayed;

        // session stats
        int pitchNo, swings, contacts, hitsResolved, barrels, hardHit, takesCorrect, score, streak;
        float sumEv, maxEv, maxDistFt;
        int bestScore;
        readonly List<string> history = new List<string>();
        readonly List<GameObject> markers = new List<GameObject>();
        readonly List<GameObject> pitchDots = new List<GameObject>();
        WorldPanel lastLandingLabel;

        WorldPanel pitchPanel, resultPanel, sessionPanel, helpPanel;
        string lastPitchText = "", lastResultText = "";
        static readonly Color PanelColor = new Color(0.03f, 0.06f, 0.1f, 0.85f);
        Color resultTint = PanelColor;

        // "play for me"
        ShowcasePlayer showcase;
        int savedPitchesPerSession; bool savedChallengeMode, savedAutoPitch;

        Hand OffHand => Bat.BatHand == Hand.Right ? Hand.Left : Hand.Right;
        float PullSign => Bat.BatHand == Hand.Right ? -1f : 1f; // right-handed batters pull to left field (negative spray)
        float BatterX => Bat.BatHand == Hand.Right ? -0.85f : 0.85f;

        // ---------------------------------------------------------------- setup
        void Start()
        {
            bestScore = PlayerPrefs.GetInt("bt_best", 0);
            showcase = gameObject.AddComponent<ShowcasePlayer>();
            showcase.Machine = Machine; showcase.Bat = Bat; showcase.Environment = Environment;
            LoadSettings();
            BuildChallenges();
            BuildPanels();
            Bat.Contact += OnContact;
            Ball.Bounced += OnBounce;
            Environment.Changed += RefreshPanels;
            PlaceBatter();
            ApplyDifficulty();
            StartSession();
        }

        void BuildChallenges()
        {
            challenges = new[]
            {
                new Challenge { Name = "Barrel it (98+ mph, ideal launch angle)", Met = h => h.Quality == ContactQuality.Barrel },
                new Challenge { Name = "Line drive up the middle", Met = h => !h.Foul && h.LaunchAngle >= 10f && h.LaunchAngle <= 25f && Mathf.Abs(h.Spray) <= 15f,
                                HasWedge = true, SprayMin = -15f, SprayMax = 15f, DistMin = 30f, DistMax = 95f },
                new Challenge { Name = "Pull it into the gap (200 ft+)", Met = h => !h.Foul && PullAngle(h.Spray) <= -15f && PullAngle(h.Spray) >= -38f && h.CarryOrProjectedFt >= 200f,
                                HasWedge = true, SprayMin = -38f, SprayMax = -15f, DistMin = 61f, DistMax = 115f },
                new Challenge { Name = "Go the other way", Met = h => !h.Foul && PullAngle(h.Spray) >= 12f && PullAngle(h.Spray) <= 45f && h.LaunchAngle > 0f,
                                HasWedge = true, SprayMin = 12f, SprayMax = 45f, DistMin = 25f, DistMax = 105f },
                new Challenge { Name = "Hard-hit ball (95+ mph)", Met = h => !h.Foul && h.EvMph >= 95f },
                new Challenge { Name = "Drive it 350 ft+", Met = h => !h.Foul && h.CarryOrProjectedFt >= 350f,
                                HasWedge = true, SprayMin = -45f, SprayMax = 45f, DistMin = 106.7f, DistMax = 125f },
            };
        }

        float PullAngle(float spray) => spray * -PullSign; // pull-relative angle: negative = pull side for either hand

        void BuildPanels()
        {
            Transform ui = new GameObject("UI").transform;
            ui.SetParent(transform, false);
            Vector3 eye = new Vector3(BatterX, 1.6f, 0.25f);
            float s = Bat.BatHand == Hand.Right ? 1f : -1f;
            // Three compact boards either side of the pitch line, kept low so the ball's flight stays
            // in view, plus a small controls card on the ground by the plate.
            sessionPanel = WorldPanel.Create("SessionPanel", ui, new Vector3(-4.0f * s, 1.5f, 6.2f), eye, new Vector2(4.2f, 1.35f), 50, "SESSION");
            pitchPanel = WorldPanel.Create("PitchPanel", ui, new Vector3(4.0f * s, 2.6f, 7.2f), eye, new Vector2(4.0f, 1.05f), 50, "PITCH");
            resultPanel = WorldPanel.Create("ResultPanel", ui, new Vector3(3.0f * s, 1.05f, 4.0f), eye, new Vector2(3.0f, 1.25f), 40, "RESULT");
            helpPanel = WorldPanel.Create("HelpPanel", ui, new Vector3(1.0f * s, 0.32f, -1.1f), eye, new Vector2(2.1f, 0.85f), 22, "CONTROLS");
            helpPanel.transform.rotation *= Quaternion.Euler(55f, 0f, 0f);
        }

        void PlaceBatter()
        {
            if (XROrigin == null) return;
            // Stand in the batter's box facing the plate; the pitcher is over the front shoulder.
            XROrigin.position = new Vector3(BatterX, 0f, 0.3f);
            XROrigin.rotation = Quaternion.Euler(0f, Bat.BatHand == Hand.Right ? 90f : -90f, 0f);
        }

        void SwapHands()
        {
            Bat.SetHand(OffHand);
            PlaceBatter();
            Destroy(sessionPanel.transform.parent.gameObject);
            BuildPanels();
            UpdateTargetVisual();
            RefreshPanels();
        }

        void ApplyDifficulty()
        {
            Machine.SpeedScale = SpeedScaleFor[(int)Level];
            Bat.HitZoneBonus = showcase.Active ? 0f : HitZoneFor[(int)Level];   // the showcase swings the real bat
            Machine.Prepare();
        }

        // ---------------------------------------------------------------- saved settings
        // The player's choices are kept between sessions and between app launches (PlayerPrefs).
        void LoadSettings()
        {
            Machine.PitchIndex = Mathf.Clamp(PlayerPrefs.GetInt("bt_pitch", Machine.PitchIndex), 0, PitchingMachine.Pitches.Length - 1);
            Machine.SpeedOffsetMph = PlayerPrefs.GetFloat("bt_speed", Machine.SpeedOffsetMph);
            Machine.RandomMix = PlayerPrefs.GetInt("bt_mix", Machine.RandomMix ? 1 : 0) == 1;
            AutoPitch = PlayerPrefs.GetInt("bt_autofeed", AutoPitch ? 1 : 0) == 1;
            ChallengeMode = PlayerPrefs.GetInt("bt_targets", ChallengeMode ? 1 : 0) == 1;
            Level = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt("bt_level", (int)Level), 0, 2);
            Environment.PresetIndex = PlayerPrefs.GetInt("bt_weather", Environment.PresetIndex);
            Bat.SetHand((Hand)PlayerPrefs.GetInt("bt_hand", (int)Bat.BatHand));
        }

        void SaveSettings()
        {
            PlayerPrefs.SetInt("bt_pitch", Machine.PitchIndex);
            PlayerPrefs.SetFloat("bt_speed", Machine.SpeedOffsetMph);
            PlayerPrefs.SetInt("bt_mix", Machine.RandomMix ? 1 : 0);
            PlayerPrefs.SetInt("bt_autofeed", AutoPitch ? 1 : 0);
            PlayerPrefs.SetInt("bt_targets", ChallengeMode ? 1 : 0);
            PlayerPrefs.SetInt("bt_level", (int)Level);
            PlayerPrefs.SetInt("bt_weather", Environment.PresetIndex);
            PlayerPrefs.SetInt("bt_hand", (int)Bat.BatHand);
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- session flow
        public void StartSession()
        {
            pitchNo = swings = contacts = hitsResolved = barrels = hardHit = takesCorrect = score = streak = 0;
            sumEv = maxEv = maxDistFt = 0f;
            history.Clear();
            foreach (var m in markers) Destroy(m);
            markers.Clear();
            foreach (var d in pitchDots) Destroy(d);
            pitchDots.Clear();
            challengeIndex = UnityEngine.Random.Range(0, challenges.Length);
            lastResultText = showcase.Active ? "Watch: the bat swings by itself." : "Get in your stance.\nThe machine feeds a pitch every few seconds.";
            resultTint = PanelColor;
            NextPitch();
        }

        void NextPitch()
        {
            if (pitchNo >= PitchesPerSession) { EndSession(); return; }
            activeChallenge = challenges[challengeIndex % challenges.Length];
            challengeIndex++;
            if (showcase.Active) showcase.SetupRep(pitchNo);
            Machine.Prepare();
            UpdateTargetVisual();
            SetState(State.Ready);
            beepsPlayed = 0;
            hit = null;
            if (ProjectedMarker) ProjectedMarker.gameObject.SetActive(false);
            RefreshPanels();
        }

        void EndSession()
        {
            if (showcase.Active) StopShowcase();
            else if (score > bestScore)
            {
                bestScore = score;
                PlayerPrefs.SetInt("bt_best", bestScore);
                PlayerPrefs.Save();
            }
            SetState(State.Summary);
            if (TargetWedge) TargetWedge.gameObject.SetActive(false);
            RefreshPanels();
        }

        void SetState(State s) { Current = s; stateTime = Time.time; }

        void FirePitch()
        {
            UpdateStrikeZone();
            Vector3 target = showcase.Active ? showcase.Target(zoneBottom, zoneTop) : Machine.ChooseTarget(zoneBottom, zoneTop);
            Bat.ResetSwingTracking();
            pitch = Machine.Fire(target);
            plateMeasured = false;
            pitchNo++;
            if (Trail) { Trail.Clear(); Trail.startColor = Color.white; Trail.endColor = new Color(1, 1, 1, 0); }
            SetMachineLight(new Color(0.2f, 0.2f, 0.2f));
            SetState(State.Pitched);
            lastPitchText = PitchSummary();
            RefreshPanels();
        }

        // ---------------------------------------------------------------- "play for me"
        void StartShowcase()
        {
            savedPitchesPerSession = PitchesPerSession; savedChallengeMode = ChallengeMode; savedAutoPitch = AutoPitch;
            PitchesPerSession = showcase.RepCount;
            ChallengeMode = false;
            AutoPitch = true;
            showcase.Begin();
            StartSession();
        }

        void StopShowcase()
        {
            showcase.End();
            PitchesPerSession = savedPitchesPerSession; ChallengeMode = savedChallengeMode; AutoPitch = savedAutoPitch;
            ApplyDifficulty();   // puts the hit zone back
        }

        // ---------------------------------------------------------------- per frame
        void Update()
        {
            HandleInput();
            float t = Time.time - stateTime;
            switch (Current)
            {
                case State.Ready:
                    if (AutoPitch) RunCountdown(t);
                    break;
                case State.Pitched:
                    Vector3 p = Ball.transform.position;
                    if (p.z < -1f || t > 4f || (p.y < 0.1f && p.z < 1f && t > 1f)) ResolveNoContact();
                    break;
                case State.Batted:
                    TrackBattedBall(t);
                    break;
                case State.Result:
                    if (t > ResultHoldTime) NextPitch();
                    break;
            }
        }

        /// <summary>Red light for 1 s, three amber beeps 0.6 s apart, then a green "go" beep and the pitch.</summary>
        void RunCountdown(float t)
        {
            const float firstBeep = 1f, gap = 0.6f;
            if (t < firstBeep) { SetMachineLight(new Color(0.6f, 0.05f, 0.05f)); return; }
            int due = Mathf.FloorToInt((t - firstBeep) / gap) + 1;
            while (beepsPlayed < due && beepsPlayed < 4)
            {
                beepsPlayed++;
                bool go = beepsPlayed == 4;
                Audio?.Countdown(go);
                SetMachineLight(go ? new Color(0.1f, 1f, 0.2f) : new Color(1f, 0.65f, 0.05f));
            }
            if (beepsPlayed >= 4) FirePitch();
        }

        /// <summary>Measures where and when the pitch crosses the front of the plate.</summary>
        void FixedUpdate()
        {
            if (Current != State.Pitched || plateMeasured || Ball.Body.isKinematic) return;
            Vector3 p = Ball.Body.position;
            float plateZ = PitchingMachine.PlateFrontZ;
            if (p.z > plateZ) return;

            Vector3 v = Ball.Body.linearVelocity;
            float sinceCrossing = Mathf.Clamp((plateZ - p.z) / Mathf.Max(1e-3f, -v.z), 0f, Time.fixedDeltaTime);
            platePos = p - v * sinceCrossing;
            plateTime = Time.fixedTime - sinceCrossing - pitch.ReleaseTime;
            plateSpeed = v.magnitude;
            plateMeasured = true;
            float halfW = BaseballSpec.PlateHalfWidth + BaseballSpec.BallRadius;
            wasStrike = Mathf.Abs(platePos.x) <= halfW && platePos.y >= zoneBottom - BaseballSpec.BallRadius && platePos.y <= zoneTop + BaseballSpec.BallRadius;
            AddPitchDot(platePos, wasStrike);
            lastPitchText = PitchSummary();
            RefreshPanels();
        }

        // ---------------------------------------------------------------- contact
        void OnContact(ContactReport c)
        {
            if (Current != State.Pitched) return;
            Vector3 v = c.BallVelocityOut;
            hit = new HitResult { Contact = c, ContactTime = Time.time };
            hit.EvMph = v.magnitude * BaseballSpec.MsToMph;
            hit.LaunchAngle = Mathf.Asin(Mathf.Clamp(v.y / Mathf.Max(1e-3f, v.magnitude), -1f, 1f)) * Mathf.Rad2Deg;
            hit.Spray = FieldGeometry.Spray(v);
            hit.BatSpeedMph = c.SweetSpotSpeed * BaseballSpec.MsToMph;
            hit.Smash = c.SweetSpotSpeed > 1f ? v.magnitude / c.SweetSpotSpeed : 0f;

            // Split the spin into backspin (lifts the ball) and sidespin (curves it).
            Vector3 dir = v.normalized;
            Vector3 backAxis = Vector3.Cross(dir, Vector3.up);
            if (backAxis.sqrMagnitude > 1e-4f)
            {
                backAxis.Normalize();
                hit.BackspinRpm = Vector3.Dot(c.BallSpinOut, backAxis) * BaseballSpec.RadsToRpm;
                hit.SidespinRpm = Mathf.Abs(Vector3.Dot(c.BallSpinOut, Vector3.Cross(backAxis, dir))) * BaseballSpec.RadsToRpm;
            }

            // Projected landing with the same flight model (what a radar would show at contact).
            var s0 = new BallState { Position = Ball.Body.position, Velocity = v, Spin = c.BallSpinOut };
            if (TrajectorySimulator.ToGround(s0, Time.fixedDeltaTime, Environment.Air, out BallState land, out _))
            {
                hit.ProjectedFt = FieldGeometry.HorizontalDistance(land.Position) * BaseballSpec.MToFt;
                hit.ProjectedHangTime = land.Time;
                if (ProjectedMarker && hit.LaunchAngle > 0f)
                {
                    ProjectedMarker.position = new Vector3(land.Position.x, 0.02f, land.Position.z);
                    ProjectedMarker.gameObject.SetActive(true);
                }
            }
            hit.ApexFt = Ball.Body.position.y * BaseballSpec.MToFt;
            if (!plateMeasured) lastPitchText = PitchSummary();
            swings++; contacts++;
            if (Trail) { Trail.startColor = new Color(1f, 0.55f, 0.1f); Trail.endColor = new Color(1f, 0.55f, 0.1f, 0f); }
            SetState(State.Batted);
            restTimer = 0f;
            lastResultText = ContactSummary(false);
            RefreshPanels();
        }

        void OnBounce(SurfaceKind surface, Vector3 point, float speed)
        {
            if (Current != State.Batted || hit == null || hit.Landed) return;
            hit.Landed = true;
            hit.LandingPoint = point;
            hit.CarryFt = FieldGeometry.HorizontalDistance(point) * BaseballSpec.MToFt;
            hit.HangTime = Time.time - hit.ContactTime;
            hit.LandedOn = surface.DisplayName();
            if (point.z < 0f || Mathf.Abs(FieldGeometry.Spray(point)) > FieldGeometry.FoulAngle) hit.Foul = true;
            lastResultText = ContactSummary(false);
            RefreshPanels();
        }

        void TrackBattedBall(float t)
        {
            Vector3 p = Ball.transform.position;
            hit.ApexFt = Mathf.Max(hit.ApexFt, p.y * BaseballSpec.MToFt);
            float spray = FieldGeometry.Spray(p);
            if (!hit.Landed && !hit.HomeRun && Mathf.Abs(spray) <= FieldGeometry.FoulAngle &&
                FieldGeometry.HorizontalDistance(p) > FieldGeometry.FenceDistance(spray) && p.y > FieldGeometry.FenceHeight)
                hit.HomeRun = true;

            restTimer = Ball.Body.linearVelocity.magnitude < 0.3f ? restTimer + Time.deltaTime : 0f;
            bool done = restTimer > 0.4f || t > 12f || FieldGeometry.HorizontalDistance(p) > 160f || p.y < -5f
                        || (hit.Landed && hit.Foul && t > hit.HangTime + 1.0f)
                        || (hit.Landed && hit.HomeRun && t > hit.HangTime + 0.5f)
                        || (p.z < -1.5f && Ball.Body.linearVelocity.z < 0f && t > 0.5f); // foul back into the net
            if (done) ResolveHit();
        }

        void ResolveHit()
        {
            Vector3 p = Ball.transform.position;
            hit.TotalFt = FieldGeometry.HorizontalDistance(p) * BaseballSpec.MToFt;
            if (!hit.Landed)
            {
                // still in the air or out of the park: use the projection for carry
                hit.CarryFt = hit.ProjectedFt;
                hit.HangTime = hit.ProjectedHangTime;
                hit.LandingPoint = p;
                if (p.z < 0f) hit.Foul = true;
            }
            if (Mathf.Abs(hit.Spray) > FieldGeometry.FoulAngle + 5f) hit.Foul = true;
            hit.Quality = HitClassifier.Classify(hit.EvMph, hit.LaunchAngle, hit.Foul);

            int pts = HitClassifier.Points(hit.Quality);
            bool met = ChallengeMode && activeChallenge.Met(hit);
            if (met) pts += 50;
            if (hit.HomeRun && !hit.Foul) pts += 25;
            bool hard = !hit.Foul && hit.EvMph >= 95f;
            streak = hard ? streak + 1 : 0;
            if (streak >= 2) pts += 10 * (streak - 1);
            score += pts;

            sumEv += hit.EvMph;
            hitsResolved++;
            maxEv = Mathf.Max(maxEv, hit.EvMph);
            if (!hit.Foul) maxDistFt = Mathf.Max(maxDistFt, hit.CarryFt);
            if (hit.Quality == ContactQuality.Barrel) barrels++;
            if (hard) hardHit++;

            if (!hit.Foul && hit.Landed && hit.CarryFt > 60f) AddLandingMarker(hit);
            Audio?.Chime(met || hit.Quality == ContactQuality.Barrel, Ball.transform.position);

            string tag = hit.HomeRun && !hit.Foul ? "HOME RUN" : HitClassifier.Label(hit.Quality);
            history.Insert(0, $"#{pitchNo} {pitch.Type.Short}  {hit.EvMph:0} mph  {hit.CarryFt:0} ft  {tag}  +{pts}");
            lastResultText = ContactSummary(true) + $"\n<b>+{pts} pts</b>{(met ? "  <color=#7CFC00>target met</color>" : "")}";
            resultTint = Color.Lerp(PanelColor, HitClassifier.ColorOf(hit.Quality) * 0.45f, 0.5f);
            resultTint.a = 0.88f;
            SetState(State.Result);
            RefreshPanels();
        }

        void ResolveNoContact()
        {
            var miss = Bat.GetMiss();
            bool swung = miss.PeakBatSpeed > 18f; // > 40 mph at the sweet spot counts as a swing
            int pts = 0;
            var sb = new StringBuilder();
            if (swung)
            {
                swings++; streak = 0;
                sb.Append("<b><color=#FF6060>Swing and miss</color></b>\n");
                if (miss.Gap < 0.6f)
                    sb.Append($"Missed by {miss.Gap * 100f:0} cm" + miss.Side switch
                    {
                        MissSide.Above => ", ball ABOVE the bat\n",
                        MissSide.Below => ", ball BELOW the bat\n",
                        _ => "\n"                       // the bat wasn't in the ball's path: timing (next line)
                    });
                if (!float.IsNaN(miss.TimingMs)) sb.Append($"{(miss.TimingMs > 0 ? "LATE" : "EARLY")} by {Mathf.Abs(miss.TimingMs):0} ms\n");
                if (!wasStrike) sb.Append("That pitch was a ball - lay off it.\n");
                history.Insert(0, $"#{pitchNo} {pitch.Type.Short}  swing and miss");
            }
            else
            {
                if (!wasStrike) { pts = 15; takesCorrect++; sb.Append("<b><color=#7CFC00>Good take - ball</color></b>\n"); }
                else sb.Append("<b><color=#FFB040>Called strike</color></b> - that one was hittable.\n");
                history.Insert(0, $"#{pitchNo} {pitch.Type.Short}  taken, {(wasStrike ? "strike" : "ball")}{(pts > 0 ? "  +15" : "")}");
            }
            score += pts;
            Audio?.Chime(pts > 0, Ball.transform.position);
            lastResultText = sb + (pts > 0 ? $"\n<b>+{pts} pts</b>" : "");
            resultTint = PanelColor;
            SetState(State.Result);
            RefreshPanels();
        }

        // ---------------------------------------------------------------- input
        // Everything used between pitches is on the bat controller, so it can be held with both hands
        // and the other controller put down. The other controller has the rarely used options.
        void HandleInput()
        {
            if (Input == null) return;
            Hand off = OffHand, bat = Bat.BatHand;
            bool ballInPlay = Current == State.Pitched || Current == State.Batted;

            if (Input.Pressed(off, ControllerButton.Grip))
            {
                if (showcase.Active) { StopShowcase(); StartSession(); }
                else StartShowcase();
            }
            if (showcase.Active) return;   // the showcase drives everything else until it ends

            bool changed = false;
            // Other hand. "Switch sides" moves the bat to this controller.
            if (Input.Pressed(off, ControllerButton.Primary) && !ballInPlay) { SwapHands(); changed = true; }
            if (Input.Pressed(off, ControllerButton.Secondary)) StartSession();
            if (Input.Pressed(off, ControllerButton.StickClick)) { ChallengeMode = !ChallengeMode; UpdateTargetVisual(); changed = true; }

            // Bat hand. Ignored while the ball is in play, so a button squeezed during the swing changes nothing.
            int fx = Input.StickFlick(bat, 0), fy = Input.StickFlick(bat, 1);
            if (!ballInPlay)
            {
                if (Input.Pressed(bat, ControllerButton.Trigger))
                {
                    if (Current == State.Summary) StartSession();
                    else if (Current == State.Ready) FirePitch();
                }
                if (Input.Pressed(bat, ControllerButton.Primary))
                {
                    Machine.RandomMix = false;
                    Machine.PitchIndex = (Machine.PitchIndex + 1) % PitchingMachine.Pitches.Length;
                    Machine.Prepare();
                    changed = true;
                }
                if (Input.Pressed(bat, ControllerButton.Secondary)) { Environment.PresetIndex++; changed = true; }
                if (fx != 0) { Machine.SpeedOffsetMph = Mathf.Clamp(Machine.SpeedOffsetMph + 2f * fx, -30f, 12f); Machine.Prepare(); changed = true; }
                if (fy > 0) { AutoPitch = !AutoPitch; changed = true; }
                if (fy < 0) { Machine.RandomMix = !Machine.RandomMix; changed = true; }
                if (Input.Pressed(bat, ControllerButton.StickClick))
                {
                    Level = (Difficulty)(((int)Level + 1) % 3);
                    ApplyDifficulty();
                    changed = true;
                }
            }

            if (changed)
            {
                SaveSettings();
                RefreshPanels();
            }
        }

        // ---------------------------------------------------------------- feedback text
        string PitchSummary()
        {
            var p = pitch;
            var sb = new StringBuilder();
            sb.Append($"<b>{p.Type.Name}</b>  {p.ReleaseVel.magnitude * BaseballSpec.MsToMph:0} mph · {p.Spin.magnitude * BaseballSpec.RadsToRpm:0} rpm @ {ClockString(p.Type.TiltClock)}\n");
            sb.Append($"Wheels {p.TopWheelRpm:0} / {p.BottomWheelRpm:0} rpm\n");
            if (plateMeasured)
            {
                Vector3 brk = platePos - p.NoSpinPlatePos;
                sb.Append($"Plate {plateSpeed * BaseballSpec.MsToMph:0} mph in {plateTime:0.00} s · break {brk.y * BaseballSpec.MToIn:+0;-0} / {brk.x * BaseballSpec.MToIn:+0;-0} in\n");
                sb.Append(wasStrike ? "<color=#7CFC00>STRIKE</color>" : "<color=#FF7070>BALL</color>");
            }
            else
            {
                Vector3 brk = p.PredictedPlatePos - p.NoSpinPlatePos;
                sb.Append($"Plate in {p.PredictedTimeToPlate:0.00} s · break {brk.y * BaseballSpec.MToIn:+0;-0} / {brk.x * BaseballSpec.MToIn:+0;-0} in");
            }
            return sb.ToString();
        }

        static string ClockString(float clock)
        {
            int h = Mathf.FloorToInt(clock), m = Mathf.RoundToInt((clock - h) * 60f);
            if (m == 60) { h++; m = 0; }
            if (h == 0) h = 12;
            return $"{h}:{m:00}";
        }

        string ContactSummary(bool final)
        {
            var h = hit;
            var sb = new StringBuilder();
            if (final) sb.Append($"<b><size=52>{(h.HomeRun && !h.Foul ? "HOME RUN!" : HitClassifier.Label(h.Quality))}</size></b>\n");
            sb.Append($"Exit <b>{h.EvMph:0} mph</b> · Launch <b>{h.LaunchAngle:0}°</b> · Spray {h.Spray:+0;-0}°\n");
            sb.Append($"Bat {h.BatSpeedMph:0} mph · Smash {h.Smash:0.00} · q {h.Contact.CollisionEfficiency:0.00}\n");
            sb.Append($"Contact {SweetSpotBar(h.Contact.DistanceFromSweetSpot)} {h.Contact.DistanceFromSweetSpot * 100f:+0;-0} cm · e {h.Contact.Cor:0.00}\n");
            sb.Append($"Spin {h.BackspinRpm:0} back · {h.SidespinRpm:0} side\n");
            if (!h.Landed) sb.Append($"Projected {h.ProjectedFt:0} ft · {h.ProjectedHangTime:0.0} s");
            else sb.Append($"Carry <b>{h.CarryFt:0} ft</b> · {h.HangTime:0.0} s · {h.LandedOn}{(h.Foul ? " · FOUL" : "")}");
            if (final) sb.Append($"\nRolled to {h.TotalFt:0} ft · apex {h.ApexFt:0} ft");
            return sb.ToString();
        }

        /// <summary>[··|··●··]: where on the bat the ball was hit; | = sweet spot, one dot ~3 cm, handle on the left.</summary>
        static string SweetSpotBar(float d)
        {
            const int half = 6;
            int i = Mathf.Clamp(Mathf.RoundToInt(d / 0.03f), -half, half);
            var chars = new char[half * 2 + 1];
            for (int k = 0; k < chars.Length; k++) chars[k] = k == half ? '|' : '·';
            chars[i + half] = '●';
            return "[" + new string(chars) + "]";
        }

        void RefreshPanels()
        {
            if (sessionPanel == null) return;

            var s = new StringBuilder();
            s.Append(Current == State.Summary ? "<b>Session complete!</b>  " : $"Pitch <b>{pitchNo}/{PitchesPerSession}</b> · ");
            s.Append($"Score <b>{score}</b> · Best {bestScore}\n");
            s.Append($"<size=40>{Level} · {Environment.Current.Name}</size>\n");
            float contactPct = swings > 0 ? 100f * contacts / swings : 0f;
            s.Append($"Contact {contactPct:0}% · Avg EV {(hitsResolved > 0 ? sumEv / hitsResolved : 0):0} mph · Barrels {barrels}\n");
            if (Current == State.Summary)
                s.Append($"Max EV {maxEv:0} mph · Hard-hit {hardHit} · Longest {maxDistFt:0} ft · Good takes {takesCorrect}\n<color=#7CFC00>Trigger: new session</color>\n");
            else if (showcase.Active) s.Append($"<color=#7CFC00>PLAY FOR ME: {showcase.CurrentLabel}</color>\n");
            else if (ChallengeMode) s.Append($"<color=#7CFC00>TARGET: {activeChallenge.Name}</color>\n");
            for (int i = 0; i < Mathf.Min(2, history.Count); i++) s.Append($"<size=36>{history[i]}</size>\n");
            sessionPanel.Set("SESSION", s.ToString());

            pitchPanel.Set("PITCH", Current == State.Ready || Current == State.Summary
                ? $"Next: <b>{Machine.CurrentType.Name}</b> · {Machine.CurrentType.SpeedMph:0} mph{(Machine.RandomMix ? " (random mix)" : "")}\n" +
                  (AutoPitch ? "Auto-feed on" : "Trigger to pitch")
                : lastPitchText);

            resultPanel.Set("RESULT", lastResultText);
            resultPanel.Tint(resultTint);

            string offP = OffHand == Hand.Left ? "X" : "A", offS = OffHand == Hand.Left ? "Y" : "B";
            string batP = Bat.BatHand == Hand.Left ? "X" : "A", batS = Bat.BatHand == Hand.Left ? "Y" : "B";
            helpPanel.Set("CONTROLS",
                $"<b>Bat hand</b>: trigger pitch · {batP} pitch type · {batS} weather · stick click difficulty\n" +
                $"stick ◄► speed · ▲ auto-feed · ▼ random mix\n" +
                $"<b>Other hand</b>: grip <b>play for me</b> · {offP} switch sides · {offS} new session · click targets");
        }

        // ---------------------------------------------------------------- visuals
        void UpdateStrikeZone()
        {
            float eye = Head != null && XROrigin != null ? Mathf.Clamp(Head.position.y - XROrigin.position.y, 1.2f, 2.0f) : 1.65f;
            // Rule-book zone (below the kneecap up to midway between belt and shoulders) for a batter in
            // stance: about 0.29 and 0.62 of standing eye height.
            zoneBottom = 0.29f * eye;
            zoneTop = 0.62f * eye;
            if (StrikeZoneLines)
            {
                float hw = BaseballSpec.PlateHalfWidth, z = PitchingMachine.PlateFrontZ;
                StrikeZoneLines.positionCount = 5;
                StrikeZoneLines.SetPositions(new[]
                {
                    new Vector3(-hw, zoneBottom, z), new Vector3(hw, zoneBottom, z), new Vector3(hw, zoneTop, z),
                    new Vector3(-hw, zoneTop, z), new Vector3(-hw, zoneBottom, z)
                });
            }
        }

        void AddPitchDot(Vector3 p, bool strike)
        {
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.name = "PitchDot";
            dot.transform.position = p;
            dot.transform.localScale = Vector3.one * (2f * BaseballSpec.BallRadius);
            var r = dot.GetComponent<Renderer>();
            r.sharedMaterial = new Material(UnlitMaterial);
            SetBaseColor(r.sharedMaterial, strike ? new Color(0.3f, 1f, 0.3f) : new Color(1f, 0.3f, 0.3f));
            pitchDots.Add(dot);
            while (pitchDots.Count > 5) { Destroy(pitchDots[0]); pitchDots.RemoveAt(0); }
        }

        /// <summary>Coloured disc and distance label where the ball landed; older labels shrink to just the distance.</summary>
        void AddLandingMarker(HitResult h)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(m.GetComponent<Collider>());
            m.name = "Landing";
            m.transform.position = new Vector3(h.LandingPoint.x, 0.005f, h.LandingPoint.z);
            m.transform.localScale = new Vector3(1.2f, 0.005f, 1.2f);
            var r = m.GetComponent<Renderer>();
            r.sharedMaterial = new Material(UnlitMaterial);
            SetBaseColor(r.sharedMaterial, HitClassifier.ColorOf(h.Quality));
            GroundLayers.DrawAsGroundLayer(r.sharedMaterial, GroundLayers.DecalQueue);   // on top of the ground, never flickering
            markers.Add(m);

            if (lastLandingLabel != null)
            {
                lastLandingLabel.Set(null, "");
                lastLandingLabel.transform.localScale *= 0.6f;
            }
            // Scaled with distance so it looks the same size wherever the ball landed.
            float k = Mathf.Clamp(FieldGeometry.HorizontalDistance(h.LandingPoint) / 25f, 0.6f, 4f);
            var label = WorldPanel.Create("LandingLabel", null, m.transform.position + Vector3.up * (0.9f * k),
                new Vector3(BatterX, 1.6f, 0.25f), new Vector2(1.6f, 0.62f), 44, "");
            label.Set($"{h.CarryFt:0} ft", $"{h.EvMph:0} mph · {h.LaunchAngle:0}°");
            label.Tint(new Color(0, 0, 0, 0.35f));
            label.transform.localScale *= k;
            lastLandingLabel = label;
            markers.Add(label.gameObject);
        }

        void UpdateTargetVisual()
        {
            if (TargetWedge == null) return;
            bool show = ChallengeMode && activeChallenge.HasWedge && Current != State.Summary;
            TargetWedge.gameObject.SetActive(show);
            if (!show) return;
            // convert pull-relative angles to field spray angles for this batter
            float a0 = activeChallenge.SprayMin, a1 = activeChallenge.SprayMax;
            if (PullSign > 0f) { float t = a0; a0 = -a1; a1 = -t; }
            TargetWedge.sharedMesh = WedgeMesh(a0, a1, activeChallenge.DistMin, activeChallenge.DistMax);
        }

        static Mesh WedgeMesh(float a0, float a1, float r0, float r1)
        {
            const int seg = 24;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)seg) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * r0 + Vector3.up * 0.03f);
                v.Add(d * r1 + Vector3.up * 0.03f);
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            var m = new Mesh { name = "TargetWedge" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        void SetMachineLight(Color c)
        {
            if (MachineLight != null) SetBaseColor(MachineLight.material, c);
        }

        static void SetBaseColor(Material m, Color c) => m.SetColor("_BaseColor", c);   // URP Unlit colour
    }
}
