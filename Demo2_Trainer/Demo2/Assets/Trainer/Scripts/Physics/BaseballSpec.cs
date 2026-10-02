using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Physical constants for the ball, the bat and the field, in SI units, with their sources.
    /// See Demo2_Trainer/README.md for the discussion.
    /// </summary>
    public static class BaseballSpec
    {
        // ---------------- Ball ----------------
        // MLB Official Baseball Rules 3.01: 5 to 5.25 oz, 9 to 9.25 in circumference.
        public const float BallMass = 0.145f;                 // kg
        public const float BallRadius = 0.0369f;              // m (9.125 in circumference)
        public const float BallArea = Mathf.PI * BallRadius * BallRadius;            // m^2, cross-section
        public const float BallInertia = 0.4f * BallMass * BallRadius * BallRadius;  // solid sphere, I = 0.4 m R^2

        // Drag coefficient of a baseball at game speeds: C_D ~ 0.35
        // (Adair, "The Physics of Baseball"; Nathan, Am. J. Phys. 76, 119 (2008)).
        public const float DragCoefficient = 0.35f;

        // Lift (Magnus) coefficient vs. spin factor S = R*omega/v.
        // Sawicki, Hubbard & Stronge, "How to hit home runs", Am. J. Phys. 71, 1152 (2003).
        public static float LiftCoefficient(float spinFactor)
        {
            return spinFactor <= 0.1f ? 1.5f * spinFactor : 0.09f + 0.6f * spinFactor;
        }

        // ---------------- Bat (wood, 34 in / 32 oz) ----------------
        public const float BatLength = 0.8636f;               // m (34 in)
        public const float BatBarrelRadius = 0.0318f;         // m (2.5 in barrel)

        // Ball-bat coefficient of restitution at the sweet spot: 0.50, the NCAA/NFHS "BBCOR" standard
        // that non-wood bats must match to perform like wood.
        public const float BatCorMax = 0.50f;

        // Sweet spot ~6 in from the end of the barrel (Nathan, Am. J. Phys. 68, 979 (2000)).
        public const float SweetSpotFromTip = 0.152f;         // m

        // How heavy the bat "feels" to the ball. During the ~1 ms collision the bat acts like a free
        // body that partly recoils, so the ball sees less than the bat's full 0.91 kg. 0.65 kg is the
        // value at the sweet spot of a 34 in / 32 oz wood bat and gives Nathan's "collision efficiency"
        // q ~ 0.23 (exit speed ~ 0.23 * pitch speed + 1.23 * bat speed).
        public const float BatEffectiveMass = 0.65f;          // kg

        // Ball-bat sliding friction (Nathan et al., "Spin of a batted baseball", Procedia Eng. 34, 2012).
        public const float BatFriction = 0.50f;

        // ---------------- Field ----------------
        // Plate is 17 in wide. Pitch release ~54 ft from the plate at ~5.85 ft high (Statcast averages).
        public const float PlateHalfWidth = 0.2159f;          // m
        public const float PlateDepth = 0.4318f;              // m, point of the plate to its front edge
        public const float ReleaseDistance = 16.46f;          // m
        public const float ReleaseHeight = 1.78f;             // m

        // ---------------- Unit helpers ----------------
        public const float MphToMs = 0.44704f;
        public const float MsToMph = 1f / MphToMs;
        public const float MToFt = 3.28084f;
        public const float MToIn = 39.3701f;
        public const float RpmToRads = 2f * Mathf.PI / 60f;
        public const float RadsToRpm = 60f / (2f * Mathf.PI);
    }
}
