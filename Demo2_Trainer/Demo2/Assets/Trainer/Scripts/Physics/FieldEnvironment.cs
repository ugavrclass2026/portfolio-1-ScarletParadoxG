using System;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// The fifth physics system: air density from altitude and temperature, and a gusting wind with a
    /// height profile. Wind directions are given as "blowing toward" in field coordinates
    /// (+z = centre field, +x = right field).
    /// </summary>
    public class FieldEnvironment : MonoBehaviour
    {
        [Serializable]
        public struct Preset
        {
            public string Name;
            public float AltitudeM;
            public float TemperatureC;
            public float WindMph;       // mean wind at 10 m
            public float WindToward;    // degrees, 0 = blowing out to centre field, +90 = toward right field
            public float Gustiness;     // relative gust amplitude (0..1)
        }

        public Preset[] Presets =
        {
            new Preset { Name = "Calm - sea level, 20 C", AltitudeM = 0f,    TemperatureC = 20f, WindMph = 0f,  WindToward = 0f,   Gustiness = 0f },
            new Preset { Name = "Blowing out to CF, 10 mph", AltitudeM = 0f, TemperatureC = 20f, WindMph = 10f, WindToward = 0f,   Gustiness = 0.3f },
            new Preset { Name = "Blowing in from CF, 10 mph", AltitudeM = 0f, TemperatureC = 20f, WindMph = 10f, WindToward = 180f, Gustiness = 0.3f },
            new Preset { Name = "Crosswind L to R, 12 mph", AltitudeM = 0f,  TemperatureC = 20f, WindMph = 12f, WindToward = 90f,  Gustiness = 0.35f },
            new Preset { Name = "Denver (1609 m), 25 C", AltitudeM = 1609f,  TemperatureC = 25f, WindMph = 0f,  WindToward = 0f,   Gustiness = 0f },
            new Preset { Name = "Cold night - sea level, 4 C", AltitudeM = 0f, TemperatureC = 4f, WindMph = 0f,  WindToward = 0f,   Gustiness = 0f },
        };

        [SerializeField] int presetIndex;
        [Tooltip("Aerodynamic roughness length of the field (m). Mown grass ~0.03 m.")]
        public float Roughness = 0.03f;
        [Tooltip("Characteristic gust period (s).")]
        public float GustPeriod = 4f;

        public event Action Changed;

        public int PresetIndex => presetIndex;
        public Preset Current => Presets[presetIndex];
        public float Density { get; private set; }

        /// <summary>Mean air state (no gusts). Used by the machine's aim solver and the predictor.</summary>
        public AirState MeanAir => new AirState { Density = Density, WindRef = MeanWindRef, Roughness = Roughness };

        public Vector3 MeanWindRef
        {
            get
            {
                Preset p = Current;
                float rad = p.WindToward * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * (p.WindMph * BaseballSpec.MphToMs);
            }
        }

        /// <summary>Instantaneous 10 m wind including gusts (speed and direction fluctuate smoothly).</summary>
        public Vector3 GustWindRef { get; private set; }

        public AirState LiveAir => new AirState { Density = Density, WindRef = GustWindRef, Roughness = Roughness };

        void Awake() => Apply();

        void FixedUpdate()
        {
            Preset p = Current;
            Vector3 mean = MeanWindRef;
            if (p.Gustiness <= 0f || mean.sqrMagnitude < 1e-6f) { GustWindRef = mean; return; }

            float t = Time.fixedTime / Mathf.Max(0.5f, GustPeriod);
            float speedFactor = 1f + p.Gustiness * (Mathf.PerlinNoise(t, 0.37f) * 2f - 1f);
            float dirJitter = 20f * p.Gustiness * (Mathf.PerlinNoise(0.71f, t) * 2f - 1f);
            GustWindRef = Quaternion.Euler(0f, dirJitter, 0f) * mean * Mathf.Max(0f, speedFactor);
        }

        public void SetPreset(int index)
        {
            presetIndex = ((index % Presets.Length) + Presets.Length) % Presets.Length;
            Apply();
        }

        public void NextPreset() => SetPreset(presetIndex + 1);

        void Apply()
        {
            Preset p = Current;
            Density = AirState.DensityFor(p.AltitudeM, p.TemperatureC);
            GustWindRef = MeanWindRef;
            Changed?.Invoke();
        }

        /// <summary>Wind the ball feels at a world position right now.</summary>
        public Vector3 WindAt(Vector3 position) => LiveAir.WindAt(position.y);

        public string Describe()
        {
            Preset p = Current;
            string wind = p.WindMph <= 0.01f ? "calm" : $"{p.WindMph:0} mph {CompassWord(p.WindToward)}";
            return $"{p.Name}\nAir density {Density:0.000} kg/m³  |  Wind {wind}";
        }

        static string CompassWord(float toward)
        {
            float a = Mathf.Repeat(toward, 360f);
            if (a < 22.5f || a >= 337.5f) return "out to CF";
            if (a < 67.5f) return "out to RF";
            if (a < 112.5f) return "L→R";
            if (a < 157.5f) return "in from LF";
            if (a < 202.5f) return "in from CF";
            if (a < 247.5f) return "in from RF";
            if (a < 292.5f) return "R→L";
            return "out to LF";
        }
    }
}
