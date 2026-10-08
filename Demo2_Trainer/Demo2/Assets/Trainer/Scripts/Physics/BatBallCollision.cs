using UnityEngine;

namespace BattingTrainer
{
    /// <summary>Where the bat's grip (the controller) is, at one moment.</summary>
    public struct BatPose
    {
        public Vector3 P;      // grip position
        public Quaternion Q;   // grip rotation
        public bool Valid;

        public static BatPose Lerp(in BatPose a, in BatPose b, float s) => new BatPose
        {
            P = Vector3.Lerp(a.P, b.P, s),
            Q = Quaternion.Slerp(a.Q, b.Q, s),
            Valid = true
        };
    }

    /// <summary>The bat's shape plus how it sits in the hand (and the extra hit-zone radius).</summary>
    public struct BatGeometry
    {
        public BatModel Model;
        public Vector3 KnobOffset;   // knob position relative to the grip
        public Quaternion Tilt;      // bat direction relative to the grip (identity = along the grip's +z)
        public float HitZoneBonus;   // extra radius (m) that still counts as a hit - see TrackedBat

        public Vector3 Knob(in BatPose p) => p.P + p.Q * KnobOffset;
        public Vector3 Axis(in BatPose p) => p.Q * (Tilt * Vector3.forward);
        public Vector3 Tip(in BatPose p) => Knob(p) + Axis(p) * Model.Length;
    }

    /// <summary>
    /// Bat-ball collision.
    /// Detection: both the ball and the bat move a long way in one physics step (a 90 mph pitch moves
    /// ~34 cm), so checking only where they end up would let the ball pass straight through the bat.
    /// Instead the step is split into small sub-steps (at most ~9 mm of relative motion each), we
    /// find the first sub-step where they touch, then narrow down the exact moment by bisection.
    /// Response: an impulse with restitution (bounce) and friction (spin).
    /// </summary>
    public static class BatBallCollision
    {
        /// <summary>Gap (m) between the ball surface and the bat's hit zone at fraction s of the step. Negative = touching.</summary>
        public static float Gap(in BatGeometry g, in BatPose a, in BatPose b, Vector3 ball0, Vector3 ball1, float s,
                                out Vector3 ballCentre, out BatPose pose, out float alongBat, out Vector3 axisPoint)
        {
            ballCentre = Vector3.Lerp(ball0, ball1, s);
            pose = BatPose.Lerp(a, b, s);
            Vector3 knob = g.Knob(pose), axis = g.Axis(pose);
            alongBat = Mathf.Clamp(Vector3.Dot(ballCentre - knob, axis), 0f, g.Model.Length);
            axisPoint = knob + axis * alongBat;
            return Vector3.Distance(ballCentre, axisPoint) - BaseballSpec.BallRadius - g.Model.RadiusAt(alongBat) - g.HitZoneBonus;
        }

        /// <summary>
        /// Earliest fraction s (0..1) of the step at which ball and bat touch, or -1 if they don't.
        /// Also returns the closest approach and which side of the bat the ball was on then, for
        /// "missed by X cm" feedback.
        /// </summary>
        public static float FirstContact(in BatGeometry g, in BatPose a, in BatPose b, Vector3 ball0, Vector3 ball1,
                                         out float closestGap, out MissSide side)
        {
            // Enough sub-steps that ball + bat tip move at most R/4 (~9 mm) relative to each other per sub-step.
            float motion = (ball1 - ball0).magnitude + (g.Tip(b) - g.Tip(a)).magnitude;
            int steps = Mathf.Clamp(Mathf.CeilToInt(motion / (0.25f * BaseballSpec.BallRadius)), 2, 1024);

            closestGap = float.MaxValue; side = MissSide.Unclear;
            for (int i = 0; i <= steps; i++)
            {
                float s = (float)i / steps;
                float gap = Gap(g, a, b, ball0, ball1, s, out Vector3 c, out _, out float x, out Vector3 ap);
                if (gap < closestGap) { closestGap = gap; side = SideOf(c, ap, x, g.Model.Length); }
                if (gap > 0f) continue;
                if (i == 0) return 0f;

                // Touching somewhere between the previous sub-step and this one: bisect for the exact moment.
                float lo = (float)(i - 1) / steps, hi = s;
                for (int k = 0; k < 16; k++)
                {
                    float mid = 0.5f * (lo + hi);
                    if (Gap(g, a, b, ball0, ball1, mid, out _, out _, out _, out _) <= 0f) hi = mid; else lo = mid;
                }
                return hi;
            }
            return -1f;
        }

        /// <summary>
        /// Did the ball pass over or under the bat? Only meaningful when the ball was alongside the bat
        /// (not beyond the knob or the tip) and mostly above or below it (more than 30 degrees off the
        /// horizontal). Otherwise the bat simply was not in the ball's path yet (or any more): a timing
        /// miss, which the EARLY/LATE feedback describes.
        /// </summary>
        static MissSide SideOf(Vector3 ballCentre, Vector3 axisPoint, float alongBat, float batLength)
        {
            if (alongBat <= 0f || alongBat >= batLength) return MissSide.Unclear;
            float up = (ballCentre - axisPoint).normalized.y;
            if (Mathf.Abs(up) < 0.5f) return MissSide.Unclear;
            return up > 0f ? MissSide.Above : MissSide.Below;
        }

        public struct ImpulseResult
        {
            public Vector3 VelocityOut, SpinOut;
        }

        /// <summary>
        /// A ball hitting a surface (bat or ground) whose contact point moves at surfaceVelocity.
        ///  Normal:  the approach speed is reversed and scaled by the restitution e. The other body
        ///           recoils too: effectiveMass is how heavy it feels (infinity for the ground).
        ///  Friction: the ball's contact point slides across the surface; friction (up to mu times the
        ///           normal impulse) opposes the slide and stops once the ball is rolling. Because it
        ///           acts at the ball's edge, it also changes the spin: this is how undercutting the
        ///           ball gives backspin, and how a skidding grounder picks up topspin.
        /// </summary>
        public static ImpulseResult Solve(Vector3 ballVelocity, Vector3 ballSpin, Vector3 surfaceVelocity, Vector3 normal,
                                          float e, float effectiveMass, float mu)
        {
            const float m = BaseballSpec.BallMass;
            const float R = BaseballSpec.BallRadius;
            const float I = BaseballSpec.BallInertia;

            Vector3 vRel = ballVelocity - surfaceVelocity;
            float approach = Vector3.Dot(vRel, normal);
            if (approach >= 0f) return new ImpulseResult { VelocityOut = ballVelocity, SpinOut = ballSpin };

            // Normal impulse (two bodies: 1/m + 1/M; the ground has 1/M = 0).
            float massTerm = 1f / m + 1f / effectiveMass;
            float jNormal = -(1f + e) * approach / massTerm;

            // Sliding velocity of the ball's contact point over the surface.
            Vector3 r = -R * normal;                                  // ball centre -> contact point
            Vector3 contactVel = vRel + Vector3.Cross(ballSpin, r);
            Vector3 slide = contactVel - Vector3.Dot(contactVel, normal) * normal;
            float slideSpeed = slide.magnitude;

            // Impulse that would stop the slide (ball rolls), limited by Coulomb friction.
            float jToRoll = slideSpeed / (1f / m + R * R / I + 1f / effectiveMass);
            float jFriction = Mathf.Min(mu * jNormal, jToRoll);

            Vector3 J = jNormal * normal - (slideSpeed > 1e-6f ? jFriction * slide / slideSpeed : Vector3.zero);
            return new ImpulseResult
            {
                VelocityOut = ballVelocity + J / m,
                SpinOut = ballSpin + Vector3.Cross(r, J) / I
            };
        }
    }
}
