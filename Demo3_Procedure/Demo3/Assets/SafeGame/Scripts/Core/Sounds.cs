using System;
using UnityEngine;

/// <summary>
/// Every sound effect in the game. The clips are generated in code (sine waves, noise and simple fades),
/// so the project needs no audio files. Play puts a sound at a point in the room (fully 3D),
/// so it seems to come from the object that made it.
/// </summary>
public static class Sounds
{
    const int SampleRate = 44100;
    static readonly System.Random random = new System.Random(1);

    // Buttons and screens
    public static readonly AudioClip Click = Make("Click", 0.05f, t => Noise() * Fade(t, 150f) * 0.4f + Sine(1800f, t) * Fade(t, 90f) * 0.5f);
    public static readonly AudioClip Correct = Make("Correct", 0.4f, t => Note(880f, t, 0f, 0.15f) + Note(1320f, t, 0.18f, 0.2f));
    public static readonly AudioClip Wrong = Make("Wrong", 0.45f, t => Square(140f, t) * Envelope(t, 0.45f) * 0.25f);
    public static readonly AudioClip HintChime = Make("Hint", 0.6f, t => Note(660f, t, 0f, 0.25f) + Note(990f, t, 0.12f, 0.4f));

    // Doors, locks and handles
    public static readonly AudioClip Unlock = Make("Unlock", 0.35f, t => Sine(70f, t) * Fade(t, 12f) * 0.9f + Noise() * Fade(t, 40f) * 0.5f);
    public static readonly AudioClip Rattle = Make("Rattle", 0.2f, t => Noise() * (Fade(t, 200f) + Fade(t - 0.06f, 200f) + Fade(t - 0.12f, 200f)) * 0.5f);
    public static readonly AudioClip Tick = Make("Tick", 0.03f, t => Noise() * Fade(t, 300f) * 0.6f + Sine(3500f, t) * Fade(t, 200f) * 0.3f);

    // Objects
    public static readonly AudioClip Tink = Make("Tink", 0.4f, t => (Sine(2600f, t) + 0.6f * Sine(3900f, t)) * Fade(t, 12f) * 0.35f);
    public static readonly AudioClip Clack = Make("Clack", 0.12f, t => Noise() * Fade(t, 60f) * 0.5f + Sine(500f, t) * Fade(t, 50f) * 0.5f);
    public static readonly AudioClip Thud = Make("Thud", 0.25f, t => Sine(110f, t) * Fade(t, 25f) * 0.8f + Noise() * Fade(t, 70f) * 0.3f);
    public static readonly AudioClip Pop = Make("Pop", 0.12f, t => Mathf.Sin(2f * Mathf.PI * (400f * t + 2500f * t * t)) * Fade(t, 30f) * 0.5f);
    public static readonly AudioClip Grind = MakeGrind();

    // Simon Says and winning
    public static readonly AudioClip[] SimonTones = { Tone(415f), Tone(310f), Tone(252f), Tone(209f) }; // red, blue, yellow, green
    public static readonly AudioClip Buzz = Make("Buzz", 0.6f, t => Square(90f, t) * Envelope(t, 0.6f) * 0.25f);
    public static readonly AudioClip Chime = Make("Chime", 1.2f, t => (Sine(1047f, t) + 0.6f * Sine(1568f, t) + 0.3f * Sine(2093f, t)) * Fade(t, 3f) * 0.3f);
    public static readonly AudioClip Win = Make("Win", 1.4f, t => Note(523f, t, 0f, 0.5f) + Note(659f, t, 0.18f, 0.5f) + Note(784f, t, 0.36f, 0.5f) + Note(1047f, t, 0.54f, 0.8f));

    /// <summary>Plays a clip at a point in the room.</summary>
    public static void Play(AudioClip clip, Vector3 position, float volume = 1f)
    {
        AudioSource.PlayClipAtPoint(clip, position, volume);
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
        return clip;
    }

    static AudioClip Tone(float frequency)
    {
        return Make("Tone" + frequency, 0.4f, t => Sine(frequency, t) * Envelope(t, 0.4f) * 0.4f);
    }

    // Stone grinding: noise smoothed into a low rumble, fading in and out.
    static AudioClip MakeGrind()
    {
        float smoothed = 0f;
        return Make("Grind", 2.5f, t =>
        {
            smoothed += (Noise() - smoothed) * 0.05f; // a simple low-pass filter
            return (smoothed * 2.5f + Sine(55f, t) * 0.2f) * Envelope(t, 2.5f) * 0.6f;
        });
    }

    static float Sine(float frequency, float t) => Mathf.Sin(2f * Mathf.PI * frequency * t);
    static float Square(float frequency, float t) => Sine(frequency, t) >= 0f ? 1f : -1f;
    static float Noise() => (float)random.NextDouble() * 2f - 1f;

    // Dies away quickly after t = 0 (silent before it).
    static float Fade(float t, float speed) => t < 0f ? 0f : Mathf.Exp(-t * speed);

    // Quick fade in, quick fade out at the end.
    static float Envelope(float t, float length) => Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((length - t) / 0.05f);

    // A short musical note starting at "start" and lasting "length" seconds.
    static float Note(float frequency, float t, float start, float length)
    {
        float local = t - start;
        if (local < 0f || local > length)
            return 0f;
        return Sine(frequency, local) * Envelope(local, length) * Fade(local, 4f) * 0.35f;
    }
}
