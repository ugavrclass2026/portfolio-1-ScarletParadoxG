using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Synthesises every sound in the trainer at start-up (no audio assets). Impact sounds are
    /// modal: a short contact-noise burst exciting a few damped resonances, which is how a wooden bat,
    /// a chain-link fence or the ground actually ring.
    /// </summary>
    public static class ProceduralClips
    {
        const int Rate = 44100;
        static System.Random rng = new System.Random(1234);
        static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

        static AudioClip Make(string name, float[] data)
        {
            Normalize(data, 0.9f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void Normalize(float[] d, float peak)
        {
            float m = 1e-6f;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            float g = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }

        static void AddMode(float[] d, float freq, float amp, float decay, float start = 0f)
        {
            int s0 = (int)(start * Rate);
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                d[i] += amp * Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t / decay);
            }
        }

        static void AddNoiseBurst(float[] d, float amp, float decay, float lowpass = 1f, float start = 0f)
        {
            int s0 = (int)(start * Rate);
            float y = 0f;
            for (int i = s0; i < d.Length; i++)
            {
                float t = (i - s0) / (float)Rate;
                y += lowpass * (Noise() - y);
                d[i] += amp * y * Mathf.Exp(-t / decay);
            }
        }

        static void Envelope(float[] d, float attack, float release)
        {
            int a = Mathf.Max(1, (int)(attack * Rate)), r = Mathf.Max(1, (int)(release * Rate));
            for (int i = 0; i < a && i < d.Length; i++) d[i] *= i / (float)a;
            for (int i = 0; i < r && i < d.Length; i++) d[d.Length - 1 - i] *= i / (float)r;
        }

        /// <summary>Make a seamless loop by cross-fading the tail into the head.</summary>
        static float[] Loopify(float[] d, float fade)
        {
            int f = (int)(fade * Rate);
            int n = d.Length - f;
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = d[i];
            for (int i = 0; i < f; i++)
            {
                float w = i / (float)f;
                o[i] = d[i] * w + d[n + i] * (1f - w);
            }
            return o;
        }

        // Biquad band-pass (RBJ cookbook)
        static void BandPass(float[] d, float f0, float q)
        {
            float w0 = 2f * Mathf.PI * f0 / Rate, alpha = Mathf.Sin(w0) / (2f * q), c = Mathf.Cos(w0);
            float b0 = alpha, b2 = -alpha, a0 = 1f + alpha, a1 = -2f * c, a2 = 1f - alpha;
            float x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float x = d[i];
                float y = (b0 * x + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                d[i] = y;
            }
        }

        /// <summary>Bat crack. Sweet spot: bright, short "crack". Off-centre: the bat's low bending modes ring ("thunk").</summary>
        public static AudioClip BatCrack(bool sweet)
        {
            var d = new float[(int)(Rate * 0.45f)];
            AddNoiseBurst(d, 1.0f, 0.0012f);
            if (sweet)
            {
                AddMode(d, 1250f, 0.55f, 0.010f);
                AddMode(d, 2350f, 0.35f, 0.007f);
                AddMode(d, 3600f, 0.20f, 0.004f);
                AddMode(d, 175f, 0.10f, 0.030f);
            }
            else
            {
                // First three bending modes of a wood bat ~170, 560, 1150 Hz (Nathan 2000).
                AddMode(d, 170f, 0.75f, 0.090f);
                AddMode(d, 560f, 0.45f, 0.050f);
                AddMode(d, 1150f, 0.30f, 0.020f);
                AddNoiseBurst(d, 0.4f, 0.006f, 0.2f);
            }
            Envelope(d, 0.0002f, 0.05f);
            return Make(sweet ? "crack_sweet" : "crack_dull", d);
        }

        public static AudioClip Whoosh()
        {
            var d = new float[(int)(Rate * 2.2f)];
            for (int i = 0; i < d.Length; i++) d[i] = Noise();
            BandPass(d, 700f, 0.6f);
            var tmp = (float[])d.Clone(); BandPass(tmp, 2400f, 1.2f);
            for (int i = 0; i < d.Length; i++) d[i] = d[i] + 0.4f * tmp[i];
            return Make("whoosh_loop", Loopify(d, 0.2f));
        }

        public static AudioClip MachineThump()
        {
            var d = new float[(int)(Rate * 0.35f)];
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 60f + 90f * Mathf.Exp(-t / 0.03f);
                phase += 2f * Mathf.PI * f / Rate;
                d[i] = Mathf.Sin(phase) * Mathf.Exp(-t / 0.07f);
            }
            AddNoiseBurst(d, 0.6f, 0.01f, 0.3f);
            AddMode(d, 900f, 0.15f, 0.01f); // rubber-on-leather slap
            Envelope(d, 0.0005f, 0.03f);
            return Make("machine_thump", d);
        }

        /// <summary>1 s motor/wheel hum, integer cycles so it loops; pitched by wheel rpm at runtime.</summary>
        public static AudioClip MachineHum()
        {
            var d = new float[Rate];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 120f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 240f * t)
                     + 0.15f * Mathf.Sin(2f * Mathf.PI * 360f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 34f * t)
                     + 0.05f * Noise();
            }
            return Make("machine_hum", d);
        }

        public static AudioClip GroundThud(bool dirt)
        {
            var d = new float[(int)(Rate * 0.25f)];
            if (dirt)
            {
                AddNoiseBurst(d, 0.8f, 0.012f, 0.5f);
                AddMode(d, 210f, 0.6f, 0.03f);
                AddMode(d, 1500f, 0.15f, 0.008f);
            }
            else
            {
                AddNoiseBurst(d, 0.6f, 0.02f, 0.08f);
                AddMode(d, 95f, 0.8f, 0.04f);
            }
            Envelope(d, 0.0005f, 0.02f);
            return Make(dirt ? "thud_dirt" : "thud_grass", d);
        }

        public static AudioClip FenceClang()
        {
            var d = new float[(int)(Rate * 0.9f)];
            AddNoiseBurst(d, 0.7f, 0.004f);
            float[] f = { 310f, 517f, 861f, 1290f, 1733f };
            for (int i = 0; i < f.Length; i++) AddMode(d, f[i], 0.4f / (1 + i * 0.5f), 0.25f / (1 + i * 0.4f));
            // chain-link rattle
            for (int k = 0; k < 12; k++) AddNoiseBurst(d, 0.15f, 0.004f, 0.7f, 0.03f + k * 0.035f + (float)rng.NextDouble() * 0.02f);
            Envelope(d, 0.0003f, 0.1f);
            return Make("fence_clang", d);
        }

        public static AudioClip NetCatch()
        {
            var d = new float[(int)(Rate * 0.4f)];
            AddNoiseBurst(d, 0.8f, 0.06f, 0.15f);
            AddMode(d, 120f, 0.5f, 0.04f);
            Envelope(d, 0.005f, 0.05f);
            return Make("net_catch", d);
        }

        public static AudioClip Beep(float freq, float dur)
        {
            var d = new float[(int)(Rate * dur)];
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.Sin(2f * Mathf.PI * freq * i / Rate) + 0.2f * Mathf.Sin(4f * Mathf.PI * freq * i / Rate);
            Envelope(d, 0.005f, 0.03f);
            return Make($"beep_{freq:0}", d);
        }

        public static AudioClip Chime(bool good)
        {
            var d = new float[(int)(Rate * 0.8f)];
            if (good) { AddMode(d, 784f, 0.6f, 0.25f); AddMode(d, 1175f, 0.5f, 0.25f, 0.09f); AddMode(d, 1568f, 0.4f, 0.3f, 0.18f); }
            else { AddMode(d, 330f, 0.6f, 0.2f); AddMode(d, 262f, 0.5f, 0.25f, 0.12f); }
            Envelope(d, 0.002f, 0.1f);
            return Make(good ? "chime_good" : "chime_bad", d);
        }

        /// <summary>Gusty wind bed: brown noise with slow amplitude modulation, 8 s loop.</summary>
        public static AudioClip WindLoop()
        {
            var d = new float[(int)(Rate * 8.5f)];
            float b = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                b = 0.995f * b + 0.03f * Noise();
                float t = i / (float)Rate;
                float mod = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 8f) * Mathf.Sin(2f * Mathf.PI * t / 2.7f + 1f);
                d[i] = b * mod;
            }
            var hiss = new float[d.Length];
            for (int i = 0; i < d.Length; i++) hiss[i] = Noise();
            BandPass(hiss, 1800f, 0.5f);
            for (int i = 0; i < d.Length; i++) d[i] += 0.05f * hiss[i] * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * i / Rate / 4f));
            return Make("wind_loop", Loopify(d, 0.5f));
        }

        public static AudioClip BirdChirp(int seed)
        {
            var r = new System.Random(seed);
            var d = new float[(int)(Rate * 0.9f)];
            int chirps = 2 + r.Next(3);
            float t0 = 0f;
            for (int c = 0; c < chirps; c++)
            {
                float f0 = 2800f + (float)r.NextDouble() * 1800f, f1 = f0 + 1200f * ((float)r.NextDouble() - 0.3f);
                float len = 0.06f + (float)r.NextDouble() * 0.08f;
                int s0 = (int)(t0 * Rate), n = (int)(len * Rate);
                float ph = 0f;
                for (int i = 0; i < n && s0 + i < d.Length; i++)
                {
                    float u = i / (float)n;
                    ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, u) / Rate;
                    d[s0 + i] += Mathf.Sin(ph) * Mathf.Sin(Mathf.PI * u);
                }
                t0 += len + 0.04f + (float)r.NextDouble() * 0.08f;
            }
            return Make($"bird_{seed}", d);
        }
    }
}
