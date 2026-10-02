using System;
using System.Collections;
using UnityEngine;

namespace BattingTrainer
{
    public struct ContactReport
    {
        public float Time;
        public Vector3 Point;              // contact point on the bat surface
        public Vector3 Normal;             // from bat axis toward ball
        public Vector3 BallVelocityIn, BallVelocityOut;
        public Vector3 BallSpinIn, BallSpinOut;
        public Vector3 BatPointVelocity;   // bat surface velocity at the contact point
        public float SweetSpotSpeed;       // m/s, Statcast-style bat speed (6 in from the tip)
        public float DistanceFromKnob;     // m
        public float DistanceFromSweetSpot;// m, + toward the tip
        public float Cor, EffectiveMass, CollisionEfficiency;
        public float NormalImpulse, FrictionImpulse;
        public bool Sliding;               // friction saturated (ball slid the whole contact)
        public int SubSteps;               // sweep resolution used for this step
    }

    public struct SwingMiss
    {
        public bool Valid;
        public float Gap;          // m, closest surface-to-surface distance during the pitch
        public bool BallAbove;     // ball passed above the bat
        public float PeakBatSpeed; // m/s at the sweet spot
        public float TimingMs;     // + = late (bat speed peaked after the ball reached the ideal contact point)
    }

    /// <summary>
    /// The tracked implement. The bat is rigidly attached to one controller's grip pose; it is a
    /// kinematic body whose pose and velocity come only from the tracked controller poses:
    ///  * Each frame the grip pose is pushed into a short history.
    ///  * Linear velocity: 3-point backward difference (2nd-order accurate, no lag);
    ///    angular velocity: from successive rotation deltas, linearly extrapolated to the newest sample.
    ///  * Each fixed step the physics pose is extrapolated from the newest sample to Time.fixedTime.
    /// Bat-ball contact is detected with a swept test (ball path vs. moving bat, sub-stepped so the
    /// relative motion per sub-step is at most R/4 ≈ 9 mm, then bisected), so it cannot tunnel at any
    /// swing or pitch speed. The response is an impulse model with effective bat mass, position
    /// dependent COR and Coulomb friction that transfers spin.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class TrackedBat : MonoBehaviour
    {
        public enum VelocityEstimator { BackwardDifference2, LeastSquares4 }

        [Header("Rig")]
        public Transform LeftGrip;
        public Transform RightGrip;
        public Transform BatVisual;
        public Rigidbody BatBody;           // kinematic proxy that follows the physics pose
        public BallFlight Ball;
        public TrainerInput Input;

        [Header("Attachment (grip-pose space; +z runs little finger -> thumb)")]
        public Hand BatHand = Hand.Right;
        public Vector3 KnobOffset = new Vector3(0f, -0.005f, -0.075f);
        public Vector3 BatTiltEuler = new Vector3(0f, 0f, 0f);

        [Header("Tracking")]
        public VelocityEstimator Estimator = VelocityEstimator.BackwardDifference2;
        [Tooltip("Max time the physics pose is extrapolated past the newest tracking sample.")]
        public float MaxExtrapolation = 0.03f;

        [Header("Contact")]
        public float Friction = BaseballSpec.BatFriction;
        public float ContactCooldown = 0.12f;

        public BatModel Model { get; } = new BatModel();
        public event Action<ContactReport> Contact;

        public Vector3 GripVelocity { get; private set; }
        public Vector3 GripAngularVelocity { get; private set; }
        public float SweetSpotSpeed { get; private set; }
        public bool HasTracking => count >= 3;
        public Transform Grip => BatHand == Hand.Right ? RightGrip : LeftGrip;

        struct Sample { public float T; public Vector3 P; public Quaternion Q; }
        const int HistorySize = 8;
        readonly Sample[] history = new Sample[HistorySize];
        int head = -1, count;

        BatPose prevPose, currPose;
        Vector3 ballPrevPos, ballPrevVel, ballPrevSpin;
        bool stepPending;
        float lastContactTime = -10f;

        // swing tracking for misses / timing
        float missGap = float.MaxValue; bool missAbove; float peakSpeed, peakSpeedTime;
        float idealContactTime = -1f;
        public float IdealContactZ = 0.75f; // plate front (0.43 m) + ~0.3 m out in front

        void Awake()
        {
            if (BatBody != null && Ball != null)
            {
                foreach (var c in BatBody.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(c, Ball.GetComponent<Collider>());
            }
            if (BatVisual != null)
            {
                var mf = BatVisual.GetComponent<MeshFilter>();
                if (mf != null && (mf.sharedMesh == null || mf.sharedMesh.name != "WoodBat34")) mf.sharedMesh = Model.BuildMesh();
            }
            AttachVisual();
        }

        void OnEnable() => StartCoroutine(PostPhysicsStep());

        public void SetHand(Hand hand)
        {
            BatHand = hand;
            count = 0; head = -1;
            prevPose.Valid = currPose.Valid = false;
            AttachVisual();
        }

        void AttachVisual()
        {
            if (BatVisual == null || Grip == null) return;
            BatVisual.SetParent(Grip, false);
            BatVisual.localPosition = KnobOffset;
            BatVisual.localRotation = Quaternion.Euler(BatTiltEuler);
        }

        // ---------------------------------------------------------------- tracking
        void LateUpdate()
        {
            Transform g = Grip;
            if (g == null) return;
            head = (head + 1) % HistorySize;
            history[head] = new Sample { T = Time.time, P = g.position, Q = g.rotation };
            count = Mathf.Min(count + 1, HistorySize);
            EstimateVelocity();

            Vector3 ss = KnobWorld(g.position, g.rotation) + AxisWorld(g.rotation) * Model.SweetSpot;
            SweetSpotSpeed = PointVelocity(ss, g.position).magnitude;
        }

        Sample Hist(int back) => history[((head - back) % HistorySize + HistorySize) % HistorySize];

        void EstimateVelocity()
        {
            if (count < 3) { GripVelocity = Vector3.zero; GripAngularVelocity = Vector3.zero; return; }
            Sample s0 = Hist(0), s1 = Hist(1), s2 = Hist(2);
            float h1 = s0.T - s1.T, h2 = s1.T - s2.T;
            if (h1 <= 1e-5f || h2 <= 1e-5f) return;

            if (Estimator == VelocityEstimator.LeastSquares4 && count >= 4)
            {
                // Least-squares slope over 4 samples (smoother, lags by ~1.5 frames).
                float tm = 0; Vector3 pm = Vector3.zero;
                for (int i = 0; i < 4; i++) { tm += Hist(i).T; pm += Hist(i).P; }
                tm /= 4; pm /= 4;
                float den = 0; Vector3 num = Vector3.zero;
                for (int i = 0; i < 4; i++) { float dt = Hist(i).T - tm; den += dt * dt; num += dt * (Hist(i).P - pm); }
                GripVelocity = num / Mathf.Max(den, 1e-8f);
            }
            else
            {
                // 2nd-order backward difference for non-uniform spacing (Lagrange derivative at t0).
                Vector3 d01 = (s0.P - s1.P) / h1, d12 = (s1.P - s2.P) / h2;
                GripVelocity = d01 + (d01 - d12) * (h1 / (h1 + h2));
            }

            Vector3 w01 = AngularVelocity(s1.Q, s0.Q, h1);
            Vector3 w12 = AngularVelocity(s2.Q, s1.Q, h2);
            // w01 is centred at t0 - h1/2: extrapolate half a frame to t0.
            GripAngularVelocity = w01 + (w01 - w12) * (0.5f * h1 / (0.5f * (h1 + h2)));
        }

        /// <summary>World angular velocity (rad/s) taking rotation a to b in dt; Unity convention, v = w x r.</summary>
        public static Vector3 AngularVelocity(Quaternion a, Quaternion b, float dt)
        {
            Quaternion d = b * Quaternion.Inverse(a);
            if (d.w < 0f) { d.x = -d.x; d.y = -d.y; d.z = -d.z; d.w = -d.w; }
            d.ToAngleAxis(out float angle, out Vector3 axis);
            if (float.IsNaN(axis.x) || angle < 1e-4f) return Vector3.zero;
            return axis * (angle * Mathf.Deg2Rad / dt);
        }

        Vector3 KnobWorld(Vector3 gp, Quaternion gq) => gp + gq * KnobOffset;
        Vector3 AxisWorld(Quaternion gq) => gq * (Quaternion.Euler(BatTiltEuler) * Vector3.forward);
        Quaternion BatRotation(Quaternion gq) => gq * Quaternion.Euler(BatTiltEuler);

        /// <summary>Velocity of a point rigidly attached to the grip: v = v_grip + w x (p - grip).</summary>
        public Vector3 PointVelocity(Vector3 point, Vector3 gripPos) =>
            GripVelocity + Vector3.Cross(GripAngularVelocity, point - gripPos);

        BatPose Extrapolate(float t)
        {
            Sample s = Hist(0);
            float dt = Mathf.Clamp(t - s.T, -MaxExtrapolation, MaxExtrapolation);
            Vector3 w = GripAngularVelocity;
            float ang = w.magnitude * dt * Mathf.Rad2Deg;
            Quaternion q = ang > 1e-5f ? Quaternion.AngleAxis(ang, w.normalized) * s.Q : s.Q;
            return new BatPose { P = s.P + GripVelocity * dt, Q = q, T = t, Valid = true };
        }

        // ---------------------------------------------------------------- physics step
        void FixedUpdate()
        {
            if (count < 3) return;
            prevPose = currPose.Valid ? currPose : Extrapolate(Time.fixedTime - Time.fixedDeltaTime);
            currPose = Extrapolate(Time.fixedTime);

            if (BatBody != null)
            {
                BatBody.MovePosition(KnobWorld(currPose.P, currPose.Q));
                BatBody.MoveRotation(BatRotation(currPose.Q));
            }

            if (Ball != null && !Ball.Body.isKinematic)
            {
                ballPrevPos = Ball.Body.position;
                ballPrevVel = Ball.Body.linearVelocity;
                ballPrevSpin = Ball.Body.angularVelocity;
                stepPending = true;
            }
        }

        IEnumerator PostPhysicsStep()
        {
            var wait = new WaitForFixedUpdate();
            while (true)
            {
                yield return wait;
                if (!stepPending) continue;
                stepPending = false;
                if (Ball == null || Ball.Body.isKinematic || !prevPose.Valid) continue;
                Sweep();
            }
        }

        BatGeometry Geometry => new BatGeometry { Model = Model, KnobOffset = KnobOffset, Tilt = Quaternion.Euler(BatTiltEuler) };

        void Sweep()
        {
            Vector3 b0 = ballPrevPos, b1 = Ball.Body.position;
            float dt = Time.fixedDeltaTime;
            BatGeometry g = Geometry;

            // Broad phase: skip when the ball is nowhere near the bat this step.
            Vector3 gripMid = (prevPose.P + currPose.P) * 0.5f;
            float reach = Model.Length + 0.3f + (b1 - b0).magnitude + (currPose.P - prevPose.P).magnitude;
            TrackIdealTime(b0, b1);
            if (Vector3.Distance(gripMid, (b0 + b1) * 0.5f) > reach + 0.5f) return;

            int n = BatBallCollision.SubStepsFor(g, prevPose, currPose, b0, b1);
            float sHit = BatBallCollision.FirstContact(g, prevPose, currPose, b0, b1, n, out float minGap, out bool above);
            if (Ball.Phase == BallPhase.Pitched && minGap < missGap) { missGap = minGap; missAbove = above; }

            bool canHit = Time.time - lastContactTime > ContactCooldown && Ball.Phase != BallPhase.Held;
            if (sHit < 0f || !canHit) return;
            Resolve(g, sHit, b0, b1, dt, n);
        }

        void Resolve(in BatGeometry g, float s, Vector3 b0, Vector3 b1, float dt, int subSteps)
        {
            BatBallCollision.Gap(g, prevPose, currPose, b0, b1, s, out Vector3 c, out BatPose pose, out float u, out Vector3 axisPoint);
            Vector3 n = c - axisPoint;
            float len = n.magnitude;
            Vector3 vBall = Vector3.Lerp(ballPrevVel, Ball.Body.linearVelocity, s);
            n = len > 1e-6f ? n / len : -vBall.normalized;
            Vector3 contact = axisPoint + n * Model.RadiusAt(u);

            Vector3 vPoint = PointVelocity(contact, pose.P);
            Vector3 wBall = ballPrevSpin;
            float e = Model.Cor(u);
            float mEff = Model.EffectiveMass(u);
            var r = BatBallCollision.Solve(vBall, wBall, vPoint, n, e, mEff, Friction);
            if (r.Separating) return;
            Vector3 vOut = r.VelocityOut, wOut = r.SpinOut;

            // Place the ball at the contact and fly out for the rest of the step.
            Vector3 pos = c + n * 0.002f + vOut * ((1f - s) * dt);
            Ball.Body.position = pos;
            Ball.transform.position = pos;
            Ball.Body.linearVelocity = vOut;
            Ball.Body.angularVelocity = wOut;
            Ball.MarkBatted();
            lastContactTime = Time.time;

            Vector3 knob = KnobWorld(pose.P, pose.Q);
            Vector3 ss = knob + AxisWorld(pose.Q) * Model.SweetSpot;
            var report = new ContactReport
            {
                Time = Time.time,
                Point = contact,
                Normal = n,
                BallVelocityIn = vBall,
                BallVelocityOut = vOut,
                BallSpinIn = wBall,
                BallSpinOut = wOut,
                BatPointVelocity = vPoint,
                SweetSpotSpeed = PointVelocity(ss, pose.P).magnitude,
                DistanceFromKnob = u,
                DistanceFromSweetSpot = u - Model.SweetSpot,
                Cor = e,
                EffectiveMass = mEff,
                CollisionEfficiency = Model.CollisionEfficiency(u),
                NormalImpulse = r.NormalImpulse,
                FrictionImpulse = r.FrictionImpulse,
                Sliding = r.Sliding,
                SubSteps = subSteps
            };

            // Haptics: a sweet-spot hit feels soft; off the sweet spot the bat vibrates and stings.
            if (Input != null)
            {
                float sting = 1f - Mathf.Clamp01((e - 0.15f) / (BaseballSpec.BatCorMax - 0.15f));
                Input.Haptic(BatHand, 0.35f + 0.65f * sting, 0.04f + 0.10f * sting);
            }
            Contact?.Invoke(report);
        }

        // ---------------------------------------------------------------- swing feedback
        void TrackIdealTime(Vector3 b0, Vector3 b1)
        {
            if (Ball.Phase != BallPhase.Pitched) return;
            if (idealContactTime < 0f && b0.z > IdealContactZ && b1.z <= IdealContactZ)
            {
                float frac = (b0.z - IdealContactZ) / (b0.z - b1.z);
                idealContactTime = Time.fixedTime - Time.fixedDeltaTime + frac * Time.fixedDeltaTime;
            }
        }

        void Update()
        {
            if (Ball != null && Ball.Phase == BallPhase.Pitched && SweetSpotSpeed > peakSpeed)
            {
                peakSpeed = SweetSpotSpeed;
                peakSpeedTime = Time.time;
            }
        }

        public void ResetSwingTracking()
        {
            missGap = float.MaxValue; missAbove = false;
            peakSpeed = 0f; peakSpeedTime = -1f; idealContactTime = -1f;
        }

        public SwingMiss GetMiss()
        {
            return new SwingMiss
            {
                Valid = missGap < float.MaxValue,
                Gap = missGap,
                BallAbove = missAbove,
                PeakBatSpeed = peakSpeed,
                TimingMs = (peakSpeedTime > 0f && idealContactTime > 0f) ? (peakSpeedTime - idealContactTime) * 1000f : float.NaN
            };
        }
    }
}
