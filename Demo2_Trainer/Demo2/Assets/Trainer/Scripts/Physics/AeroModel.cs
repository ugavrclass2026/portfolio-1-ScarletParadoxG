using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Air properties seen by the ball. The mean wind is specified at a 10 m reference height and
    /// scaled with a logarithmic boundary-layer profile, so a ball at its apex feels more wind than
    /// one skimming the grass.
    /// </summary>
    public struct AirState
    {
        public float Density;       // kg/m^3
        public Vector3 WindRef;     // m/s, horizontal mean wind at 10 m
        public float Roughness;     // m, aerodynamic roughness length z0 (mown grass ~0.03 m, WMO/Wieringa 1992)

        public const float ReferenceHeight = 10f;

        public static AirState Calm(float density = 1.204f) =>
            new AirState { Density = density, WindRef = Vector3.zero, Roughness = 0.03f };

        /// <summary>Log-law wind profile u(z) = u_ref ln(z/z0) / ln(z_ref/z0).</summary>
        public Vector3 WindAt(float height)
        {
            if (WindRef.sqrMagnitude < 1e-8f) return Vector3.zero;
            float z0 = Mathf.Max(1e-4f, Roughness);
            float z = Mathf.Max(height, z0 * 1.5f);
            float scale = Mathf.Log(z / z0) / Mathf.Log(ReferenceHeight / z0);
            return WindRef * Mathf.Max(0f, scale);
        }

        /// <summary>
        /// Density of dry air from the ISA barometric formula and the ideal gas law.
        /// p = 101325 (1 - 2.25577e-5 h)^5.25588 Pa, rho = p / (287.05 T).
        /// </summary>
        public static float DensityFor(float altitudeM, float temperatureC)
        {
            float p = 101325f * Mathf.Pow(1f - 2.25577e-5f * altitudeM, 5.25588f);
            return p / (287.05f * (temperatureC + 273.15f));
        }
    }

    /// <summary>
    /// The flight force rules (lecture-3 quadratic drag + Magnus lift), shared by the live
    /// Rigidbody, the pitching machine's aim solver, the hit predictor and the validation harness,
    /// so all of them integrate exactly the same physics.
    /// </summary>
    public static class AeroModel
    {
        public struct Breakdown
        {
            public Vector3 Drag, Lift;
            public float Cd, Cl, SpinFactor, Airspeed;
        }

        /// <summary>
        /// Aerodynamic acceleration (m/s^2, gravity excluded) for a ball with velocity v and spin
        /// omega (rad/s, Unity convention: surface velocity = Cross(omega, r)) in air moving at wind.
        ///   drag  = -1/2 rho C_D A |v_rel| v_rel / m
        ///   lift  =  1/2 rho C_L A |v_rel|^2 (omega_perp x v_rel)^ / m
        /// Only the spin component perpendicular to the airflow produces lift; gyro spin does not.
        /// </summary>
        public static Vector3 Acceleration(Vector3 v, Vector3 omega, Vector3 wind, float rho, out Breakdown b)
        {
            b = default;
            Vector3 vRel = v - wind;
            float s = vRel.magnitude;
            b.Airspeed = s;
            if (s < 1e-3f) return Vector3.zero;

            float k = 0.5f * rho * BaseballSpec.BallArea / BaseballSpec.BallMass;
            b.Cd = BaseballSpec.Drag(omega.magnitude * BaseballSpec.RadsToRpm);
            b.Drag = -k * b.Cd * s * vRel;

            Vector3 vHat = vRel / s;
            Vector3 wPerp = omega - Vector3.Dot(omega, vHat) * vHat;
            float wp = wPerp.magnitude;
            if (wp > 1e-3f)
            {
                b.SpinFactor = BaseballSpec.BallRadius * wp / s;
                b.Cl = BaseballSpec.LiftCoefficient(b.SpinFactor);
                Vector3 liftDir = Vector3.Cross(wPerp, vHat) / wp; // unit, wPerp is perpendicular to vHat
                b.Lift = k * b.Cl * s * s * liftDir;
            }
            return b.Drag + b.Lift;
        }

        public static Vector3 Acceleration(Vector3 v, Vector3 omega, Vector3 wind, float rho) =>
            Acceleration(v, omega, wind, rho, out _);
    }
}
