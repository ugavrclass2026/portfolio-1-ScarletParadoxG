using System;
using UnityEngine;

namespace BattingTrainer
{
    public struct PitchType
    {
        public string Name;
        public string Short;
        public float SpeedMph;      // release speed
        public float SpinRpm;
        public float TiltClock;     // which way the spin makes the ball move, as a clock face seen from the catcher (12 = up)
    }

    public struct PitchInfo
    {
        public PitchType Type;
        public Vector3 ReleasePos, ReleaseVel, Spin;
        public Vector3 Target;
        public float TopWheelRpm, BottomWheelRpm;
        public float ReleaseTime;
        public float PredictedTimeToPlate;
        public Vector3 PredictedPlatePos;
        public Vector3 NoSpinPlatePos;       // same throw without spin; the difference is the spin's "break"
    }

    /// <summary>
    /// The launch system: a two-wheel pitching machine. The ball is squeezed between two wheels whose
    /// rims move at u1 and u2:
    ///     ball speed  v = (u1 + u2) / 2
    ///     spin        w = (u1 - u2) / (2 R)      (the faster wheel drags its side of the ball forward)
    /// Turning the wheel head around the throwing direction changes which way the spin points, and so
    /// which way the pitch breaks. To put the pitch where it wants, the machine "test-throws" it in the
    /// trajectory simulator, sees where it would cross the plate, corrects its aim and repeats.
    /// </summary>
    public class PitchingMachine : MonoBehaviour
    {
        // Average MLB speeds (Baseball Savant 2023-24). Spin and tilt were chosen so each pitch's
        // spin-induced movement matches the MLB average for that pitch type (see README).
        public static readonly PitchType[] Pitches =
        {
            new PitchType { Name = "Four-seam fastball", Short = "FF", SpeedMph = 94f, SpinRpm = 1810f, TiltClock = 11.1f },
            new PitchType { Name = "Sinker",             Short = "SI", SpeedMph = 93f, SpinRpm = 1630f, TiltClock = 9.9f },
            new PitchType { Name = "Changeup",           Short = "CH", SpeedMph = 85f, SpinRpm = 1200f, TiltClock = 9.75f },
            new PitchType { Name = "Slider",             Short = "SL", SpeedMph = 86f, SpinRpm = 360f,  TiltClock = 2.6f },
            new PitchType { Name = "Sweeper",            Short = "ST", SpeedMph = 82f, SpinRpm = 1130f, TiltClock = 2.85f },
            new PitchType { Name = "Curveball",          Short = "CU", SpeedMph = 79f, SpinRpm = 860f,  TiltClock = 4.6f },
            new PitchType { Name = "Batting practice",   Short = "BP", SpeedMph = 55f, SpinRpm = 650f, TiltClock = 12f },
        };

        [Header("Parts")]
        public Transform Head;               // wheel head; turned to the pitch's spin direction
        public Transform TopWheel, BottomWheel;
        public BallFlight Ball;
        public FieldEnvironment Environment;
        public float WheelRadius = 0.2032f;  // 16 in wheels
        public Vector3 ReleasePoint = new Vector3(-0.45f, BaseballSpec.ReleaseHeight, BaseballSpec.ReleaseDistance);

        [Header("Settings")]
        public int PitchIndex;
        public float SpeedOffsetMph;         // the user's +/- adjustment
        [Tooltip("Both wheels run at this fraction of full speed (difficulty). Speed and spin scale together, so the break stays the same.")]
        public float SpeedScale = 1f;
        public bool RandomMix;
        [Range(0f, 1f)] public float StrikeRate = 0.75f;

        public PitchInfo LastPitch { get; private set; }
        public event Action<PitchInfo> Pitched;

        float topRpm, bottomRpm, shownTopRpm, shownBottomRpm;
        public float WheelRpmAverage => 0.5f * (shownTopRpm + shownBottomRpm);
        public static float PlateFrontZ => BaseballSpec.PlateDepth;

        public PitchType CurrentType
        {
            get
            {
                var p = Pitches[PitchIndex];
                p.SpeedMph = Mathf.Max(30f, p.SpeedMph + SpeedOffsetMph) * SpeedScale;
                p.SpinRpm *= SpeedScale;
                return p;
            }
        }

        void Update()
        {
            // Wheels spin up toward their set speed and are drawn turning.
            float k = 1f - Mathf.Exp(-Time.deltaTime / 0.6f);
            shownTopRpm = Mathf.Lerp(shownTopRpm, topRpm, k);
            shownBottomRpm = Mathf.Lerp(shownBottomRpm, bottomRpm, k);
            if (TopWheel) TopWheel.Rotate(Vector3.up, shownTopRpm * 6f * Time.deltaTime, Space.Self);
            if (BottomWheel) BottomWheel.Rotate(Vector3.up, -shownBottomRpm * 6f * Time.deltaTime, Space.Self);
        }

        /// <summary>Sets the wheel speeds and head angle for the selected pitch and loads a ball.</summary>
        public void Prepare()
        {
            var type = CurrentType;
            float v = type.SpeedMph * BaseballSpec.MphToMs;
            float w = type.SpinRpm * BaseballSpec.RpmToRads;
            float u1 = v + BaseballSpec.BallRadius * w;     // so that (u1 + u2)/2 = v and (u1 - u2)/(2R) = w
            float u2 = v - BaseballSpec.BallRadius * w;
            topRpm = u1 / (2f * Mathf.PI * WheelRadius) * 60f;
            bottomRpm = u2 / (2f * Mathf.PI * WheelRadius) * 60f;
            TurnHead(Vector3.back, type.TiltClock);
            if (Ball && Ball.Phase != BallPhase.Pitched && Ball.Phase != BallPhase.Batted) Ball.Hold(ReleasePoint);
        }

        /// <summary>Direction the spin should push the ball, from the clock tilt (catcher's view: +x right, +y up).</summary>
        public static Vector3 BreakDirection(float clock)
        {
            float a = clock * 30f * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
        }

        /// <summary>
        /// Spin vector for a pitch thrown along d that should break toward the clock direction.
        /// The Magnus force points along spin x velocity, so the spin axis is d x breakDirection.
        /// </summary>
        public static Vector3 SpinFor(Vector3 d, float clock, float rpm)
        {
            Vector3 m = BreakDirection(clock);
            m = (m - Vector3.Dot(m, d) * d).normalized;     // make it perpendicular to the throw
            return Vector3.Cross(d, m) * (rpm * BaseballSpec.RpmToRads);
        }

        /// <summary>Faster wheel (local +y of the head) goes on the side opposite the break.</summary>
        void TurnHead(Vector3 d, float clock)
        {
            if (Head == null) return;
            Vector3 m = BreakDirection(clock);
            Head.rotation = Quaternion.LookRotation(d, -(m - Vector3.Dot(m, d) * d));
        }

        /// <summary>Random target at the front of the plate: inside the zone with probability StrikeRate.</summary>
        public Vector3 ChooseTarget(float zoneBottom, float zoneTop)
        {
            float halfW = BaseballSpec.PlateHalfWidth + BaseballSpec.BallRadius;
            float x, y;
            if (UnityEngine.Random.value < StrikeRate)
            {
                x = UnityEngine.Random.Range(-halfW * 0.85f, halfW * 0.85f);
                y = UnityEngine.Random.Range(zoneBottom + 0.05f, zoneTop - 0.05f);
            }
            else if (UnityEngine.Random.value < 0.5f)   // just off the side of the plate
            {
                x = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(halfW + 0.05f, halfW + 0.2f);
                y = UnityEngine.Random.Range(zoneBottom, zoneTop);
            }
            else                                        // just above or below the zone
            {
                x = UnityEngine.Random.Range(-halfW, halfW);
                y = UnityEngine.Random.value < 0.5f ? zoneTop + UnityEngine.Random.Range(0.05f, 0.2f)
                                                    : zoneBottom - UnityEngine.Random.Range(0.05f, 0.25f);
            }
            return new Vector3(x, Mathf.Max(0.15f, y), PlateFrontZ);
        }

        public PitchInfo Fire(Vector3 target)
        {
            if (RandomMix) PitchIndex = UnityEngine.Random.Range(0, Pitches.Length - 1);   // any real pitch, not BP (last)
            Prepare();
            var type = CurrentType;
            AirState air = Environment != null ? Environment.Air : AirState.Calm;
            float dt = Time.fixedDeltaTime;
            float speed = type.SpeedMph * BaseballSpec.MphToMs;

            // Aim: point at the target, test-throw, move the aim point by the miss, repeat.
            Vector3 aimPoint = target;
            Vector3 dir = Vector3.back;
            BallState atPlate = default;
            for (int i = 0; i < 10; i++)
            {
                dir = (aimPoint - ReleasePoint).normalized;
                var test = new BallState { Position = ReleasePoint, Velocity = dir * speed, Spin = SpinFor(dir, type.TiltClock, type.SpinRpm) };
                TrajectorySimulator.CrossPlaneZ(test, PlateFrontZ, dt, air, out atPlate);
                Vector3 miss = atPlate.Position - target;
                if (miss.magnitude < 0.002f) break;
                aimPoint -= miss;
            }

            Vector3 velocity = dir * speed;
            Vector3 spin = SpinFor(dir, type.TiltClock, type.SpinRpm);
            var noSpin = new BallState { Position = ReleasePoint, Velocity = velocity };
            TrajectorySimulator.CrossPlaneZ(noSpin, PlateFrontZ, dt, air, out BallState noSpinAtPlate);

            var info = new PitchInfo
            {
                Type = type,
                ReleasePos = ReleasePoint,
                ReleaseVel = velocity,
                Spin = spin,
                Target = target,
                TopWheelRpm = topRpm,
                BottomWheelRpm = bottomRpm,
                ReleaseTime = Time.time,
                PredictedTimeToPlate = atPlate.Time,
                PredictedPlatePos = atPlate.Position,
                NoSpinPlatePos = noSpinAtPlate.Position
            };
            TurnHead(dir, type.TiltClock);
            Ball.Launch(ReleasePoint, velocity, spin);
            LastPitch = info;
            Pitched?.Invoke(info);
            return info;
        }
    }
}
