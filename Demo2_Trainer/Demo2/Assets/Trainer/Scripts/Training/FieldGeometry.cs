using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Field layout. Home plate point at the origin, +z toward centre field, +x toward right field.
    /// Fence: 325 ft down the lines, 375 ft in the gaps, 400 ft to centre (typical MLB park).
    /// </summary>
    public static class FieldGeometry
    {
        public const float FoulAngle = 45f;
        public const float FenceHeight = 2.44f;     // 8 ft
        public const float InfieldDirtRadius = 29f; // ~95 ft arc from the mound
        public const float MoundToPlate = 18.44f;   // 60 ft 6 in

        /// <summary>Spray angle in degrees: 0 = centre field, negative = left field, positive = right field.</summary>
        public static float Spray(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        public static float FenceDistance(float sprayDeg)
        {
            float a = Mathf.Min(Mathf.Abs(sprayDeg), 45f);
            // 0 deg 400 ft, 22.5 deg 375 ft, 45 deg 325 ft (smooth through the gaps)
            float ft = a <= 22.5f ? Mathf.Lerp(400f, 375f, Smooth(a / 22.5f)) : Mathf.Lerp(375f, 325f, Smooth((a - 22.5f) / 22.5f));
            return ft / BaseballSpec.MToFt;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        public static float HorizontalDistance(Vector3 p) => new Vector2(p.x, p.z).magnitude;
    }
}
