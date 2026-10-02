using UnityEngine;
using UnityEngine.XR;

namespace BattingTrainer
{
    /// <summary>
    /// Editor-only test driver for when no headset is connected. It moves the bat-hand controller
    /// transform (exactly as tracking would) through a level swing timed to the predicted pitch, so
    /// the tracked-pose velocity estimation, swept collision and impulse model can be exercised in
    /// Play mode. It never runs while an XR device is active and does nothing in a player build.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class DebugSwingBot : MonoBehaviour
    {
        public PitchingMachine Machine;
        public TrackedBat Bat;
        public bool Enabled = true;
        [Tooltip("Sweet-spot speed at contact (MLB average bat speed ~72 mph = 32 m/s, Statcast).")]
        public float BatSpeed = 32f;
        public float AttackAngleDeg = 8f;
        public float TimingJitterMs = 12f;
        public float HeightJitter = 0.03f;

        float contactTime = -1f;
        Vector3 contactPoint;
        float timingError, heightError;

        void Start()
        {
#if !UNITY_EDITOR
            enabled = false;
#endif
            if (Machine != null) Machine.Pitched += OnPitched;
        }

        bool Active => Enabled && !XRSettings.isDeviceActive;

        void OnPitched(PitchInfo p)
        {
            if (!Active) return;
            // Contact out in front of the plate where the ball will be (same flight model).
            AirState air = Machine.Environment != null ? Machine.Environment.MeanAir : AirState.Calm();
            var s = new BallState { Position = p.ReleasePos, Velocity = p.ReleaseVel, Spin = p.Spin };
            TrajectorySimulator.CrossPlaneZ(s, Bat.IdealContactZ, Time.fixedDeltaTime, air, Integrator.SemiImplicitEuler, out BallState at);
            timingError = Random.Range(-TimingJitterMs, TimingJitterMs) / 1000f;
            heightError = Random.Range(-HeightJitter, HeightJitter);
            contactPoint = at.Position + Vector3.up * heightError;
            contactTime = Time.time + at.Time + timingError;
        }

        void Update()
        {
            if (!Active || Bat == null) return;
            Transform grip = Bat.Grip;
            bool rhb = Bat.BatHand == Hand.Right;
            float sweetFromGrip = Bat.Model.SweetSpot + Bat.KnobOffset.z;
            const float handRadius = 0.25f;
            float radius = handRadius + sweetFromGrip;
            float omega = BatSpeed / radius;

            // Bat axis at contact points across the plate (+x for a right-handed batter).
            Vector3 across = rhb ? Vector3.right : Vector3.left;
            Vector3 pivot = contactPoint - across * radius;
            float theta = contactTime > 0f ? (Time.time - contactTime) * omega : -2f;
            theta = Mathf.Clamp(theta, -2.0f, 2.2f);   // rest pose: bat laid back over the shoulder side

            // Swing sweeps from pointing at the catcher (-z), across the plate, toward the pitcher (+z),
            // rising through contact at the attack angle.
            Vector3 dir = new Vector3(Mathf.Cos(theta) * across.x, 0f, Mathf.Sin(theta));
            if (contactTime < 0f) pivot = new Vector3(rhb ? -0.9f : 0.9f, 0.85f, 0.3f);
            pivot.y += radius * theta * Mathf.Tan(AttackAngleDeg * Mathf.Deg2Rad);

            grip.position = pivot + dir * handRadius;
            grip.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }
    }
}
