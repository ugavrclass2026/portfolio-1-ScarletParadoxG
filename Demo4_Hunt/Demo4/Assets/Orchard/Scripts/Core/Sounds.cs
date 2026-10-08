using System;
using UnityEngine;

/// <summary>
/// Every sound in the game, generated in code from sine waves, noise and simple fades (no audio files).
/// Play() puts a sound at a point in the world so it seems to come from the thing that made it.
/// </summary>
public static class Sounds
{
    const int SampleRate = 44100;
    static readonly System.Random random = new System.Random(3);

    // Collecting
    public static readonly AudioClip AppleCollected = Make("Apple", 0.9f, t =>
        Bell(784f, t, 0f) + Bell(988f, t, 0.08f) + Bell(1175f, t, 0.16f) + Bell(1568f, t, 0.24f) + Crunch(t) * 0.5f);
    public static readonly AudioClip ItemPickedUp = Make("Item", 0.5f, t => Bell(660f, t, 0f) + Bell(880f, t, 0.1f));
    public static readonly AudioClip Win = Make("Win", 2.2f, t =>
        Bell(523f, t, 0f) + Bell(659f, t, 0.15f) + Bell(784f, t, 0.3f) + Bell(1047f, t, 0.45f) * 1.3f +
        Bell(784f, t, 0.75f) + Bell(1047f, t, 0.9f) * 1.5f);

    // Teleport ball
    public static readonly AudioClip BallForm = Make("BallForm", 0.25f, t => Sine(300f + 900f * t, t) * Envelope(t, 0.25f) * 0.25f);
    public static readonly AudioClip Throw = MakeWhoosh("Throw", 0.35f, 0.3f);
    public static readonly AudioClip Bounce = Make("Bounce", 0.08f, t => Sine(700f, t) * Fade(t, 60f) * 0.5f + Noise() * Fade(t, 120f) * 0.3f);
    public static readonly AudioClip BallLand = Make("Land", 0.25f, t => Mathf.Sin(2f * Mathf.PI * (900f * t - 1500f * t * t)) * Fade(t, 14f) * 0.45f);
    public static readonly AudioClip Teleport = MakeWhoosh("Teleport", 0.45f, 0.08f);
    public static readonly AudioClip Fizzle = Make("Fizzle", 0.4f, t => (Noise() * 0.4f + Sine(500f - 700f * t, t) * 0.3f) * Fade(t, 7f));

    // Moving
    public static readonly AudioClip Turn = Make("Turn", 0.04f, t => Noise() * Fade(t, 120f) * 0.3f);
    static readonly AudioClip[] footsteps = { MakeStep(1), MakeStep(2), MakeStep(3) };

    // Gates
    public static readonly AudioClip GateRattle = Make("Rattle", 0.45f, t =>
        (Clank(t, 0f) + Clank(t, 0.09f) + Clank(t, 0.17f) + Clank(t, 0.26f) * 0.6f + Clank(t, 0.34f) * 0.4f) * 0.6f);
    public static readonly AudioClip GateUnlock = Make("Unlock", 0.4f, t => Clank(t, 0f) + Sine(90f, t) * Fade(t, 10f) * 0.6f + Clank(t, 0.12f) * 0.7f);
    public static readonly AudioClip GateCreak = Make("Creak", 1.4f, t =>
        Square(140f + 60f * Mathf.Sin(t * 5f), t) * Envelope(t, 1.4f) * 0.08f * (0.6f + 0.4f * Mathf.Sin(t * 37f)));

    // Items and menu
    public static readonly AudioClip ScannerBeep = Make("Beep", 0.07f, t => Sine(1500f, t) * Envelope(t, 0.07f) * 0.35f);
    public static readonly AudioClip Click = Make("Click", 0.04f, t => Sine(2200f, t) * Fade(t, 120f) * 0.4f);
    public static readonly AudioClip MenuOpen = Make("Open", 0.18f, t => Note(660f, t, 0f, 0.08f) + Note(990f, t, 0.07f, 0.1f));
    public static readonly AudioClip MenuClose = Make("Close", 0.18f, t => Note(990f, t, 0f, 0.08f) + Note(660f, t, 0.07f, 0.1f));
    public static readonly AudioClip ResetTick = Make("Tick", 0.03f, t => Sine(1200f, t) * Fade(t, 150f) * 0.3f);

    // Background
    public static readonly AudioClip Wind = MakeWind();
    public static readonly AudioClip[] Birds = { MakeBird(1), MakeBird(2), MakeBird(3), MakeBird(4) };

    public static AudioClip RandomFootstep() => footsteps[UnityEngine.Random.Range(0, footsteps.Length)];

    /// <summary>Plays a clip at a point in the world. It is heard fully within "near" meters, then fades with distance.</summary>
    public static void Play(AudioClip clip, Vector3 position, float volume = 1f, float near = 1.5f)
    {
        var go = new GameObject("Sound " + clip.name);
        go.transform.position = position;
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = volume;
        source.spatialBlend = 1f;
        source.minDistance = near;
        source.maxDistance = 60f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.dopplerLevel = 0f;
        source.Play();
        UnityEngine.Object.Destroy(go, clip.length + 0.1f);
    }

    // ---------------------------------------------------------------- building blocks

    // Fills a clip by asking "wave" for the sample value at each moment t (in seconds).
    static AudioClip Make(string name, float seconds, Func<float, float> wave)
    {
        int count = (int)(seconds * SampleRate);
        var samples = new float[count];
        for (int i = 0; i < count; i++)
            samples[i] = Mathf.Clamp(wave(i / (float)SampleRate), -1f, 1f);

        AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
        clip.SetData(samples, 0);
        clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return clip;
    }

    // Air rushing past: noise that is smoothed (low-passed) by an amount that sweeps up then down.
    static AudioClip MakeWhoosh(string name, float seconds, float volume)
    {
        float smoothed = 0f;
        return Make(name, seconds, t =>
        {
            float x = t / seconds;
            float brightness = 0.02f + 0.25f * Mathf.Sin(x * Mathf.PI);
            smoothed += (Noise() - smoothed) * brightness;
            return smoothed * Mathf.Sin(x * Mathf.PI) * volume * 3f;
        });
    }

    // A soft step on grass: a short burst of filtered noise with a low thump.
    static AudioClip MakeStep(int variant)
    {
        float smoothed = 0f;
        float pitch = 70f + variant * 12f;
        return Make("Step" + variant, 0.18f, t =>
        {
            smoothed += (Noise() - smoothed) * 0.25f;
            return (smoothed * 0.8f * Fade(t, 25f) + Sine(pitch, t) * Fade(t, 30f) * 0.5f) * Mathf.Clamp01(t / 0.01f);
        });
    }

    // Gentle wind that loops: slowly swelling filtered noise. The end is blended into the start so the loop has no click.
    static AudioClip MakeWind()
    {
        const float seconds = 8f;
        int count = (int)(seconds * SampleRate);
        var samples = new float[count];
        float smoothed = 0f, smoother = 0f;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            smoothed += (Noise() - smoothed) * 0.03f;
            smoother += (smoothed - smoother) * 0.1f;
            float swell = 0.55f + 0.3f * Mathf.Sin(t * Mathf.PI * 2f / seconds) + 0.15f * Mathf.Sin(t * Mathf.PI * 2f * 3f / seconds);
            samples[i] = smoother * swell * 2.5f;
        }
        const int blend = SampleRate / 2;
        for (int i = 0; i < blend; i++)
        {
            float w = i / (float)blend;
            samples[i] = samples[i] * w + samples[count - blend + i] * (1f - w);
        }
        var trimmed = new float[count - blend];
        Array.Copy(samples, trimmed, trimmed.Length);

        AudioClip clip = AudioClip.Create("Wind", trimmed.Length, 1, SampleRate, false);
        clip.SetData(trimmed, 0);
        clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return clip;
    }

    // A bird call: a few quick chirps that sweep in pitch.
    static AudioClip MakeBird(int variant)
    {
        float baseNote = 2200f + variant * 350f;
        int chirps = 2 + variant % 3;
        return Make("Bird" + variant, 0.15f * chirps + 0.1f, t =>
        {
            float local = t % 0.15f;
            int index = (int)(t / 0.15f);
            if (index >= chirps || local > 0.09f)
                return 0f;
            float sweep = baseNote + (variant % 2 == 0 ? 1200f : -900f) * local / 0.09f;
            return Mathf.Sin(2f * Mathf.PI * sweep * local) * Mathf.Sin(local / 0.09f * Mathf.PI) * 0.3f;
        });
    }

    static float Sine(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);
    static float Square(float frequency, float t) => Sine(frequency, t) >= 0f ? 1f : -1f;
    static float Noise() => (float)random.NextDouble() * 2f - 1f;

    // Dies away quickly after t = 0 (silent before it).
    static float Fade(float t, float speed) => t < 0f ? 0f : Mathf.Exp(-t * speed);

    // Quick fade in, quick fade out at the end.
    static float Envelope(float t, float length) => Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((length - t) / 0.03f);

    // A short musical note starting at "start" and lasting "length" seconds.
    static float Note(float frequency, float t, float start, float length)
    {
        float local = t - start;
        if (local < 0f || local > length)
            return 0f;
        return Sine(frequency, local) * Envelope(local, length) * 0.3f;
    }

    // A bell-like note: a tone plus a quieter overtone, ringing out.
    static float Bell(float frequency, float t, float start)
    {
        float local = t - start;
        if (local < 0f)
            return 0f;
        return (Sine(frequency, local) + 0.35f * Sine(frequency * 2.01f, local)) * Fade(local, 5f) * Mathf.Clamp01(local / 0.005f) * 0.18f;
    }

    // The bite of an apple: a very short burst of noise.
    static float Crunch(float t) => Noise() * Fade(t, 40f) * 0.6f;

    // Metal hitting metal: a bright ring that stops quickly.
    static float Clank(float t, float start)
    {
        float local = t - start;
        if (local < 0f)
            return 0f;
        return (Sine(1250f, local) * 0.5f + Sine(1870f, local) * 0.3f + Noise() * 0.4f * Fade(local, 80f)) * Fade(local, 25f) * 0.6f;
    }
}
