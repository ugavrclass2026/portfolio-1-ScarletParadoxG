using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// The training loop: rounds of pitches with per-rep feedback (pitch speed/spin/break and time to
    /// plate, exit velocity, launch angle, bat speed, sweet-spot distance, projected and measured
    /// distance, Statcast-style quality), per-pitch target challenges, plate-discipline scoring for
    /// takes, and session statistics with a persistent best score.
    /// </summary>
    public class TrainingSession : MonoBehaviour
    {
        public enum State { Idle, Ready, Pitched, Batted, Result, Summary }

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
        public Material TransparentMaterial;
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
        public enum Difficulty { Easy, Normal, Pro }
        public Difficulty Level = Difficulty.Easy;
        static readonly float[] SpeedScaleFor = { 0.70f, 0.85f, 1.00f };
        static readonly float[] HitZoneFor = { 0.06f, 0.03f, 0.00f };   // m of extra barrel radius

        void ApplyDifficulty()
        {
            Machine.SpeedScale = SpeedScaleFor[(int)Level];
            Bat.HitZoneBonus = HitZoneFor[(int)Level];
            Machine.Prepare();
        }

        public State Current { get; private set; } = State.Idle;

        // ---------------------------------------------------------------- data
        public class HitResult
        {
            public ContactReport Contact;
            public float EvMph, LaunchAngle, Spray, BatSpeedMph, Smash;
            public float BackspinRpm, SidespinRpm; public string CurveDir;
            public float ProjectedFt, ProjectedHangTime, ProjectedApexFt;
            public bool Landed; public float CarryFt, HangTime, TotalFt, ApexFt;
            public string LandedOn;
            public bool Foul, HomeRun;
            public ContactQuality Quality;
            public Vector3 LandingPoint;
            public float ContactTime;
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
        float stateTime;
        float restTimer;
        int countdownStep;

        // session stats
        int pitchNo, swings, contacts, hitsResolved, whiffs, barrels, hardHit, takesCorrect, score, streak;
        float sumEv, maxEv, maxDistFt;
        int bestScore;
        readonly List<string> history = new List<string>();
        readonly List<GameObject> markers = new List<GameObject>();
        readonly List<GameObject> pitchDots = new List<GameObject>();

        WorldPanel pitchPanel, resultPanel, sessionPanel, helpPanel;
        string lastPitchText = "", lastResultText = "";
        Color resultTint = new Color(0.03f, 0.06f, 0.1f, 0.82f);

        Hand OffHand => Bat.BatHand == Hand.Right ? Hand.Left : Hand.Right;
        float PullSign => Bat.BatHand == Hand.Right ? -1f : 1f; // RHB pulls to left field (negative spray)

        // ---------------------------------------------------------------- setup
        void Start()
        {
            try { bestScore = PlayerPrefs.GetInt("bt_best", 0); } catch { bestScore = 0; }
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
                new Challenge { Name = "Line drive up the middle (10-25°, ±15°)", Met = h => !h.Foul && h.LaunchAngle >= 10f && h.LaunchAngle <= 25f && Mathf.Abs(h.Spray) <= 15f,
                                HasWedge = true, SprayMin = -15f, SprayMax = 15f, DistMin = 30f, DistMax = 95f },
                new Challenge { Name = "Pull it into the gap (200 ft+)", Met = h => !h.Foul && PullAngle(h.Spray) <= -15f && PullAngle(h.Spray) >= -38f && h.CarryOrProjectedFt() >= 200f,
                                HasWedge = true, SprayMin = -38f, SprayMax = -15f, DistMin = 61f, DistMax = 115f },
                new Challenge { Name = "Go the other way (oppo field)", Met = h => !h.Foul && PullAngle(h.Spray) >= 12f && PullAngle(h.Spray) <= 45f && h.LaunchAngle > 0f,
                                HasWedge = true, SprayMin = 12f, SprayMax = 45f, DistMin = 25f, DistMax = 105f },
                new Challenge { Name = "Hard-hit ball (95+ mph exit velocity)", Met = h => !h.Foul && h.EvMph >= 95f },
                new Challenge { Name = "Drive it 350 ft+", Met = h => !h.Foul && h.CarryOrProjectedFt() >= 350f,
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
            // Panels sit low and either side of the pitch line so the ball's flight stays visible.
            // Text is sized for ~0.6-0.7 deg character height at its viewing distance.
            sessionPanel = WorldPanel.Create("SessionPanel", ui, new Vector3(-4.0f * s, 1.45f, 6.2f), eye, new Vector2(4.4f, 2.6f), 54, "SESSION");
            pitchPanel = WorldPanel.Create("PitchPanel", ui, new Vector3(3.9f * s, 2.45f, 7.2f), eye, new Vector2(4.3f, 2.1f), 54, "PITCH");
            resultPanel = WorldPanel.Create("ResultPanel", ui, new Vector3(3.0f * s, 1.05f, 4.0f), eye, new Vector2(3.2f, 2.0f), 40, "RESULT");
            helpPanel = WorldPanel.Create("HelpPanel", ui, new Vector3(1.0f * s, 0.32f, -1.1f), eye, new Vector2(2.1f, 0.85f), 22, "CONTROLS");
            helpPanel.transform.rotation *= Quaternion.Euler(55f, 0f, 0f);
        }

        float BatterX => Bat.BatHand == Hand.Right ? -0.85f : 0.85f;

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

        // ---------------------------------------------------------------- session flow
        public void StartSession()
        {
            pitchNo = swings = contacts = hitsResolved = whiffs = barrels = hardHit = takesCorrect = score = streak = 0;
            sumEv = maxEv = maxDistFt = 0f;
            history.Clear();
            foreach (var m in markers) Destroy(m);
            markers.Clear();
            foreach (var d in pitchDots) Destroy(d);
            pitchDots.Clear();
            challengeIndex = UnityEngine.Random.Range(0, challenges.Length);
            lastResultText = "Get in your stance.\nThe machine feeds a pitch every few seconds.";
            NextPitch();
        }

        void NextPitch()
        {
            if (pitchNo >= PitchesPerSession) { EndSession(); return; }
            activeChallenge = challenges[challengeIndex % challenges.Length];
            challengeIndex++;
            Machine.Prepare();
            UpdateTargetVisual();
            SetState(State.Ready);
            countdownStep = 0;
            hit = null;
            if (ProjectedMarker) ProjectedMarker.gameObject.SetActive(false);
            RefreshPanels();
        }

        void EndSession()
        {
            if (score > bestScore)
            {
                bestScore = score;
                try { PlayerPrefs.SetInt("bt_best", bestScore); PlayerPrefs.Save(); } catch { }
            }
            SetState(State.Summary);
            if (TargetWedge) TargetWedge.gameObject.SetActive(false);
            RefreshPanels();
        }

        void SetState(State s) { Current = s; stateTime = Time.time; }

        void FirePitch()
        {
            UpdateStrikeZone();
            Vector3 target = Machine.ChooseTarget(zoneBottom, zoneTop);
            Bat.ResetSwingTracking();
            pitch = Machine.Fire(target);
            plateMeasured = false;
            pitchNo++;
            if (Trail) { Trail.Clear(); Trail.startColor = Color.white; Trail.endColor = new Color(1, 1, 1, 0); }
            SetMachineLight(new Color(0.2f, 0.2f, 0.2f));
            SetState(State.Pitched);
            lastPitchText = PitchSummary(false);
            RefreshPanels();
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
                    if (Ball.transform.position.z < -1.0f || t > 4f || (Ball.transform.position.y < 0.1f && Ball.transform.position.z < 1f && t > 1f)) ResolveNoContact();
                    break;
                case State.Batted:
                    TrackBattedBall(t);
                    break;
                case State.Result:
                    if (t > ResultHoldTime) NextPitch();
                    break;
            }
        }

        void RunCountdown(float t)
        {
            // three amber beeps then a green "go" from the machine, ~0.6 s apart
            float start = 1.0f;
            int step = Mathf.FloorToInt((t - start) / 0.6f);
            if (t < start) { SetMachineLight(new Color(0.6f, 0.05f, 0.05f)); return; }
            if (step > countdownStep - 1 && countdownStep <= 3)
            {
                countdownStep = step + 1;
                if (countdownStep <= 3) { Audio?.Countdown(false); SetMachineLight(new Color(1f, 0.65f, 0.05f)); }
                else { Audio?.Countdown(true); SetMachineLight(new Color(0.1f, 1f, 0.2f)); }
            }
            if (step >= 3) FirePitch();
        }

        void FixedUpdate()
        {
            if (Current != State.Pitched || plateMeasured || Ball.Body.isKinematic) return;
            Vector3 p = Ball.Body.position;
            float zf = PitchingMachine.PlateFrontZ;
            if (p.z <= zf)
            {
                Vector3 v = Ball.Body.linearVelocity;
                // back-interpolate within the step to the plane
                float back = (zf - p.z) / Mathf.Min(-1e-3f, v.z) * -1f;
                back = Mathf.Clamp(back, 0f, Time.fixedDeltaTime);
                platePos = p - v * back;
                plateTime = Time.fixedTime - back - pitch.ReleaseTime;
                plateSpeed = v.magnitude;
                plateMeasured = true;
                float halfW = BaseballSpec.PlateHalfWidth + BaseballSpec.BallRadius;
                wasStrike = Mathf.Abs(platePos.x) <= halfW && platePos.y >= zoneBottom - BaseballSpec.BallRadius && platePos.y <= zoneTop + BaseballSpec.BallRadius;
                AddPitchDot(platePos, wasStrike);
                Vector3 brkLog = platePos - pitch.NoSpinPlatePos;
                Debug.Log($"[Pitch] {pitch.Type.Short} rel {pitch.ReleaseVel.magnitude * BaseballSpec.MsToMph:0.0} mph -> plate {plateSpeed * BaseballSpec.MsToMph:0.0} mph in {plateTime:0.000} s " +
                          $"(predicted {pitch.PredictedTimeToPlate:0.000}); at ({platePos.x:0.000},{platePos.y:0.000}) target ({pitch.Target.x:0.000},{pitch.Target.y:0.000}); " +
                          $"IVB {brkLog.y * BaseballSpec.MToIn:0.0} in HB {brkLog.x * BaseballSpec.MToIn:0.0} in; {(wasStrike ? "strike" : "ball")}");
                lastPitchText = PitchSummary(true);
                RefreshPanels();
            }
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

            Vector3 vh = v.normalized;
            Vector3 backAxis = Vector3.Cross(vh, Vector3.up);
            if (backAxis.sqrMagnitude > 1e-4f)
            {
                backAxis.Normalize();
                hit.BackspinRpm = Vector3.Dot(c.BallSpinOut, backAxis) * BaseballSpec.RadsToRpm;
                Vector3 sideAxis = Vector3.Cross(backAxis, vh).normalized;   // ~vertical
                hit.SidespinRpm = Mathf.Abs(Vector3.Dot(c.BallSpinOut, sideAxis)) * BaseballSpec.RadsToRpm;
                Vector3 lateral = Vector3.Cross(Vector3.Dot(c.BallSpinOut, sideAxis) * sideAxis, vh);
                hit.CurveDir = lateral.x > 0 ? "toward RF" : "toward LF";
            }

            // Projected landing with the same flight model (what a radar would display at contact).
            var s0 = new BallState { Position = Ball.Body.position, Velocity = v, Spin = c.BallSpinOut };
            if (TrajectorySimulator.ToGround(s0, Time.fixedDeltaTime, Environment.Air, out BallState land, out float apex))
            {
                hit.ProjectedFt = FieldGeometry.HorizontalDistance(land.Position) * BaseballSpec.MToFt;
                hit.ProjectedHangTime = land.Time;
                hit.ProjectedApexFt = apex * BaseballSpec.MToFt;
                if (ProjectedMarker && hit.LaunchAngle > 0f)
                {
                    ProjectedMarker.position = new Vector3(land.Position.x, 0.02f, land.Position.z);
                    ProjectedMarker.gameObject.SetActive(true);
                }
            }
            hit.ApexFt = Ball.Body.position.y * BaseballSpec.MToFt;
            if (!plateMeasured) { lastPitchText = PitchSummary(false); }
            Debug.Log($"[Contact] EV {hit.EvMph:0.0} mph LA {hit.LaunchAngle:0.0} spray {hit.Spray:0.0}; bat {hit.BatSpeedMph:0.0} mph; " +
                      $"sweet spot {c.DistanceFromSweetSpot * 100f:+0.0;-0.0} cm, COR {c.Cor:0.000}; " +
                      $"spin {hit.BackspinRpm:0} back / {hit.SidespinRpm:0} side; projected {hit.ProjectedFt:0} ft");
            swings++; contacts++;
            if (Trail) { Trail.startColor = new Color(1f, 0.55f, 0.1f); Trail.endColor = new Color(1f, 0.55f, 0.1f, 0f); }
            SetState(State.Batted);
            restTimer = 0f;
            lastResultText = ContactSummary(false);
            RefreshPanels();
        }

        void OnBounce(SurfaceProperties surf, Vector3 point, float speed)
        {
            if (Current != State.Batted || hit == null || hit.Landed) return;
            if (surf == null) return;
            hit.Landed = true;
            hit.LandingPoint = point;
            hit.CarryFt = FieldGeometry.HorizontalDistance(point) * BaseballSpec.MToFt;
            hit.HangTime = Time.time - hit.ContactTime;
            hit.LandedOn = surf.DisplayName;
            float spray = FieldGeometry.Spray(point);
            if (point.z < 0f || Mathf.Abs(spray) > FieldGeometry.FoulAngle) hit.Foul = true;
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

            bool slow = Ball.Body.linearVelocity.magnitude < 0.3f;
            restTimer = slow ? restTimer + Time.deltaTime : 0f;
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
                // ball still in the air / left the park: use the projection for carry
                hit.CarryFt = hit.ProjectedFt;
                hit.HangTime = hit.ProjectedHangTime;
                if (Mathf.Abs(hit.Spray) > FieldGeometry.FoulAngle || p.z < 0f) hit.Foul = true;
                hit.LandingPoint = p;
            }
            if (Mathf.Abs(hit.Spray) > FieldGeometry.FoulAngle + 5f) hit.Foul = true;
            hit.Quality = HitClassifier.Classify(hit.EvMph, hit.LaunchAngle, hit.Foul);

            int pts = HitClassifier.Points(hit.Quality);
            bool met = ChallengeMode && activeChallenge.Met != null && activeChallenge.Met(hit);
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
            history.Insert(0, $"#{pitchNo} {pitch.Type.Short} {pitch.Type.SpeedMph:0} → {hit.EvMph:0} mph {hit.LaunchAngle:0}° {hit.CarryFt:0} ft  {tag}{(met ? "  ✓" : "")}  +{pts}");
            lastResultText = ContactSummary(true) + $"\n<b>+{pts} pts</b>{(met ? "  <color=#7CFC00>target met (+50)</color>" : "")}";
            resultTint = Color.Lerp(new Color(0.03f, 0.06f, 0.1f, 0.85f), HitClassifier.ColorOf(hit.Quality) * 0.45f, 0.5f);
            resultTint.a = 0.88f;
            Debug.Log($"[Result] {tag}: carry {hit.CarryFt:0} ft (projected {hit.ProjectedFt:0}), hang {hit.HangTime:0.00} s, total {hit.TotalFt:0} ft, " +
                      $"landed on {hit.LandedOn ?? "-"}, foul {hit.Foul}, +{pts} pts, score {score}");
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
                swings++; whiffs++; streak = 0;
                sb.Append("<b><color=#FF6060>Swing and miss</color></b>\n");
                if (miss.Gap < 0.6f)
                    sb.Append($"Bat missed by {miss.Gap * 100f:0} cm, ball passed {(miss.BallAbove ? "ABOVE" : "BELOW")} the bat\n");
                if (!float.IsNaN(miss.TimingMs))
                    sb.Append($"Timing: {(miss.TimingMs > 0 ? "LATE" : "EARLY")} by {Mathf.Abs(miss.TimingMs):0} ms\n");
                sb.Append($"Bat speed {miss.PeakBatSpeed * BaseballSpec.MsToMph:0} mph\n");
                if (!wasStrike) sb.Append("That pitch was a <b>ball</b> — lay off it.\n");
                history.Insert(0, $"#{pitchNo} {pitch.Type.Short} {pitch.Type.SpeedMph:0}  whiff {(wasStrike ? "(strike)" : "(chased ball)")}");
            }
            else
            {
                if (!wasStrike) { pts = 15; takesCorrect++; sb.Append("<b><color=#7CFC00>Good take — ball</color></b>\n"); }
                else sb.Append("<b><color=#FFB040>Called strike</color></b> — that one was hittable.\n");
                history.Insert(0, $"#{pitchNo} {pitch.Type.Short} {pitch.Type.SpeedMph:0}  taken, {(wasStrike ? "strike" : "ball")}{(pts > 0 ? "  +15" : "")}");
            }
            score += pts;
            Audio?.Chime(pts > 0, Ball.transform.position);
            lastResultText = sb.ToString() + (pts > 0 ? $"\n<b>+{pts} pts</b>" : "");
            Debug.Log($"[NoContact] swung {swung}, gap {miss.Gap * 100f:0.0} cm, above {miss.BallAbove}, timing {miss.TimingMs:0} ms, peak bat {miss.PeakBatSpeed * BaseballSpec.MsToMph:0} mph, strike {wasStrike}");
            resultTint = new Color(0.03f, 0.06f, 0.1f, 0.85f);
            SetState(State.Result);
            RefreshPanels();
        }

        // ---------------------------------------------------------------- input
        void HandleInput()
        {
            if (Input == null) return;
            Hand off = OffHand, bat = Bat.BatHand;

            if (Input.Pressed(off, ControllerButton.Trigger))
            {
                if (Current == State.Summary) StartSession();
                else if (Current == State.Ready) FirePitch();
            }
            if (Input.Pressed(off, ControllerButton.Primary))
            {
                Machine.RandomMix = false;
                Machine.PitchIndex = (Machine.PitchIndex + 1) % PitchingMachine.Pitches.Length;
                Machine.Prepare();
                RefreshPanels();
            }
            if (Input.Pressed(off, ControllerButton.Secondary)) { Environment.NextPreset(); RefreshPanels(); }
            int fx = Input.StickFlick(off, 0);
            if (fx != 0) { Machine.SpeedOffsetMph = Mathf.Clamp(Machine.SpeedOffsetMph + 2f * fx, -30f, 12f); Machine.Prepare(); RefreshPanels(); }
            int fy = Input.StickFlick(off, 1);
            if (fy > 0) { AutoPitch = !AutoPitch; RefreshPanels(); }
            if (fy < 0) { Machine.RandomMix = !Machine.RandomMix; RefreshPanels(); }
            if (Input.Pressed(off, ControllerButton.StickClick)) { ChallengeMode = !ChallengeMode; UpdateTargetVisual(); RefreshPanels(); }

            if (Input.Pressed(bat, ControllerButton.Primary) && Current != State.Pitched && Current != State.Batted) SwapHands();
            if (Input.Pressed(bat, ControllerButton.Secondary)) StartSession();
            if (Input.Pressed(bat, ControllerButton.StickClick))
            {
                Level = (Difficulty)(((int)Level + 1) % 3);
                ApplyDifficulty();
                RefreshPanels();
            }
        }

        // ---------------------------------------------------------------- feedback text
        string PitchSummary(bool measured)
        {
            var p = pitch;
            var sb = new StringBuilder();
            sb.Append($"<b>{p.Type.Name}</b>   {(Machine.RandomMix ? "(random mix)" : "")}\n");
            sb.Append($"Release {p.ReleaseVel.magnitude * BaseballSpec.MsToMph:0.0} mph   Spin {p.Spin.magnitude * BaseballSpec.RadsToRpm:0} rpm @ {ClockString(p.Type.TiltClock)}\n");
            sb.Append($"Wheels {p.TopWheelRpm:0} / {p.BottomWheelRpm:0} rpm\n");
            if (measured)
            {
                Vector3 brk = platePos - pitch.NoSpinPlatePos;
                sb.Append($"At plate {plateSpeed * BaseballSpec.MsToMph:0.0} mph,  time {plateTime:0.000} s\n");
                sb.Append($"Spin break: {brk.y * BaseballSpec.MToIn:+0.0;-0.0} in vert, {brk.x * BaseballSpec.MToIn:+0.0;-0.0} in horiz\n");
                sb.Append(wasStrike ? "<color=#7CFC00>STRIKE</color>" : "<color=#FF7070>BALL</color>");
                sb.Append($"   ({platePos.x * 100f:+0;-0} cm, {platePos.y * 100f:0} cm high)");
            }
            else
            {
                Vector3 brk = p.PredictedPlatePos - p.NoSpinPlatePos;
                sb.Append($"Predicted: plate in {p.PredictedTimeToPlate:0.000} s\n");
                sb.Append($"Spin break: {brk.y * BaseballSpec.MToIn:+0.0;-0.0} in vert, {brk.x * BaseballSpec.MToIn:+0.0;-0.0} in horiz");
            }
            return sb.ToString();
        }

        static string ClockString(float clock)
        {
            int h = Mathf.FloorToInt(clock); int m = Mathf.RoundToInt((clock - h) * 60f);
            if (m == 60) { h++; m = 0; }
            if (h == 0) h = 12;
            return $"{h}:{m:00}";
        }

        string ContactSummary(bool final)
        {
            var h = hit; var c = h.Contact;
            var sb = new StringBuilder();
            if (final)
            {
                string title = h.HomeRun && !h.Foul ? "HOME RUN!" : HitClassifier.Label(h.Quality);
                sb.Append($"<b><size=56>{title}</size></b>\n");
            }
            sb.Append($"Exit velo <b>{h.EvMph:0.0} mph</b>   Launch <b>{h.LaunchAngle:0}°</b>   Spray {h.Spray:+0;-0}°\n");
            sb.Append($"Bat speed {h.BatSpeedMph:0} mph   Smash {h.Smash:0.00}   q {c.CollisionEfficiency:0.00}\n");
            sb.Append($"Contact {SweetSpotBar(c.DistanceFromSweetSpot)}  {c.DistanceFromSweetSpot * 100f:+0;-0} cm   COR {c.Cor:0.00}\n");
            sb.Append($"Spin {h.BackspinRpm:0} rpm back, {h.SidespinRpm:0} side {h.CurveDir}\n");
            sb.Append($"Projected {h.ProjectedFt:0} ft, hang {h.ProjectedHangTime:0.0} s\n");
            if (h.Landed) sb.Append($"Carry <b>{h.CarryFt:0} ft</b> ({h.CarryFt / BaseballSpec.MToFt:0.0} m), hang {h.HangTime:0.0} s, on {h.LandedOn}{(h.Foul ? "  FOUL" : "")}\n");
            if (final) sb.Append($"Rolled to {h.TotalFt:0} ft   Apex {h.ApexFt:0} ft");
            return sb.ToString();
        }

        static string SweetSpotBar(float d)
        {
            // handle ...... sweet spot ...... tip ; 1 char ~ 3 cm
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
            var env = Environment.Describe();

            var s = new StringBuilder();
            if (Current == State.Summary)
            {
                s.Append($"<b>Session complete!</b>\nScore <b>{score}</b>   Best {bestScore}\n");
            }
            else s.Append($"Pitch <b>{Mathf.Max(pitchNo, 0)}/{PitchesPerSession}</b>    Score <b>{score}</b>    Best {bestScore}\n");
            float contactPct = swings > 0 ? 100f * contacts / swings : 0f;
            s.Append($"Contact {contactPct:0}%   Avg EV {(hitsResolved > 0 ? sumEv / hitsResolved : 0):0} mph   Max {maxEv:0}\n");
            s.Append($"Barrels {barrels}   Hard-hit {hardHit}   Longest {maxDistFt:0} ft   Good takes {takesCorrect}\n");
            if (ChallengeMode && Current != State.Summary) s.Append($"<color=#7CFC00>TARGET: {activeChallenge.Name}</color>\n");
            for (int i = 0; i < Mathf.Min(4, history.Count); i++) s.Append($"<size=36>{history[i]}</size>\n");
            if (Current == State.Summary) s.Append("\nPull the off-hand trigger for a new session.");
            sessionPanel.Set("SESSION", s.ToString());

            string pitchBody = Current == State.Ready || Current == State.Idle || Current == State.Summary
                ? $"Next: <b>{Machine.CurrentType.Name}</b>{(Machine.RandomMix ? " (random mix)" : "")}  {Machine.CurrentType.SpeedMph:0} mph\n" +
                  $"{(AutoPitch ? "Auto-feed ON" : "Manual: pull off-hand trigger")}   Difficulty: <b>{Level}</b>\n<size=38>{env}</size>"
                : lastPitchText + $"\n<size=38>{env}   ·   Difficulty {Level}</size>";
            pitchPanel.Set("PITCH", pitchBody);

            resultPanel.Set("RESULT", lastResultText);
            resultPanel.Tint(resultTint);

            string offName = OffHand == Hand.Left ? "Left" : "Right";
            string batName = Bat.BatHand == Hand.Left ? "Left" : "Right";
            string offP = OffHand == Hand.Left ? "X" : "A", offS = OffHand == Hand.Left ? "Y" : "B";
            string batP = Bat.BatHand == Hand.Left ? "X" : "A", batS = Bat.BatHand == Hand.Left ? "Y" : "B";
            helpPanel.Set("CONTROLS",
                $"<b>{offName} (off) hand</b>: trigger = pitch/start · {offP} = pitch type · {offS} = weather\n" +
                $"stick ◄► speed ±2 mph · ▲ auto-feed {(AutoPitch ? "on" : "off")} · ▼ random mix · click = targets {(ChallengeMode ? "on" : "off")}\n" +
                $"<b>{batName} (bat) hand</b>: {batP} = switch sides · {batS} = new session · stick click = difficulty ({Level})");
        }

        // ---------------------------------------------------------------- visuals
        void UpdateStrikeZone()
        {
            float eye = Head != null && XROrigin != null ? Mathf.Clamp(Head.position.y - XROrigin.position.y, 1.2f, 2.0f) : 1.65f;
            // Rule-book zone (hollow below the kneecap to midpoint of shoulders/belt), from eye height
            // for a batter in stance: ~0.29 and ~0.62 of standing eye height.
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

        void AddLandingMarker(HitResult h)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(m.GetComponent<Collider>());
            m.name = "Landing";
            m.transform.position = new Vector3(h.LandingPoint.x, 0.02f, h.LandingPoint.z);
            m.transform.localScale = new Vector3(1.2f, 0.01f, 1.2f);
            var r = m.GetComponent<Renderer>();
            r.sharedMaterial = new Material(UnlitMaterial);
            SetBaseColor(r.sharedMaterial, HitClassifier.ColorOf(h.Quality));
            markers.Add(m);

            // Label scaled with distance so it subtends roughly the same angle wherever the ball landed.
            float dist = FieldGeometry.HorizontalDistance(h.LandingPoint);
            float k = Mathf.Clamp(dist / 25f, 0.6f, 4f);
            var label = WorldPanel.Create("LandingLabel", m.transform.parent, m.transform.position + Vector3.up * (0.9f * k),
                new Vector3(BatterX, 1.6f, 0.25f), new Vector2(1.6f, 0.62f), 44, "");
            label.Set($"{h.CarryFt:0} ft", $"{h.EvMph:0} mph · {h.LaunchAngle:0}°");
            label.Tint(new Color(0, 0, 0, 0.35f));
            label.transform.localScale *= k;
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
            if (MachineLight == null) return;
            SetBaseColor(MachineLight.material, c);
        }

        public static void SetBaseColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }

    static class HitResultExt
    {
        public static float CarryOrProjectedFt(this TrainingSession.HitResult h) => h.Landed ? h.CarryFt : h.ProjectedFt;
    }
}
