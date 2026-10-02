using System.Collections.Generic;
using UnityEngine;

namespace BattingTrainer
{
    public struct BallState
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public Vector3 Spin;     // rad/s
        public float Time;
    }

    public enum Integrator
    {
        /// <summary>Semi-implicit (symplectic) Euler: the scheme PhysX uses for a Rigidbody.</summary>
        SemiImplicitEuler,
        /// <summary>Classic 4th-order Runge-Kutta, used as the reference solution.</summary>
        RK4
    }

    /// <summary>
    /// Offline integrator for ball flight. With <see cref="Integrator.SemiImplicitEuler"/> and the
    /// project's fixed timestep it reproduces the live Rigidbody step for step (gravity + AddForce,
    /// v += a dt, x += v dt), so predictions match what the player then sees.
    /// </summary>
    public static class TrajectorySimulator
    {
        public static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        public static Vector3 Accel(in BallState s, in AirState air)
        {
            Vector3 wind = air.WindAt(s.Position.y);
            return Gravity + AeroModel.Acceleration(s.Velocity, s.Spin, wind, air.Density);
        }

        public static BallState Step(BallState s, float dt, in AirState air, Integrator method)
        {
            float decay = Mathf.Exp(-dt / BaseballSpec.SpinDecayTime);
            if (method == Integrator.SemiImplicitEuler)
            {
                Vector3 a = Accel(s, air);
                s.Velocity += a * dt;
                s.Position += s.Velocity * dt;
                s.Spin *= decay;
                s.Time += dt;
                return s;
            }

            // RK4 on (x, v); spin decay is applied exactly (it is analytic).
            BallState k1s = s;
            Vector3 k1v = Accel(k1s, air), k1x = s.Velocity;

            BallState k2s = s; k2s.Position += k1x * (dt * 0.5f); k2s.Velocity += k1v * (dt * 0.5f);
            k2s.Spin = s.Spin * Mathf.Exp(-0.5f * dt / BaseballSpec.SpinDecayTime);
            Vector3 k2v = Accel(k2s, air), k2x = k2s.Velocity;

            BallState k3s = s; k3s.Position += k2x * (dt * 0.5f); k3s.Velocity += k2v * (dt * 0.5f);
            k3s.Spin = k2s.Spin;
            Vector3 k3v = Accel(k3s, air), k3x = k3s.Velocity;

            BallState k4s = s; k4s.Position += k3x * dt; k4s.Velocity += k3v * dt;
            k4s.Spin = s.Spin * decay;
            Vector3 k4v = Accel(k4s, air), k4x = k4s.Velocity;

            s.Position += (k1x + 2f * k2x + 2f * k3x + k4x) * (dt / 6f);
            s.Velocity += (k1v + 2f * k2v + 2f * k3v + k4v) * (dt / 6f);
            s.Spin *= decay;
            s.Time += dt;
            return s;
        }

        /// <summary>Integrates until the ball crosses the plane z = planeZ moving in -z. Returns false on timeout.</summary>
        public static bool CrossPlaneZ(BallState s, float planeZ, float dt, in AirState air, Integrator method,
                                       out BallState atPlane, float maxTime = 3f, List<Vector3> path = null)
        {
            path?.Add(s.Position);
            while (s.Time < maxTime)
            {
                BallState next = Step(s, dt, air, method);
                path?.Add(next.Position);
                if (s.Position.z > planeZ && next.Position.z <= planeZ)
                {
                    atPlane = Lerp(s, next, (s.Position.z - planeZ) / (s.Position.z - next.Position.z));
                    return true;
                }
                if (next.Position.y < -1f) break;
                s = next;
            }
            atPlane = s;
            return false;
        }

        /// <summary>Integrates until the ball centre comes down to groundY + radius (first landing).</summary>
        public static bool ToGround(BallState s, float dt, in AirState air, Integrator method,
                                    out BallState landing, out float apex, float groundY = 0f,
                                    float maxTime = 15f, List<Vector3> path = null)
        {
            float h = groundY + BaseballSpec.BallRadius;
            apex = s.Position.y;
            path?.Add(s.Position);
            while (s.Time < maxTime)
            {
                BallState next = Step(s, dt, air, method);
                path?.Add(next.Position);
                apex = Mathf.Max(apex, next.Position.y);
                if (next.Position.y <= h && next.Velocity.y < 0f)
                {
                    float denom = s.Position.y - next.Position.y;
                    landing = Lerp(s, next, denom > 1e-6f ? (s.Position.y - h) / denom : 1f);
                    return true;
                }
                s = next;
            }
            landing = s;
            return false;
        }

        public static BallState Lerp(in BallState a, in BallState b, float t)
        {
            t = Mathf.Clamp01(t);
            return new BallState
            {
                Position = Vector3.LerpUnclamped(a.Position, b.Position, t),
                Velocity = Vector3.LerpUnclamped(a.Velocity, b.Velocity, t),
                Spin = Vector3.LerpUnclamped(a.Spin, b.Spin, t),
                Time = Mathf.LerpUnclamped(a.Time, b.Time, t)
            };
        }
    }
}
