using System;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Weather: air density (thinner air = less drag and less Magnus, so the ball carries further)
    /// and a steady wind. Wind directions are "blowing toward": 0 = out to centre field (+z),
    /// 90 = toward right field (+x).
    /// </summary>
    public class FieldEnvironment : MonoBehaviour
    {
        public struct Preset
        {
            public string Name;
            public float Density;     // kg/m^3
            public float WindMph;
            public float WindToward;  // degrees
        }

        // Densities from the standard atmosphere and the ideal-gas law (rho = p / (R T)):
        // sea level at 20 C = 1.20, Denver (1600 m) at 25 C = 0.98, sea level at 4 C = 1.27.
        public static readonly Preset[] Presets =
        {
            new Preset { Name = "Calm, sea level",             Density = 1.20f, WindMph = 0f,  WindToward = 0f },
            new Preset { Name = "Wind blowing out, 10 mph",     Density = 1.20f, WindMph = 10f, WindToward = 0f },
            new Preset { Name = "Wind blowing in, 10 mph",      Density = 1.20f, WindMph = 10f, WindToward = 180f },
            new Preset { Name = "Crosswind left to right, 12 mph", Density = 1.20f, WindMph = 12f, WindToward = 90f },
            new Preset { Name = "Denver, 1600 m altitude",      Density = 0.98f, WindMph = 0f,  WindToward = 0f },
            new Preset { Name = "Cold night, 4 C",              Density = 1.27f, WindMph = 0f,  WindToward = 0f },
        };

        int presetIndex;
        public event Action Changed;

        /// <summary>Selected preset (wraps around, so PresetIndex + 1 steps to the next one).</summary>
        public int PresetIndex
        {
            get => presetIndex;
            set
            {
                presetIndex = ((value % Presets.Length) + Presets.Length) % Presets.Length;
                Changed?.Invoke();
            }
        }

        public Preset Current => Presets[presetIndex];
        public float Density => Current.Density;

        public Vector3 Wind
        {
            get
            {
                float rad = Current.WindToward * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * (Current.WindMph * BaseballSpec.MphToMs);
            }
        }

        public AirState Air => new AirState { Density = Density, Wind = Wind };
    }
}
