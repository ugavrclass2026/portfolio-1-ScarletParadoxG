using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Field layout. Home plate point at the origin, +z toward centre field, +x toward right field.
    /// Fence: 325 ft down the lines, 375 ft in the gaps, 400 ft to centre (typical MLB park).
    /// The whole playing surface is one flat plane at y = 0; which surface covers a point
    /// (grass, infield clay or warning track) is decided here, by position.
    /// </summary>
    public static class FieldGeometry
    {
        public const float FoulAngle = 45f;
        public const float FenceHeight = 2.44f;     // 8 ft

        const float MoundDistance = 18.44f;         // 60 ft 6 in from the plate
        const float InfieldArc = 29f;               // clay ends ~95 ft from the mound
        const float BaseDistance = 27.43f;          // 90 ft between bases
        const float BasePathWidth = 1.83f;          // 6 ft of clay along each base path
        const float TrackWidth = 4.6f;              // 15 ft warning track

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

        /// <summary>Which ground surface covers point p (only x and z are used).</summary>
        public static SurfaceKind GroundAt(Vector3 p)
        {
            if (IsInfieldClay(p)) return SurfaceKind.Clay;
            if (IsWarningTrack(p)) return SurfaceKind.WarningTrack;
            return SurfaceKind.Grass;
        }

        /// <summary>
        /// Infield clay: circles around home plate and the pitcher's mound, plus the arc out to ~95 ft
        /// from the mound, except the grass square inside the base paths.
        /// </summary>
        static bool IsInfieldClay(Vector3 p)
        {
            var xz = new Vector2(p.x, p.z);
            var mound = new Vector2(0f, MoundDistance);
            if ((xz - new Vector2(0f, 0.25f)).magnitude < 3.96f) return true;   // 13 ft circle around home plate
            if ((xz - mound).magnitude < 2.74f) return true;                     // 9 ft pitcher's mound
            if ((xz - mound).magnitude > InfieldArc) return false;
            if (Mathf.Abs(Spray(p)) > 49f || p.z < -1f) return false;

            // Coordinates along the first-base (a) and third-base (b) lines.
            float a = (p.x + p.z) / Mathf.Sqrt(2f), b = (p.z - p.x) / Mathf.Sqrt(2f);
            bool infieldGrass = a > BasePathWidth && b > BasePathWidth &&
                                a < BaseDistance - BasePathWidth && b < BaseDistance - BasePathWidth;
            return !infieldGrass;
        }

        /// <summary>Warning track: the last 15 ft before the outfield fence.</summary>
        static bool IsWarningTrack(Vector3 p)
        {
            float spray = Spray(p);
            if (Mathf.Abs(spray) > 46.5f) return false;
            float r = HorizontalDistance(p), fence = FenceDistance(spray);
            return r > fence - TrackWidth && r < fence + 0.2f;
        }
    }
}
