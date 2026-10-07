using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// "Play for me": one scripted practice session in which the bat swings by itself, to show off the
    /// physics on video (sweet spot vs. end of the bat, backspin fly balls, topspin grounders, pulled
    /// and opposite-field hits, a miss, a take, and the same swing with and without wind).
    /// While it runs it chooses the pitch type and weather and swings the real bat (no hit-assist zone);
    /// afterwards the player's own pitch type and weather are put back.
    ///
    /// The script only moves a stand-in for the controller (the "grip"). Everything after that is the
    /// normal game: TrackedBat works out the bat's velocity from this grip's poses, sweeps it against
    /// the ball and applies the same impulse, and the ball flies with the same forces.
    /// The swing is a circle of the hands around a pivot, timed so the chosen point on the bat reaches
    /// the predicted ball position at the predicted moment.
    /// </summary>
    public class ShowcasePlayer : MonoBehaviour
    {
        struct Rep
        {
            public string Label;
            public int Pitch;           // index into PitchingMachine.Pitches (0 FF, 1 SI, 2 CH, 3 SL, 4 ST, 5 CU)
            public float Inside;        // m from the middle of the plate, + = toward the batter
            public float Height;        // 0 = bottom of the strike zone, 1 = top
            public bool Swing;
            public float HitPoint;      // m from the sweet spot along the bat, + = toward the tip
            public float Under;         // m the ball's centre passes above the bat's centreline (+ = undercut, - = topped)
            public float AngleDeg;      // bat angle at contact: + = out in front (pull), - = late (opposite field)
            public float EarlyMs;       // swing this much too early (for the miss)
            public float BatSpeed;      // m/s at the sweet spot (MLB average ~32)
            public int Weather;         // index into FieldEnvironment.Presets (0 = calm)
        }

        static readonly Rep[] Reps =
        {
            new Rep { Label = "Sweet spot line drive - listen for the crack", Pitch = 0, Height = 0.5f, Swing = true, Under = 0.012f, BatSpeed = 32f },
            new Rep { Label = "Undercut it: backspin makes it carry", Pitch = 0, Height = 0.6f, Swing = true, Under = 0.021f, AngleDeg = 5f, BatSpeed = 34f },
            new Rep { Label = "Off the end of the bat - the dull thunk", Pitch = 0, Inside = -0.15f, Height = 0.5f, Swing = true, HitPoint = 0.11f, Under = 0.01f, AngleDeg = -5f, BatSpeed = 32f },
            new Rep { Label = "Topped curveball: a topspin grounder", Pitch = 5, Height = 0.3f, Swing = true, Under = -0.02f, BatSpeed = 32f },
            new Rep { Label = "Pulled slider: hooks toward the line", Pitch = 3, Inside = 0.1f, Height = 0.5f, Swing = true, Under = 0.015f, AngleDeg = 28f, BatSpeed = 32f },
            new Rep { Label = "Late on a changeup: opposite field", Pitch = 2, Inside = -0.05f, Height = 0.5f, Swing = true, Under = 0.012f, AngleDeg = -22f, BatSpeed = 32f },
            new Rep { Label = "Way out in front: swing and miss", Pitch = 4, Height = 0.5f, Swing = true, EarlyMs = 120f, BatSpeed = 32f },
            new Rep { Label = "Ball off the plate: take it", Pitch = 0, Inside = -0.5f, Height = 0.5f },
            new Rep { Label = "Jammed near the handle - another thunk", Pitch = 1, Inside = 0.12f, Height = 0.5f, Swing = true, HitPoint = -0.36f, Under = 0.012f, AngleDeg = 8f, BatSpeed = 32f },
            new Rep { Label = "Barrel it", Pitch = 0, Height = 0.55f, Swing = true, Under = 0.02f, AngleDeg = 6f, BatSpeed = 36f },
            new Rep { Label = "Same swing, 10 mph wind blowing out: it carries further", Pitch = 0, Height = 0.55f, Swing = true, Under = 0.02f, AngleDeg = 6f, BatSpeed = 36f, Weather = 1 },
        };

        const float HandRadius = 0.25f;      // m, circle the hands travel around
        const float AttackAngle = 8f;        // deg, swing path rising through contact
        const float BackSwing = 1.9f;        // rad of arc before contact
        const float FollowThrough = 1.7f;    // rad of arc after contact

        public PitchingMachine Machine;
        public TrackedBat Bat;
        public FieldEnvironment Environment;

        public bool Active { get; private set; }
        public int RepCount => Reps.Length;
        public string CurrentLabel => Active ? Reps[repIndex].Label : "";

        Transform grip;
        int repIndex;

        // the player's settings, put back by End() (the session re-applies the hit zone)
        int savedPitchIndex, savedWeather;
        bool savedRandomMix;

        // swing plan for the current pitch
        bool swingPlanned;
        float contactTime, contactAngle, omega, reach;
        Vector3 pivot;

        bool RightHanded => Bat.BatHand == Hand.Right;

        public void Begin()
        {
            if (grip == null) grip = new GameObject("ShowcaseGrip").transform;
            SetStance();
            savedPitchIndex = Machine.PitchIndex;
            savedRandomMix = Machine.RandomMix;
            savedWeather = Environment.PresetIndex;
            Bat.HitZoneBonus = 0f;            // real bat, so every planned hit lands where it is aimed
            Machine.RandomMix = false;
            Bat.SetGripOverride(grip);
            swingPlanned = false;
            Active = true;
            Machine.Pitched += PlanSwing;
        }

        public void End()
        {
            if (!Active) return;
            Machine.Pitched -= PlanSwing;
            Bat.SetGripOverride(null);
            Machine.PitchIndex = savedPitchIndex;
            Machine.RandomMix = savedRandomMix;
            Environment.PresetIndex = savedWeather;
            Active = false;
        }

        /// <summary>Selects the pitch type and weather for rep i (called before the machine loads the ball).</summary>
        public void SetupRep(int i)
        {
            repIndex = Mathf.Clamp(i, 0, Reps.Length - 1);
            Machine.PitchIndex = Reps[repIndex].Pitch;
            if (Environment.PresetIndex != Reps[repIndex].Weather) Environment.PresetIndex = Reps[repIndex].Weather;
        }

        /// <summary>Where the machine should aim this rep's pitch.</summary>
        public Vector3 Target(float zoneBottom, float zoneTop)
        {
            var r = Reps[repIndex];
            float x = RightHanded ? -r.Inside : r.Inside;      // a right-handed batter stands on the -x side
            return new Vector3(x, Mathf.Lerp(zoneBottom, zoneTop, r.Height), PitchingMachine.PlateFrontZ);
        }

        void PlanSwing(PitchInfo p)
        {
            var r = Reps[repIndex];
            swingPlanned = r.Swing;
            if (!swingPlanned) return;

            // Where and when the ball will be at the contact point (same simulation as the real ball).
            contactAngle = r.AngleDeg * Mathf.Deg2Rad;
            float contactZ = Bat.IdealContactZ + 0.45f * Mathf.Sin(contactAngle);
            var start = new BallState { Position = p.ReleasePos, Velocity = p.ReleaseVel, Spin = p.Spin };
            TrajectorySimulator.CrossPlaneZ(start, contactZ, Time.fixedDeltaTime, Environment.Air, out BallState at);
            contactTime = Time.time + at.Time - r.EarlyMs / 1000f;

            // Circle of the hands: the chosen point on the bat passes just below/above the ball's centre.
            float gripToSweetSpot = Bat.Model.SweetSpot + Bat.KnobOffset.z;   // knob sits behind the grip
            reach = HandRadius + gripToSweetSpot + r.HitPoint;
            omega = r.BatSpeed / (HandRadius + gripToSweetSpot);
            pivot = at.Position - Vector3.up * r.Under - Direction(contactAngle) * reach;
        }

        void Update()
        {
            if (!Active) return;
            float t = Time.time;
            if (!swingPlanned) { SetStance(); return; }

            float swingStart = contactTime - BackSwing / omega;
            float swingEnd = contactTime + FollowThrough / omega;
            const float load = 0.35f, recover = 0.5f, hold = 0.8f;

            if (t < swingStart - load) SetStance();
            else if (t < swingStart) BlendFromStance(contactAngle - BackSwing, Smooth((t - swingStart + load) / load));
            else if (t < swingEnd + hold) SetArc(contactAngle + Mathf.Clamp((t - contactTime) * omega, -BackSwing, FollowThrough));
            else if (t < swingEnd + hold + recover) BlendFromStance(contactAngle + FollowThrough, 1f - Smooth((t - swingEnd - hold) / recover));
            else { SetStance(); swingPlanned = false; }
        }

        // ---------------------------------------------------------------- poses
        /// <summary>Bat direction at swing angle a: 0 = straight across the plate, + = toward the pitcher.</summary>
        Vector3 Direction(float a) => new Vector3(Mathf.Cos(a) * (RightHanded ? 1f : -1f), 0f, Mathf.Sin(a));

        void ArcPose(float a, out Vector3 pos, out Quaternion rot)
        {
            Vector3 d = Direction(a);
            float rise = reach * (a - contactAngle) * Mathf.Tan(AttackAngle * Mathf.Deg2Rad);
            pos = pivot + d * HandRadius + Vector3.up * rise;
            rot = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Inverse(Quaternion.Euler(Bat.BatTiltEuler));
        }

        void SetArc(float a)
        {
            ArcPose(a, out Vector3 pos, out Quaternion rot);
            grip.SetPositionAndRotation(pos, rot);
        }

        /// <summary>k = 0: stance, k = 1: the arc pose at angle a.</summary>
        void BlendFromStance(float a, float k)
        {
            ArcPose(a, out Vector3 pos, out Quaternion rot);
            grip.SetPositionAndRotation(Vector3.Lerp(StancePosition, pos, k), Quaternion.Slerp(StanceRotation, rot, k));
        }

        void SetStance() => grip.SetPositionAndRotation(StancePosition, StanceRotation);

        // Hands by the back shoulder, bat up and tipped back toward the catcher.
        Vector3 StancePosition => new Vector3(RightHanded ? -0.72f : 0.72f, 1.3f, 0.05f);
        Quaternion StanceRotation => Quaternion.LookRotation(new Vector3(RightHanded ? 0.2f : -0.2f, 0.85f, -0.45f), Vector3.right);

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
