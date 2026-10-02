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

    /// <summary>
    /// Predicts a ball's flight without moving the real ball. It takes exactly the same steps as
    /// PhysX does for the Rigidbody (semi-implicit Euler: v += a*dt, then x += v*dt, with the same
    /// fixed timestep), so a prediction matches what then happens in the game.
    /// Used by the pitching machine to aim and by the session for the "projected distance" readout.
    /// </summary>
    public static class TrajectorySimulator
    {
        public static readonly Vector3 Gravity = new Vector3(0f, -9.81f, 0f);

        public static BallState Step(BallState s, float dt, in AirState air)
        {
            Vector3 a = Gravity + AeroModel.Acceleration(s.Velocity, s.Spin, air);
            s.Velocity += a * dt;
            s.Position += s.Velocity * dt;
            s.Time += dt;
            return s;
        }

        /// <summary>Flies the ball until it crosses the plane z = planeZ (moving toward the plate).</summary>
        public static bool CrossPlaneZ(BallState s, float planeZ, float dt, in AirState air, out BallState atPlane)
        {
            while (s.Time < 3f)
            {
                BallState next = Step(s, dt, air);
                if (next.Position.z <= planeZ)
                {
                    atPlane = Lerp(s, next, (s.Position.z - planeZ) / (s.Position.z - next.Position.z));
                    return true;
                }
                s = next;
            }
            atPlane = s;
            return false;
        }

        /// <summary>Flies the ball until it comes down to the ground (y = ball radius). Also reports the apex height.</summary>
        public static bool ToGround(BallState s, float dt, in AirState air, out BallState landing, out float apex)
        {
            float groundY = BaseballSpec.BallRadius;
            apex = s.Position.y;
            while (s.Time < 15f)
            {
                BallState next = Step(s, dt, air);
                apex = Mathf.Max(apex, next.Position.y);
                if (next.Position.y <= groundY && next.Velocity.y < 0f)
                {
                    landing = Lerp(s, next, (s.Position.y - groundY) / Mathf.Max(1e-6f, s.Position.y - next.Position.y));
                    return true;
                }
                s = next;
            }
            landing = s;
            return false;
        }

        static BallState Lerp(in BallState a, in BallState b, float t)
        {
            t = Mathf.Clamp01(t);
            return new BallState
            {
                Position = Vector3.Lerp(a.Position, b.Position, t),
                Velocity = Vector3.Lerp(a.Velocity, b.Velocity, t),
                Spin = b.Spin,
                Time = Mathf.Lerp(a.Time, b.Time, t)
            };
        }
    }
}
