using System;
using UnityEngine;

namespace BattingTrainer
{
    [Serializable]
    public struct PitchType
    {
        public string Name;
        public string Short;
        public float SpeedMph;      // release speed
        public float SpinRpm;       // transverse ("active") spin the wheels impart
        public float TiltClock;     // direction of the spin-induced movement, clock face seen from the catcher (12 = up)
    }

    public struct PitchInfo
    {
        public PitchType Type;
        public Vector3 ReleasePos, ReleaseVel, Spin;
        public Vector3 Target;               // aimed crossing point at the front of the plate
        public float TopWheelRpm, BottomWheelRpm, HeadTiltDeg;
        public float ReleaseTime;
        // Predicted at launch with the mean air state:
        public float PredictedTimeToPlate;
        public Vector3 PredictedPlatePos;
        public Vector3 NoSpinPlatePos;       // same launch with zero spin -> "induced" break = difference
    }

    /// <summary>
    /// Launch system: a two-wheel pitching machine with a rotating head (like a JUGS / Hack Attack).
    /// The ball is pinched between two wheels whose rims move at u1 and u2. With no slip,
    ///     ball speed  v = (u1 + u2) / 2
    ///     spin        w = (u1 - u2) / (2 R_ball)   about an axis perpendicular to the wheel pair
    /// Rotating the head about the launch axis turns backspin into sidespin/topspin, which sets the
    /// direction of the Magnus break. The aim solver runs the same flight model the ball will feel
    /// (including mean wind and air density) and Newton-iterates elevation/azimuth so the pitch
    /// crosses the front of the plate at the chosen target.
    /// </summary>
    public class PitchingMachine : MonoBehaviour
    {
        // Presets reproduce average MLB pitch speed and movement (Baseball Savant 2023-24 leaderboards).
        // A wheel machine imparts only transverse spin (no gyro component), so the spin here is the
        // "active" spin. Spin and tilt were solved by PhysicsValidation.TunePresets so the simulated
        // induced break equals the MLB average (FF +16/-8 in, SI +8/-15, CH +6/-14, SL +1/+5,
        // ST +1/+15, CU -10/+9). They come out ~10-20 % below Statcast active-spin averages, which
        // suggests the published C_L fits slightly over-predict lift at pitch speeds (see README).
        // Tilt: direction of the spin-induced movement, clock face from the catcher, right-handed pitcher.
        public PitchType[] Pitches =
        {
            new PitchType { Name = "Four-seam fastball", Short = "FF", SpeedMph = 94f, SpinRpm = 1820f, TiltClock = 11.12f },
            new PitchType { Name = "Sinker",             Short = "SI", SpeedMph = 93f, SpinRpm = 1642f, TiltClock = 9.96f },
            new PitchType { Name = "Changeup",           Short = "CH", SpeedMph = 85f, SpinRpm = 1268f, TiltClock = 9.79f },
            new PitchType { Name = "Slider",             Short = "SL", SpeedMph = 86f, SpinRpm = 318f,  TiltClock = 2.59f },
            new PitchType { Name = "Sweeper",            Short = "ST", SpeedMph = 82f, SpinRpm = 1198f, TiltClock = 2.83f },
            new PitchType { Name = "Curveball",          Short = "CU", SpeedMph = 79f, SpinRpm = 955f, TiltClock = 4.57f },
            new PitchType { Name = "Batting practice",   Short = "BP", SpeedMph = 55f, SpinRpm = 755f, TiltClock = 12.00f },
        };

        [Header("Geometry")]
        public Transform Head;              // rotates to the head tilt and aims along the launch direction
        public Transform TopWheel, BottomWheel;
        public BallFlight Ball;
        public FieldEnvironment Environment;
        public float WheelRadius = 0.2032f; // 16 in wheels
        public Vector3 ReleasePoint = new Vector3(-0.45f, BaseballSpec.ReleaseHeight, BaseballSpec.ReleaseDistance);

        [Header("Settings")]
        public int PitchIndex;
        public float SpeedOffsetMph;        // user adjustment on top of the preset
        public bool RandomMix;
        [Range(0f, 1f)] public float StrikeRate = 0.75f;

        public PitchType CurrentType
        {
            get
            {
                var p = Pitches[PitchIndex];
                p.SpeedMph = Mathf.Clamp(p.SpeedMph + SpeedOffsetMph, 30f, 105f);
                return p;
            }
        }

        public PitchInfo LastPitch { get; private set; }
        public event Action<PitchInfo> Pitched;

        float topRpm, bottomRpm, headTilt;
        float displayTopRpm, displayBottomRpm;
        public float WheelRpmAverage => 0.5f * (displayTopRpm + displayBottomRpm);

        public static float PlateFrontZ => BaseballSpec.PlateDepth;

        void Update()
        {
            // Wheels spool toward their set speed (motor time constant ~0.6 s) and are drawn spinning.
            float k = 1f - Mathf.Exp(-Time.deltaTime / 0.6f);
            displayTopRpm = Mathf.Lerp(displayTopRpm, topRpm, k);
            displayBottomRpm = Mathf.Lerp(displayBottomRpm, bottomRpm, k);
            if (TopWheel) TopWheel.Rotate(Vector3.up, displayTopRpm * 6f * Time.deltaTime, Space.Self);      // cylinder axle = local Y
            if (BottomWheel) BottomWheel.Rotate(Vector3.up, -displayBottomRpm * 6f * Time.deltaTime, Space.Self);
        }

        /// <summary>Set wheel speeds for the selected pitch ahead of time (the machine spools up).</summary>
        public void Prepare()
        {
            var type = CurrentType;
            WheelSpeedsFor(type, out float u1, out float u2);
            topRpm = u1 / (2f * Mathf.PI * WheelRadius) * 60f;
            bottomRpm = u2 / (2f * Mathf.PI * WheelRadius) * 60f;
            headTilt = type.TiltClock * 30f;
            OrientHead(Vector3.back, type.TiltClock);
            if (Ball && Ball.Phase != BallPhase.Pitched && Ball.Phase != BallPhase.Batted) Ball.Hold(ReleasePoint);
        }

        /// <summary>
        /// Points the head along the launch direction with the faster wheel (local +y) on the side
        /// opposite the intended break: the fast wheel drags that side of the ball forward, so the
        /// Magnus force pushes the ball the other way.
        /// </summary>
        void OrientHead(Vector3 d, float clock)
        {
            if (Head == null) return;
            Vector3 m = MovementDirection(clock);
            m = (m - Vector3.Dot(m, d) * d).normalized;
            Head.rotation = Quaternion.LookRotation(d, -m);
        }

        /// <summary>Rim speeds (m/s) of the "fast" and "slow" wheels for a given pitch.</summary>
        public void WheelSpeedsFor(in PitchType type, out float u1, out float u2)
        {
            float v = type.SpeedMph * BaseballSpec.MphToMs;
            float w = type.SpinRpm * BaseballSpec.RpmToRads;
            float du = 2f * BaseballSpec.BallRadius * w;   // u1 - u2
            u1 = v + 0.5f * du;
            u2 = v - 0.5f * du;
        }

        /// <summary>Direction of spin-induced movement for a clock tilt seen from the catcher (+z = toward pitcher).</summary>
        public static Vector3 MovementDirection(float clock)
        {
            float a = clock * 30f * Mathf.Deg2Rad;
            // Catcher faces +z: up = +y, right = +x.
            return new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
        }

        /// <summary>Spin vector producing Magnus force along the movement direction for flight direction d.</summary>
        public static Vector3 SpinFor(Vector3 d, float clock, float rpm)
        {
            Vector3 m = MovementDirection(clock);
            m = (m - Vector3.Dot(m, d) * d).normalized;           // perpendicular to the launch direction
            Vector3 axis = Vector3.Cross(d, m);                    // Cross(axis, d) = m  -> lift along m
            return axis * (rpm * BaseballSpec.RpmToRads);
        }

        /// <summary>Random target at the front of the plate: in the zone with probability StrikeRate.</summary>
        public Vector3 ChooseTarget(float zoneBottom, float zoneTop)
        {
            float halfW = BaseballSpec.PlateHalfWidth + BaseballSpec.BallRadius;
            bool strike = UnityEngine.Random.value < StrikeRate;
            float x, y;
            if (strike)
            {
                x = UnityEngine.Random.Range(-halfW * 0.85f, halfW * 0.85f);
                y = UnityEngine.Random.Range(zoneBottom + 0.05f, zoneTop - 0.05f);
            }
            else
            {
                // Just off the edge: chase pitches the batter must learn to take.
                float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                if (UnityEngine.Random.value < 0.5f)
                {
                    x = side * UnityEngine.Random.Range(halfW + 0.05f, halfW + 0.2f);
                    y = UnityEngine.Random.Range(zoneBottom, zoneTop);
                }
                else
                {
                    x = UnityEngine.Random.Range(-halfW, halfW);
                    y = side > 0 ? zoneTop + UnityEngine.Random.Range(0.05f, 0.2f) : zoneBottom - UnityEngine.Random.Range(0.05f, 0.25f);
                }
            }
            return new Vector3(x, Mathf.Max(0.15f, y), PlateFrontZ);
        }

        public PitchInfo Fire(Vector3 target)
        {
            if (RandomMix) PitchIndex = UnityEngine.Random.Range(0, Pitches.Length - 1); // exclude BP
            Prepare();
            var type = CurrentType;
            AirState air = Environment != null ? Environment.MeanAir : AirState.Calm();
            float dt = Time.fixedDeltaTime;

            Vector3 d = Aim(type, target, air, dt, out BallState atPlate, out float tPlate);
            float v = type.SpeedMph * BaseballSpec.MphToMs;
            Vector3 vel = d * v;
            Vector3 spin = SpinFor(d, type.TiltClock, type.SpinRpm);

            var noSpin = new BallState { Position = ReleasePoint, Velocity = vel, Spin = Vector3.zero };
            TrajectorySimulator.CrossPlaneZ(noSpin, PlateFrontZ, dt, air, Integrator.SemiImplicitEuler, out BallState ns);

            var info = new PitchInfo
            {
                Type = type,
                ReleasePos = ReleasePoint,
                ReleaseVel = vel,
                Spin = spin,
                Target = target,
                TopWheelRpm = topRpm,
                BottomWheelRpm = bottomRpm,
                HeadTiltDeg = headTilt,
                ReleaseTime = Time.time,
                PredictedTimeToPlate = tPlate,
                PredictedPlatePos = atPlate.Position,
                NoSpinPlatePos = ns.Position
            };
            OrientHead(d, type.TiltClock);
            Ball.Launch(ReleasePoint, vel, spin);
            LastPitch = info;
            Pitched?.Invoke(info);
            return info;
        }

        /// <summary>
        /// Newton iteration on (elevation, azimuth) so the simulated pitch crosses the plate front at target.
        /// </summary>
        public Vector3 Aim(in PitchType type, Vector3 target, in AirState air, float dt, out BallState atPlate, out float timeToPlate)
        {
            float v = type.SpeedMph * BaseballSpec.MphToMs;
            Vector3 toT = target - ReleasePoint;
            float az = Mathf.Atan2(toT.x, -toT.z);
            float el = Mathf.Atan2(toT.y, new Vector2(toT.x, toT.z).magnitude) + 0.03f;
            atPlate = default;
            timeToPlate = 0f;

            for (int iter = 0; iter < 8; iter++)
            {
                Vector2 f = Miss(type, v, el, az, target, air, dt, out atPlate);
                if (f.magnitude < 0.002f) break;
                const float h = 1e-3f;
                Vector2 fe = Miss(type, v, el + h, az, target, air, dt, out _);
                Vector2 fa = Miss(type, v, el, az + h, target, air, dt, out _);
                // Jacobian columns
                Vector2 je = (fe - f) / h, ja = (fa - f) / h;
                float det = je.x * ja.y - ja.x * je.y;
                if (Mathf.Abs(det) < 1e-8f) break;
                float dEl = (f.x * ja.y - ja.x * f.y) / det;
                float dAz = (je.x * f.y - f.x * je.y) / det;
                el -= Mathf.Clamp(dEl, -0.1f, 0.1f);
                az -= Mathf.Clamp(dAz, -0.1f, 0.1f);
            }
            Miss(type, v, el, az, target, air, dt, out atPlate);
            timeToPlate = atPlate.Time;
            return Direction(el, az);
        }

        static Vector3 Direction(float el, float az) =>
            new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), -Mathf.Cos(az) * Mathf.Cos(el));

        Vector2 Miss(in PitchType type, float v, float el, float az, Vector3 target, in AirState air, float dt, out BallState atPlate)
        {
            Vector3 d = Direction(el, az);
            var s = new BallState { Position = ReleasePoint, Velocity = d * v, Spin = SpinFor(d, type.TiltClock, type.SpinRpm) };
            TrajectorySimulator.CrossPlaneZ(s, PlateFrontZ, dt, air, Integrator.SemiImplicitEuler, out atPlate);
            // residual: (height error, horizontal error)
            return new Vector2(atPlate.Position.y - target.y, atPlate.Position.x - target.x);
        }
    }
}
