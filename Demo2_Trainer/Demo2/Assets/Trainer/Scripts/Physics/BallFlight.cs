using System;
using UnityEngine;

namespace BattingTrainer
{
    public enum BallPhase { Held, Pitched, Batted, Dead }

    /// <summary>
    /// The live baseball: a PhysX Rigidbody.
    ///  * Flight: PhysX applies gravity; every physics step we add drag + Magnus from AeroModel.
    ///  * Bounces: PhysX stops the ball at the ground (no tunnelling); when it turns a falling ball
    ///    upward we replace its result with our own bounce (restitution + friction), because PhysX
    ///    applies almost no friction during a one-step impact, so balls would skid on without
    ///    slowing down or picking up spin. Walls (fence, net) use PhysX's bounce as is.
    ///  * Rolling: PhysX friction keeps the ball rolling; we add rolling resistance (+ grass drag).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class BallFlight : MonoBehaviour
    {
        public FieldEnvironment Environment;

        public Rigidbody Body { get; private set; }
        public BallPhase Phase { get; private set; } = BallPhase.Held;
        public float Airspeed { get; private set; }

        /// <summary>Fired on every bounce (ground or wall): surface (may be null), contact point, impact speed (m/s).</summary>
        public event Action<SurfaceProperties, Vector3, float> Bounced;

        // Velocities of the last few physics steps. Speculative collision detection slows the ball one
        // step *before* it reports the contact, so the true impact velocity is the fastest-falling one here.
        readonly Vector3[] recentVelocity = new Vector3[3];
        int recentIndex;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Configure(Body);
        }

        public static void Configure(Rigidbody rb)
        {
            rb.mass = BaseballSpec.BallMass;
            rb.useGravity = true;
            rb.linearDamping = 0f;           // air drag is applied by AeroModel instead
            rb.angularDamping = 0f;
            rb.maxAngularVelocity = 1000f;   // Unity's default (7 rad/s) would wipe out a 2000 rpm (209 rad/s) spin
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            // Speculative CCD stops a fast ball at the ground's surface (tested: Discrete and
            // ContinuousDynamic both let a 50 m/s ball sink 28 cm into the ground first).
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.automaticInertiaTensor = false;
            rb.inertiaTensor = Vector3.one * BaseballSpec.BallInertia;
            rb.inertiaTensorRotation = Quaternion.identity;
        }

        public void Hold(Vector3 position)
        {
            Body.isKinematic = true;
            Body.position = position;
            transform.position = position;
            Phase = BallPhase.Held;
        }

        public void Launch(Vector3 position, Vector3 velocity, Vector3 spin)
        {
            Body.isKinematic = false;
            Body.position = position;
            transform.position = position;
            Body.linearVelocity = velocity;
            Body.angularVelocity = spin;
            ResetHistory();
            Phase = BallPhase.Pitched;
        }

        /// <summary>Called by the bat after it has set the ball's new velocity and spin.</summary>
        public void MarkBatted()
        {
            ResetHistory();
            Phase = BallPhase.Batted;
        }

        void ResetHistory()
        {
            for (int i = 0; i < recentVelocity.Length; i++) recentVelocity[i] = Body.linearVelocity;
        }

        void FixedUpdate()
        {
            if (Body.isKinematic) return;

            // Ground bounce: PhysX has just turned a falling ball upward at the ground. Replace its
            // (nearly frictionless) result with our bounce, using the fastest-falling recent velocity.
            // Speculative collision detection can turn the ball around up to one step's travel above
            // the surface, so "at the ground" means within 5 cm + speed * dt.
            Vector3 fastestFall = recentVelocity[0];
            foreach (var rv in recentVelocity) if (rv.y < fastestFall.y) fastestFall = rv;
            float band = 0.05f + fastestFall.magnitude * Time.fixedDeltaTime;
            bool onGround = SurfaceBelow(out SurfaceProperties surface, out RaycastHit hit, band);
            if (onGround && Body.linearVelocity.y >= 0f && fastestFall.y < -1f)
                GroundBounce(fastestFall, surface, hit);
            else
            {
                recentIndex = (recentIndex + 1) % recentVelocity.Length;
                recentVelocity[recentIndex] = Body.linearVelocity;
            }

            AirState air = Environment != null ? Environment.Air : AirState.Calm;
            Airspeed = (Body.linearVelocity - air.Wind).magnitude;
            Body.AddForce(AeroModel.Acceleration(Body.linearVelocity, Body.angularVelocity, air), ForceMode.Acceleration);

            if (SurfaceBelow(out surface, out _, 0.03f)) ApplyGroundDrag(surface);
        }

        /// <summary>Finds the surface directly under the ball if the ball is within maxGap of it.</summary>
        bool SurfaceBelow(out SurfaceProperties surface, out RaycastHit hit, float maxGap)
        {
            surface = null;
            if (Body.position.y > 1f || !Physics.Raycast(Body.position, Vector3.down, out hit, 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                hit = default;
                return false;
            }
            if (hit.distance - BaseballSpec.BallRadius > maxGap) return false;
            surface = hit.collider.GetComponentInParent<SurfaceProperties>();
            return surface != null;
        }

        /// <summary>
        /// Bounce off flat ground: the vertical speed reverses and shrinks by the restitution e, and
        /// friction (mu) slows the sliding contact point, which also spins the ball up. Same impulse
        /// model as the bat, with the ground as an immovable surface.
        /// </summary>
        void GroundBounce(Vector3 vIn, SurfaceProperties surface, RaycastHit hit)
        {
            var material = hit.collider.sharedMaterial;
            float e = material != null ? material.bounciness : 0.5f;
            float mu = material != null ? material.dynamicFriction : 0.5f;
            var r = BatBallCollision.Solve(vIn, Body.angularVelocity, Vector3.zero, Vector3.up, e, float.PositiveInfinity, mu);
            Body.linearVelocity = r.VelocityOut;
            Body.angularVelocity = r.SpinOut;
            ResetHistory();
            Bounced?.Invoke(surface, hit.point, -vIn.y);
        }

        /// <summary>
        /// While the ball is on (or skipping just above) the ground it slows down:
        /// deceleration = RollingResistance * g + GrassDrag * speed, from the surface directly below.
        /// </summary>
        void ApplyGroundDrag(SurfaceProperties surface)
        {
            Vector3 v = Body.linearVelocity;
            Vector3 horizontal = new Vector3(v.x, 0f, v.z);
            float speed = horizontal.magnitude;
            if (speed < 1e-4f) return;
            float slowDown = (surface.RollingResistance * 9.81f + surface.GrassDrag * speed) * Time.fixedDeltaTime;
            if (slowDown >= speed)
            {
                Body.linearVelocity = new Vector3(0f, v.y, 0f);
                Body.angularVelocity = Vector3.zero;
            }
            else Body.linearVelocity = v - horizontal * (slowDown / speed);
        }

        /// <summary>Walls (fence, net) bounce with PhysX's own restitution; this just reports the hit for audio.</summary>
        void OnCollisionEnter(Collision c)
        {
            var surface = c.collider.GetComponentInParent<SurfaceProperties>();
            Vector3 normal = c.GetContact(0).normal;
            if (Mathf.Abs(normal.y) > 0.5f) return;   // ground bounces are reported by GroundBounce
            Bounced?.Invoke(surface, c.GetContact(0).point, Mathf.Abs(Vector3.Dot(c.relativeVelocity, normal)));
        }
    }
}
