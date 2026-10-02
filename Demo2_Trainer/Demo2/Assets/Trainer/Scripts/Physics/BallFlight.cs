using System;
using UnityEngine;

namespace BattingTrainer
{
    public enum BallPhase { Held, Pitched, Batted, Dead }

    /// <summary>
    /// The live baseball. Gravity comes from PhysX; drag, Magnus lift and spin decay are added each
    /// fixed step from <see cref="AeroModel"/>. Bounce/friction against the ground are PhysX contacts,
    /// with rolling resistance and grass-blade drag added here from the <see cref="SurfaceProperties"/>
    /// under the ball.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class BallFlight : MonoBehaviour
    {
        public FieldEnvironment Environment;

        public Rigidbody Body { get; private set; }
        public BallPhase Phase { get; private set; } = BallPhase.Held;
        public float PhaseStartTime { get; private set; }
        public AeroModel.Breakdown LastAero { get; private set; }
        public bool OnGround => groundContactFrames > 0;

        /// <summary>Fired on every PhysX contact: surface, contact point, normal approach speed (m/s).</summary>
        public event Action<SurfaceProperties, Vector3, float> Bounced;

        int groundContactFrames;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Configure(Body);
        }

        public static void Configure(Rigidbody rb)
        {
            rb.mass = BaseballSpec.BallMass;
            rb.useGravity = true;
            rb.linearDamping = 0f;           // drag is applied explicitly by AeroModel
            rb.angularDamping = 0f;          // spin decay is applied explicitly
            rb.maxAngularVelocity = 1000f;   // default 7 rad/s would clamp a 2300 rpm (241 rad/s) fastball
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            // Speculative CCD: measured in Play mode (PhysicsProbe / VALIDATION_PLAYMODE.md), sweep-based
            // ContinuousDynamic let a 50 m/s ball sink 24 cm into the ground before the solver pushed it
            // out (identical to Discrete), while ContinuousSpeculative stopped it at the surface.
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.automaticInertiaTensor = false;
            float i = BaseballSpec.BallInertia;
            rb.inertiaTensor = new Vector3(i, i, i);
            rb.inertiaTensorRotation = Quaternion.identity;
        }

        public void Hold(Vector3 position)
        {
            Body.isKinematic = true;
            Body.position = position;
            transform.position = position;
            SetPhase(BallPhase.Held);
        }

        public void Launch(Vector3 position, Vector3 velocity, Vector3 spin)
        {
            Body.isKinematic = false;
            Body.position = position;
            transform.position = position;
            Body.linearVelocity = velocity;
            Body.angularVelocity = spin;
            for (int i = 0; i < VelocityHistory; i++) { velHistory[i] = velocity; spinHistory[i] = spin; }
            Body.WakeUp();
            groundContactFrames = 0;
            SetPhase(BallPhase.Pitched);
        }

        /// <summary>Called by the bat after it has applied the collision impulse.</summary>
        public void MarkBatted()
        {
            SetPhase(BallPhase.Batted);
            for (int i = 0; i < VelocityHistory; i++) { velHistory[i] = Body.linearVelocity; spinHistory[i] = Body.angularVelocity; }
        }

        public void Kill() => SetPhase(BallPhase.Dead);

        void SetPhase(BallPhase p)
        {
            Phase = p;
            PhaseStartTime = Time.time;
        }

        public BallState State => new BallState
        {
            Position = Body.position,
            Velocity = Body.linearVelocity,
            Spin = Body.angularVelocity,
            Time = Time.fixedTime
        };

        void FixedUpdate()
        {
            if (Body.isKinematic) return;

            Vector3 wind = Environment != null ? Environment.WindAt(Body.position) : Vector3.zero;
            float rho = Environment != null ? Environment.Density : 1.204f;
            historyHead = (historyHead + 1) % VelocityHistory;
            velHistory[historyHead] = Body.linearVelocity;
            spinHistory[historyHead] = Body.angularVelocity;
            Vector3 a = AeroModel.Acceleration(Body.linearVelocity, Body.angularVelocity, wind, rho, out var b);
            LastAero = b;
            Body.AddForce(a, ForceMode.Acceleration);

            // Exponential spin decay (air torque), omega(t) = omega0 exp(-t/tau).
            Body.angularVelocity *= Mathf.Exp(-Time.fixedDeltaTime / BaseballSpec.SpinDecayTime);

            ApplyGroundEffects();
            if (groundContactFrames > 0) groundContactFrames--;
            touchedGround = false;
        }

        bool touchedGround;
        // Pre-step velocities of the last few steps. Speculative CCD removes the approach velocity in
        // the step *before* PhysX reports the contact, so the true impact velocity is the most
        // approaching one in this short history.
        const int VelocityHistory = 3;
        readonly Vector3[] velHistory = new Vector3[VelocityHistory];
        readonly Vector3[] spinHistory = new Vector3[VelocityHistory];
        int historyHead;

        [Tooltip("Impacts faster than this (normal speed, m/s) use the impulse bounce model; slower contacts are left to PhysX.")]
        public float ImpactModelThreshold = 1.0f;
        public static bool DebugImpacts = false;

        /// <summary>
        /// Impact bounce. PhysX resolves the contact (no penetration, correct normal rebound), but its
        /// friction during a one-step impact is close to zero (measured: 0.1 % loss of tangential speed
        /// where Coulomb friction predicts 22 %, VALIDATION_PLAYMODE.md), so a skipping ball would neither slow down nor pick up
        /// spin. For real impacts we therefore replace PhysX's result with the same impulse model used
        /// for the bat (restitution e normal to the surface; Coulomb friction mu, capped when the
        /// contact point stops slipping), with e and mu taken from the surface's PhysicsMaterial.
        /// Cross, "Grip-slip behavior of a bouncing ball", Am. J. Phys. 70, 1093 (2002).
        /// </summary>
        void ImpactBounce(Collision c)
        {
            if (Body.isKinematic) return;
            // PhysX's contact normal (the speculative contact point can lag the body position, so it
            // must not be used to build the normal). Orient it against the approach.
            Vector3 n = c.GetContact(0).normal;
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();
            // Point it from the surface toward the ball: floors face up; for walls (box colliders)
            // use the closest point on the collider.
            if (Mathf.Abs(n.y) > 0.5f || c.collider is MeshCollider) { if (n.y < 0f) n = -n; }
            else
            {
                Vector3 toBall = Body.position - c.collider.ClosestPoint(Body.position);
                if (toBall.sqrMagnitude > 1e-8f && Vector3.Dot(toBall, n) < 0f) n = -n;
            }
            int best = historyHead;
            float vn = float.MaxValue;
            for (int i = 0; i < VelocityHistory; i++)
            {
                float d = Vector3.Dot(velHistory[i], n);
                if (d < vn) { vn = d; best = i; }
            }
            if (DebugImpacts) Debug.Log($"[Impact] {name} on {c.collider.name}: n {n} vn {vn:0.00} hist {velHistory[0]} {velHistory[1]} {velHistory[2]} now {Body.linearVelocity}");
            if (-vn < ImpactModelThreshold) return;
            Vector3 vIn = velHistory[best], wIn = spinHistory[best];
            var pm = c.collider.sharedMaterial;
            float e = pm != null ? pm.bounciness : 0f;
            float mu = pm != null ? pm.dynamicFriction : 0.6f;
            var r = BatBallCollision.Solve(vIn, wIn, Vector3.zero, n, e, 1e6f, mu);
            if (r.Separating) return;
            Body.linearVelocity = r.VelocityOut;
            Body.angularVelocity = r.SpinOut;
            LastImpact = r;
            // The impact is consumed: don't let the same approach velocity be reused by a re-contact.
            for (int i = 0; i < VelocityHistory; i++) { velHistory[i] = r.VelocityOut; spinHistory[i] = r.SpinOut; }
        }

        public BatBallCollision.ImpulseResult LastImpact { get; private set; }
        public SurfaceProperties SurfaceBelow { get; private set; }

        /// <summary>
        /// Surface effects PhysX does not model, applied once per step from the topmost surface under
        /// the ball (one short raycast), so overlapping colliders can never double-count:
        ///  * rolling resistance C_rr m g while the ball is in contact (it acts as a torque at the
        ///    contact; with PhysX friction keeping v = wR the ball decelerates at 5/7 C_rr g);
        ///  * blade drag: a ball skipping or rolling through grass is slowed by the blades even
        ///    between PhysX contacts — a speed-proportional horizontal drag while the bottom of the
        ///    ball is inside the blade layer.
        /// </summary>
        void ApplyGroundEffects()
        {
            Vector3 p = Body.position;
            SurfaceBelow = null;
            if (p.y > 0.6f) return;
            if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, 0.6f, ~0, QueryTriggerInteraction.Ignore)) return;
            var surface = hit.collider.GetComponentInParent<SurfaceProperties>();
            SurfaceBelow = surface;
            if (surface == null) return;

            Vector3 v = Body.linearVelocity;
            Vector3 vh = new Vector3(v.x, 0f, v.z);
            float speed = vh.magnitude;
            float dt = Time.fixedDeltaTime;

            if (surface.BladeDrag > 0f && hit.distance - BaseballSpec.BallRadius <= surface.BladeHeight && speed > 1e-4f)
            {
                float k = Mathf.Min(1f, surface.BladeDrag * dt);
                v -= vh * k;
                vh *= 1f - k;
                speed *= 1f - k;
            }

            if (touchedGround && surface.RollingResistance > 0f && hit.distance - BaseballSpec.BallRadius < 0.01f)
            {
                float dv = surface.RollingResistance * 9.81f * dt;
                if (speed <= dv)
                {
                    v = new Vector3(0f, v.y, 0f);
                    Body.angularVelocity = Vector3.zero;
                }
                else v -= vh / speed * dv;
            }
            Body.linearVelocity = v;
        }

        void OnCollisionEnter(Collision c)
        {
            var surface = c.collider.GetComponentInParent<SurfaceProperties>();
            float approach = Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(0).normal));
            if (surface != null) ImpactBounce(c);
            Bounced?.Invoke(surface, c.GetContact(0).point, approach);
            TrackGround(c);
        }

        void OnCollisionStay(Collision c) => TrackGround(c);

        void TrackGround(Collision c)
        {
            if (c.GetContact(0).normal.y > 0.7f) { groundContactFrames = 3; touchedGround = true; }
        }
    }
}
