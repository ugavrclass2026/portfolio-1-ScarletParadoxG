using UnityEngine;

namespace BattingTrainer
{
    public struct BatPose
    {
        public Vector3 P;      // grip (controller) position
        public Quaternion Q;   // grip rotation
        public float T;
        public bool Valid;

        public static BatPose Lerp(in BatPose a, in BatPose b, float s) => new BatPose
        {
            P = Vector3.LerpUnclamped(a.P, b.P, s),
            Q = Quaternion.Slerp(a.Q, b.Q, s),
            T = Mathf.LerpUnclamped(a.T, b.T, s),
            Valid = true
        };
    }

    /// <summary>The bat's shape and how it is mounted in the grip frame.</summary>
    public struct BatGeometry
    {
        public BatModel Model;
        public Vector3 KnobOffset;   // knob position in grip space
        public Quaternion Tilt;      // bat orientation in grip space (bat axis = Tilt * +z)

        public Vector3 Knob(in BatPose p) => p.P + p.Q * KnobOffset;
        public Vector3 Axis(in BatPose p) => p.Q * (Tilt * Vector3.forward);
        public Vector3 Tip(in BatPose p) => Knob(p) + Axis(p) * Model.Length;
    }

    /// <summary>
    /// Continuous bat-ball collision. Both bodies move during a physics step: the ball along its
    /// PhysX path b0 -> b1 and the bat between two tracked poses. The step is sub-sampled so that the
    /// relative motion between samples never exceeds R/4 (~9 mm), the first penetrating sample is
    /// refined by bisection, and the impulse is solved at that instant.
    /// </summary>
    public static class BatBallCollision
    {
        /// <summary>Surface gap (m) between ball and bat at fraction s of the step (negative = overlap).</summary>
        public static float Gap(in BatGeometry g, in BatPose a, in BatPose b, Vector3 b0, Vector3 b1, float s,
                                out Vector3 ballC, out BatPose pose, out float u, out Vector3 axisPoint)
        {
            ballC = Vector3.LerpUnclamped(b0, b1, s);
            pose = BatPose.Lerp(a, b, s);
            Vector3 knob = g.Knob(pose);
            Vector3 axis = g.Axis(pose);
            u = Mathf.Clamp(Vector3.Dot(ballC - knob, axis), 0f, g.Model.Length);
            axisPoint = knob + axis * u;
            return Vector3.Distance(ballC, axisPoint) - BaseballSpec.BallRadius - g.Model.RadiusAt(u);
        }

        public static int SubStepsFor(in BatGeometry g, in BatPose a, in BatPose b, Vector3 b0, Vector3 b1, float maxStep = -1f)
        {
            if (maxStep <= 0f) maxStep = 0.25f * BaseballSpec.BallRadius;
            float batMove = Mathf.Max((g.Tip(b) - g.Tip(a)).magnitude, (g.Knob(b) - g.Knob(a)).magnitude);
            float rel = (b1 - b0).magnitude + batMove;
            return Mathf.Clamp(Mathf.CeilToInt(rel / maxStep), 2, 1024);
        }

        /// <summary>
        /// Earliest fraction s in [0,1] at which ball and bat touch, or -1. Also returns the smallest
        /// gap seen (for "missed by" feedback) and whether the ball was above the bat there.
        /// </summary>
        public static float FirstContact(in BatGeometry g, in BatPose a, in BatPose b, Vector3 b0, Vector3 b1,
                                         int subSteps, out float minGap, out bool ballAboveAtMin)
        {
            minGap = float.MaxValue; ballAboveAtMin = false;
            float prevS = 0f;
            for (int i = 0; i <= subSteps; i++)
            {
                float s = (float)i / subSteps;
                float gap = Gap(g, a, b, b0, b1, s, out Vector3 c, out _, out _, out Vector3 ap);
                if (gap < minGap) { minGap = gap; ballAboveAtMin = c.y > ap.y; }
                if (gap <= 0f)
                {
                    if (i == 0) return 0f;
                    float lo = prevS, hi = s;
                    for (int k = 0; k < 16; k++)
                    {
                        float mid = 0.5f * (lo + hi);
                        if (Gap(g, a, b, b0, b1, mid, out _, out _, out _, out _) <= 0f) hi = mid; else lo = mid;
                    }
                    return hi;
                }
                prevS = s;
            }
            return -1f;
        }

        public struct ImpulseResult
        {
            public Vector3 VelocityOut, SpinOut;
            public float NormalImpulse, FrictionImpulse;
            public bool Sliding, Separating;
        }

        /// <summary>
        /// Impulse model for a ball striking a bat surface point moving at vPoint.
        ///  Normal:      J_n = -(1+e) m_red (v_rel . n),   m_red = 1 / (1/m + 1/M_eff)
        ///  Tangential:  Coulomb friction, |J_t| <= mu J_n, capped at the impulse that stops the
        ///               contact point slipping (the ball leaves rolling on the bat surface).
        ///  Spin:        dw = (r x J) / I with r = -R n (contact point relative to the ball centre).
        /// </summary>
        public static ImpulseResult Solve(Vector3 vBall, Vector3 wBall, Vector3 vPoint, Vector3 n, float e, float mEff, float mu)
        {
            var r = new ImpulseResult();
            const float m = BaseballSpec.BallMass;
            float R = BaseballSpec.BallRadius;
            float I = BaseballSpec.BallInertia;

            Vector3 vRel = vBall - vPoint;
            float vn = Vector3.Dot(vRel, n);
            if (vn >= 0f) { r.Separating = true; r.VelocityOut = vBall; r.SpinOut = wBall; return r; }

            float mRed = 1f / (1f / m + 1f / mEff);
            float jn = -(1f + e) * mRed * vn;

            Vector3 vc = vRel + Vector3.Cross(wBall, -R * n);   // contact-point velocity relative to the bat
            Vector3 vt = vc - Vector3.Dot(vc, n) * n;
            float slip = vt.magnitude;
            float kt = 1f / m + R * R / I + 1f / mEff;
            float jRoll = slip / kt;
            float jt = Mathf.Min(mu * jn, jRoll);
            Vector3 J = jn * n - (slip > 1e-6f ? jt * vt / slip : Vector3.zero);

            r.VelocityOut = vBall + J / m;
            r.SpinOut = wBall + Vector3.Cross(-R * n, J) / I;
            r.NormalImpulse = jn;
            r.FrictionImpulse = jt;
            r.Sliding = mu * jn < jRoll;
            return r;
        }
    }
}
