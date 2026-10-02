using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Physical constants for the ball, the bat and the field, in SI units.
    /// Every value carries its source; see Demo2_Trainer/README.md for the full list and discussion.
    /// </summary>
    public static class BaseballSpec
    {
        // ---------------- Ball ----------------
        // MLB Official Baseball Rules 3.01: 5 to 5.25 oz (141.7-148.8 g), 9 to 9.25 in circumference.
        public const float BallMass = 0.145f;                 // kg (5.11 oz, mid-range)
        public const float BallCircumference = 0.2318f;       // m (9.125 in, mid-range)
        public const float BallRadius = BallCircumference / (2f * Mathf.PI); // 0.03689 m
        public static readonly float BallArea = Mathf.PI * BallRadius * BallRadius; // 4.276e-3 m^2

        // Moment of inertia factor I = k m R^2. A baseball is close to a uniform sphere (k = 0.4);
        // Nathan's batted-ball spin analyses use the same value.
        public const float BallInertiaFactor = 0.4f;
        public static float BallInertia => BallInertiaFactor * BallMass * BallRadius * BallRadius;

        // Drag coefficient, spin dependent: C_D = C_D0 + C_Dspin * (spin / 1000 rpm).
        // C_D0 = 0.3008, C_Dspin = 0.0292 are the values of A. M. Nathan's trajectory calculator
        // (baseball.physics.illinois.edu), fitted to tracked MLB pitches/batted balls. At typical
        // pitch spins this gives C_D ~ 0.35-0.36, matching Adair (2002) and Nathan, AJP 76, 119 (2008).
        public static float DragCoefficient = 0.3008f;   // C_D0; static (not const) so the validation can vary it
        public const float DragSpinCoefficient = 0.0292f; // per 1000 rpm

        public static float Drag(float spinRpm) => DragCoefficient + DragSpinCoefficient * (Mathf.Abs(spinRpm) / 1000f);

        // Lift coefficient vs. spin factor S = R*omega/v, Nathan's calculator fit:
        //   C_L = 1.120 S / (0.583 + 2.333 S)
        // Cross-check: Sawicki, Hubbard & Stronge, Am. J. Phys. 71, 1152 (2003) give
        //   C_L = 1.5 S (S <= 0.1), 0.09 + 0.6 S (S > 0.1); the two agree within ~5 % for S = 0.1-0.4.
        public static float LiftCoefficient(float spinFactor)
        {
            spinFactor = Mathf.Max(0f, spinFactor);
            return 1.120f * spinFactor / (0.583f + 2.333f * spinFactor);
        }

        public static float LiftCoefficientSawicki(float spinFactor)
        {
            spinFactor = Mathf.Max(0f, spinFactor);
            return spinFactor <= 0.1f ? 1.5f * spinFactor : 0.09f + 0.6f * spinFactor;
        }

        // Spin decay time constant. Decay over a flight is small; 25 s is the value used in
        // A. M. Nathan's trajectory calculator (baseball.physics.illinois.edu). Treated as an assumption.
        public const float SpinDecayTime = 25f;               // s

        // ---------------- Bat (wood, 34 in / 32 oz) ----------------
        // MLB Rule 3.02: max 42 in long, max 2.61 in diameter. 34 in / 32 oz is a common pro model.
        public const float BatLength = 0.8636f;               // m (34 in)
        public const float BatMass = 0.907f;                  // kg (32 oz)
        public const float BatBarrelRadius = 0.0318f;         // m (2.5 in diameter)
        public const float BatHandleRadius = 0.0119f;         // m (0.94 in diameter)

        // Ball-bat COR. NCAA/NFHS BBCOR standard caps non-wood bats at 0.50 to match wood
        // (Nathan, Smith & Russell, "Corked bats, juiced balls and humidors", 2011). Peak at the sweet spot.
        public const float BatCorMax = 0.50f;
        // Sweet spot ~ 5-7 in from the barrel end (Nathan, Am. J. Phys. 68, 979 (2000), node of the
        // first bending mode). We use 6 in.
        public const float SweetSpotFromTip = 0.152f;          // m

        // Ball-bat sliding friction. Nathan et al., "Spin of a batted baseball",
        // Procedia Engineering 34, 182 (2012): mu ~ 0.5, ball leaves close to rolling.
        public const float BatFriction = 0.50f;

        // ---------------- Field geometry ----------------
        // Plate is 17 in wide (Rule 2.02). 60 ft 6 in rubber-to-point; release ~54 ft from the point
        // (MLB average extension ~6.5 ft, Statcast).
        public const float PlateHalfWidth = 0.2159f;          // m
        public const float PlateDepth = 0.4318f;              // m point-to-front
        public const float ReleaseDistance = 16.46f;          // m from plate point (54 ft)
        public const float ReleaseHeight = 1.78f;             // m (5.85 ft, MLB average)

        // ---------------- Unit helpers ----------------
        public const float MphToMs = 0.44704f;
        public const float MsToMph = 1f / MphToMs;
        public const float MToFt = 3.28084f;
        public const float MToIn = 39.3701f;
        public const float RpmToRads = 2f * Mathf.PI / 60f;
        public const float RadsToRpm = 60f / (2f * Mathf.PI);
    }
}
