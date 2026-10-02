using UnityEngine;

namespace BattingTrainer
{
    /// <summary>The air the ball flies through.</summary>
    public struct AirState
    {
        public float Density;   // kg/m^3
        public Vector3 Wind;    // m/s

        public static AirState Calm => new AirState { Density = 1.20f, Wind = Vector3.zero };
    }

    /// <summary>
    /// The flight forces (gravity is applied separately by PhysX):
    ///   drag   a = -1/2 rho C_D A |v| v / m              (quadratic drag, opposite the motion)
    ///   Magnus a =  1/2 rho C_L A |v|^2 (w x v)^ / m     (sideways push toward where the spin "throws" the ball)
    /// Both use the ball's velocity relative to the air, so wind simply shifts v.
    /// The live ball, the pitching machine's aim and the hit predictor all call this same function.
    /// </summary>
    public static class AeroModel
    {
        public static Vector3 Acceleration(Vector3 velocity, Vector3 spin, in AirState air)
        {
            Vector3 v = velocity - air.Wind;         // airflow over the ball
            float speed = v.magnitude;
            if (speed < 0.01f) return Vector3.zero;

            float k = 0.5f * air.Density * BaseballSpec.BallArea / BaseballSpec.BallMass;
            Vector3 drag = -k * BaseballSpec.DragCoefficient * speed * v;

            // Magnus: spin S = R*w/v sets the lift coefficient; direction is w x v.
            // (Spin about the direction of travel, "gyro spin", gives no sideways force: the cross product is zero.)
            Vector3 spinCrossV = Vector3.Cross(spin, v);
            float sideways = spinCrossV.magnitude;
            Vector3 magnus = Vector3.zero;
            if (sideways > 1e-4f)
            {
                float spinFactor = BaseballSpec.BallRadius * sideways / (speed * speed); // = R * w_perpendicular / v
                float cl = BaseballSpec.LiftCoefficient(spinFactor);
                magnus = k * cl * speed * speed * (spinCrossV / sideways);
            }
            return drag + magnus;
        }
    }
}
