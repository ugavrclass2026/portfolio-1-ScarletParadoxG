using UnityEngine;

namespace BattingTrainer
{
    public enum ContactQuality { Barrel, Solid, FlareBurner, Under, Topped, Weak, Foul }

    /// <summary>
    /// Quality-of-contact buckets modelled on Statcast's six launch-speed/angle categories
    /// (Baseball Savant glossary). The "barrel" definition is Statcast's: exit velocity >= 98 mph
    /// with launch angle 26-30 deg, the window widening as EV rises (24-33 deg at 100 mph,
    /// 8-50 deg at 116 mph). The other buckets are simplified boundaries.
    /// </summary>
    public static class HitClassifier
    {
        public static bool IsBarrel(float evMph, float la)
        {
            if (evMph < 98f) return false;
            float lo, hi;
            if (evMph < 100f)
            {
                float k = evMph - 98f;          // 98 -> 26..30, 99 -> 25..31, 100 -> 24..33
                lo = 26f - k; hi = 30f + (k <= 1f ? k : 1f + (k - 1f) * 2f);
            }
            else
            {
                lo = Mathf.Max(8f, 24f - (evMph - 100f));
                hi = Mathf.Min(50f, 33f + (evMph - 100f) * (17f / 16f));
            }
            return la >= lo && la <= hi;
        }

        public static ContactQuality Classify(float evMph, float la, bool foul)
        {
            if (foul) return ContactQuality.Foul;
            if (IsBarrel(evMph, la)) return ContactQuality.Barrel;
            if (evMph < 60f) return ContactQuality.Weak;
            if (evMph >= 95f && la >= 4f && la <= 50f) return ContactQuality.Solid;
            if (la < 8f) return evMph >= 95f ? ContactQuality.FlareBurner : ContactQuality.Topped;
            if (la > 32f) return ContactQuality.Under;
            return ContactQuality.FlareBurner;
        }

        public static string Label(ContactQuality q) => q switch
        {
            ContactQuality.Barrel => "BARREL",
            ContactQuality.Solid => "Solid contact",
            ContactQuality.FlareBurner => "Flare / burner",
            ContactQuality.Under => "Under it (pop-up)",
            ContactQuality.Topped => "Topped (grounder)",
            ContactQuality.Weak => "Weak contact",
            _ => "Foul ball"
        };

        public static int Points(ContactQuality q) => q switch
        {
            ContactQuality.Barrel => 100,
            ContactQuality.Solid => 70,
            ContactQuality.FlareBurner => 45,
            ContactQuality.Under => 20,
            ContactQuality.Topped => 20,
            ContactQuality.Weak => 10,
            _ => 5
        };

        public static Color ColorOf(ContactQuality q) => q switch
        {
            ContactQuality.Barrel => new Color(1f, 0.25f, 0.2f),
            ContactQuality.Solid => new Color(1f, 0.6f, 0.1f),
            ContactQuality.FlareBurner => new Color(1f, 0.9f, 0.2f),
            ContactQuality.Under => new Color(0.4f, 0.75f, 1f),
            ContactQuality.Topped => new Color(0.6f, 0.5f, 1f),
            ContactQuality.Weak => new Color(0.75f, 0.75f, 0.75f),
            _ => new Color(0.45f, 0.45f, 0.45f)
        };
    }
}
