using System;
using System.Collections;
using UnityEngine;

namespace BattingTrainer
{
    public struct ContactReport
    {
        public Vector3 Point;                 // where the ball touched the bat
        public Vector3 BallVelocityIn, BallVelocityOut;
        public Vector3 BallSpinOut;
        public Vector3 BatPointVelocity;      // bat surface velocity at the contact point
        public float SweetSpotSpeed;          // m/s, "bat speed" measured 6 in from the tip (Statcast definition)
        public float DistanceFromSweetSpot;   // m, + toward the tip
        public float Cor, CollisionEfficiency;
    }

    /// <summary>Where a missed ball passed the bat. Unclear = the bat was not in its path (a timing miss).</summary>
    public enum MissSide { Unclear, Above, Below }

    public struct SwingMiss
    {
        public float Gap;          // m, closest the ball came to the hit zone
        public MissSide Side;      // which side of the bat the ball was on at that moment
        public float PeakBatSpeed; // m/s at the sweet spot
        public float TimingMs;     // + = late (bat speed peaked after the ball reached the contact point)
    }

    /// <summary>
    /// The bat, held by one tracked controller. It is a kinematic body: it goes exactly where the
    /// controller goes, and its velocity is worked out from the controller's tracked poses.
    ///  1. Every frame (LateUpdate) the grip pose is stored with its time.
    ///  2. Velocity: linear from the last three positions, angular from the change in rotation.
    ///  3. Every physics step the pose is predicted forward to the physics time, and the kinematic
    ///     Rigidbody is moved there.
    ///  4. After PhysX has moved the ball, the bat's motion and the ball's motion over that step are
    ///     swept against each other (BatBallCollision); on contact the impulse sets the ball's new
    ///     velocity and spin.
    /// Hit assist: the bat's hit zone is HitZoneBonus metres fatter than the real barrel. Because the
    /// contact direction is still taken from the real geometry, a ball that only clips the edge of the
    /// zone is hit at a glancing angle (pop-up or grounder), just like a real near-miss.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class TrackedBat : MonoBehaviour
    {
        [Header("Rig")]
        public Transform LeftGrip;
        public Transform RightGrip;
        public Transform BatVisual;
        public Transform HitZoneVisual;     // translucent tube around the barrel showing the hit zone
        public Rigidbody BatBody;           // kinematic body that follows the bat
        public BallFlight Ball;
        public TrainerInput Input;

        [Header("Attachment (grip space: +z runs from little finger to thumb)")]
        public Hand BatHand = Hand.Right;
        public Vector3 KnobOffset = new Vector3(0f, -0.005f, -0.075f);
        public Vector3 BatTiltEuler = Vector3.zero;

        [Header("Hit assist")]
        [Tooltip("Extra radius (m) around the barrel that still counts as contact. Set by the difficulty.")]
        public float HitZoneBonus = 0.06f;

        public BatModel Model { get; } = new BatModel();
        public event Action<ContactReport> Contact;

        public Vector3 GripVelocity { get; private set; }
        public Vector3 GripAngularVelocity { get; private set; }
        public float SweetSpotSpeed { get; private set; }
        /// <summary>What the bat is attached to: the bat-hand controller, or a stand-in (the "play for me" swing).</summary>
        public Transform Grip => gripOverride != null ? gripOverride : (BatHand == Hand.Right ? RightGrip : LeftGrip);
        Transform gripOverride;

        // last three tracked samples (0 = newest)
        readonly Vector3[] samplePos = new Vector3[3];
        readonly Quaternion[] sampleRot = new Quaternion[3];
        readonly float[] sampleTime = new float[3];
        int sampleCount;

        BatPose prevPose, currPose;
        Vector3 ballPosBeforeStep, ballVelBeforeStep, ballSpinBeforeStep;
        bool stepPending;
        float lastContactTime = -10f;

        // swing tracking for miss / timing feedback
        float missGap = float.MaxValue; MissSide missSide; float peakSpeed, peakSpeedTime = -1f, idealContactTime = -1f;
        public float IdealContactZ = 0.75f;   // ~30 cm in front of the plate

        BatGeometry Geometry => new BatGeometry
        {
            Model = Model, KnobOffset = KnobOffset, Tilt = Quaternion.Euler(BatTiltEuler), HitZoneBonus = HitZoneBonus
        };

        void Awake()
        {
            if (BatBody != null && Ball != null)
                foreach (var c in BatBody.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(c, Ball.GetComponent<Collider>());   // contact is handled here, not by PhysX
            if (BatVisual != null && BatVisual.TryGetComponent(out MeshFilter mf)) mf.sharedMesh = Model.BuildMesh();
            AttachVisual();
        }

        void OnEnable() => StartCoroutine(AfterPhysicsStep());

        public void SetHand(Hand hand)
        {
            BatHand = hand;
            Reattach();
        }

        /// <summary>Attach the bat to another transform instead of the controller (null = back to the hand).</summary>
        public void SetGripOverride(Transform grip)
        {
            gripOverride = grip;
            Reattach();
        }

        void Reattach()
        {
            sampleCount = 0;                         // old samples belong to the previous grip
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

        // ------------------------------------------------------------ tracking
        void LateUpdate()
        {
            Transform g = Grip;
            if (g == null) return;
            for (int i = 2; i > 0; i--) { samplePos[i] = samplePos[i - 1]; sampleRot[i] = sampleRot[i - 1]; sampleTime[i] = sampleTime[i - 1]; }
            samplePos[0] = g.position; sampleRot[0] = g.rotation; sampleTime[0] = Time.time;
            sampleCount = Mathf.Min(sampleCount + 1, 3);
            EstimateVelocity();

            Vector3 sweetSpot = Geometry.Knob(new BatPose { P = g.position, Q = g.rotation })
                              + Geometry.Axis(new BatPose { P = g.position, Q = g.rotation }) * Model.SweetSpot;
            SweetSpotSpeed = PointVelocity(sweetSpot, g.position).magnitude;

            if (HitZoneVisual != null)
            {
                HitZoneVisual.gameObject.SetActive(HitZoneBonus > 0.001f);
                float d = 2f * (BaseballSpec.BatBarrelRadius + HitZoneBonus);
                HitZoneVisual.localScale = new Vector3(d, HitZoneVisual.localScale.y, d);
            }
        }

        void EstimateVelocity()
        {
            if (sampleCount < 3) { GripVelocity = GripAngularVelocity = Vector3.zero; return; }
            float h1 = sampleTime[0] - sampleTime[1], h2 = sampleTime[1] - sampleTime[2];
            if (h1 <= 1e-5f || h2 <= 1e-5f) return;

            // Linear: velocities over the last two frames, extrapolated to the newest sample
            // (a 3-point backward difference - accurate for a swinging, accelerating bat, with no lag).
            Vector3 v01 = (samplePos[0] - samplePos[1]) / h1;
            Vector3 v12 = (samplePos[1] - samplePos[2]) / h2;
            GripVelocity = v01 + (v01 - v12) * (h1 / (h1 + h2));

            // Angular: rotation from one frame to the next, as axis * angle / dt.
            Vector3 w01 = AngularVelocity(sampleRot[1], sampleRot[0], h1);
            Vector3 w12 = AngularVelocity(sampleRot[2], sampleRot[1], h2);
            GripAngularVelocity = w01 + (w01 - w12) * (h1 / (h1 + h2));
        }

        static Vector3 AngularVelocity(Quaternion from, Quaternion to, float dt)
        {
            Quaternion d = to * Quaternion.Inverse(from);
            d.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;                       // take the short way round
            if (float.IsNaN(axis.x) || Mathf.Abs(angle) < 1e-4f) return Vector3.zero;
            return axis * (angle * Mathf.Deg2Rad / dt);
        }

        /// <summary>Velocity of a point fixed to the bat: v = v_grip + w x (point - grip).</summary>
        public Vector3 PointVelocity(Vector3 point, Vector3 gripPos) =>
            GripVelocity + Vector3.Cross(GripAngularVelocity, point - gripPos);

        /// <summary>Predicts the grip pose at time t from the newest sample and the estimated velocities.</summary>
        BatPose PoseAt(float t)
        {
            float dt = Mathf.Clamp(t - sampleTime[0], -0.03f, 0.03f);
            Vector3 w = GripAngularVelocity;
            Quaternion turn = Quaternion.AngleAxis(w.magnitude * dt * Mathf.Rad2Deg, w.sqrMagnitude > 1e-8f ? w.normalized : Vector3.up);
            return new BatPose { P = samplePos[0] + GripVelocity * dt, Q = turn * sampleRot[0], Valid = true };
        }

        // ------------------------------------------------------------ physics step
        void FixedUpdate()
        {
            if (sampleCount < 3) return;
            prevPose = currPose.Valid ? currPose : PoseAt(Time.fixedTime - Time.fixedDeltaTime);
            currPose = PoseAt(Time.fixedTime);

            if (BatBody != null)
            {
                BatBody.MovePosition(Geometry.Knob(currPose));
                BatBody.MoveRotation(currPose.Q * Quaternion.Euler(BatTiltEuler));
            }

            if (Ball != null && !Ball.Body.isKinematic)
            {
                ballPosBeforeStep = Ball.Body.position;
                ballVelBeforeStep = Ball.Body.linearVelocity;
                ballSpinBeforeStep = Ball.Body.angularVelocity;
                stepPending = true;
            }
        }

        IEnumerator AfterPhysicsStep()
        {
            var wait = new WaitForFixedUpdate();   // resumes after PhysX has simulated the step
            while (true)
            {
                yield return wait;
                if (!stepPending) continue;
                stepPending = false;
                if (Ball != null && !Ball.Body.isKinematic && prevPose.Valid) CheckForHit();
            }
        }

        void CheckForHit()
        {
            Vector3 b0 = ballPosBeforeStep, b1 = Ball.Body.position;
            TrackIdealContactTime(b0, b1);

            // Quick reject when the ball is nowhere near the bat this step.
            if (Vector3.Distance(currPose.P, b1) > Model.Length + 1f + (b1 - b0).magnitude) return;

            BatGeometry g = Geometry;
            float s = BatBallCollision.FirstContact(g, prevPose, currPose, b0, b1, out float gap, out MissSide side);
            if (Ball.Phase == BallPhase.Pitched && gap < missGap) { missGap = gap; missSide = side; }
            if (s < 0f || Time.time - lastContactTime < 0.12f) return;

            // Geometry at the moment of contact.
            BatBallCollision.Gap(g, prevPose, currPose, b0, b1, s, out Vector3 ballCentre, out BatPose pose, out float x, out Vector3 axisPoint);
            Vector3 normal = (ballCentre - axisPoint).normalized;          // from the bat's axis out to the ball
            Vector3 contact = axisPoint + normal * Model.RadiusAt(x);
            Vector3 batVel = PointVelocity(contact, pose.P);
            Vector3 ballVel = Vector3.Lerp(ballVelBeforeStep, Ball.Body.linearVelocity, s);

            float e = Model.Cor(x);
            var r = BatBallCollision.Solve(ballVel, ballSpinBeforeStep, batVel, normal, e, BaseballSpec.BatEffectiveMass, BaseballSpec.BatFriction);
            if (r.VelocityOut == ballVel) return;                          // already moving away

            // Put the ball at the contact point and let it fly out for the rest of the step.
            Vector3 pos = ballCentre + r.VelocityOut * ((1f - s) * Time.fixedDeltaTime);
            Ball.Body.position = pos;
            Ball.transform.position = pos;
            Ball.Body.linearVelocity = r.VelocityOut;
            Ball.Body.angularVelocity = r.SpinOut;
            Ball.MarkBatted();
            lastContactTime = Time.time;

            Vector3 sweetSpot = g.Knob(pose) + g.Axis(pose) * Model.SweetSpot;
            var report = new ContactReport
            {
                Point = contact,
                BallVelocityIn = ballVel,
                BallVelocityOut = r.VelocityOut,
                BallSpinOut = r.SpinOut,
                BatPointVelocity = batVel,
                SweetSpotSpeed = PointVelocity(sweetSpot, pose.P).magnitude,
                DistanceFromSweetSpot = x - Model.SweetSpot,
                Cor = e,
                CollisionEfficiency = Model.CollisionEfficiency(x)
            };

            // Haptics: soft on the sweet spot, a longer "sting" off it.
            if (Input != null)
            {
                float sting = 1f - Mathf.InverseLerp(0.15f, BaseballSpec.BatCorMax, e);
                Input.Haptic(BatHand, 0.35f + 0.65f * sting, 0.04f + 0.10f * sting);
            }
            Contact?.Invoke(report);
        }

        // ------------------------------------------------------------ swing feedback
        void TrackIdealContactTime(Vector3 b0, Vector3 b1)
        {
            if (Ball.Phase != BallPhase.Pitched || idealContactTime >= 0f) return;
            if (b0.z > IdealContactZ && b1.z <= IdealContactZ)
            {
                float frac = (b0.z - IdealContactZ) / (b0.z - b1.z);
                idealContactTime = Time.fixedTime - Time.fixedDeltaTime * (1f - frac);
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
            missGap = float.MaxValue; missSide = MissSide.Unclear;
            peakSpeed = 0f; peakSpeedTime = -1f; idealContactTime = -1f;
        }

        public SwingMiss GetMiss() => new SwingMiss
        {
            Gap = missGap,
            Side = missSide,
            PeakBatSpeed = peakSpeed,
            TimingMs = (peakSpeedTime > 0f && idealContactTime > 0f) ? (peakSpeedTime - idealContactTime) * 1000f : float.NaN
        };
    }
}
