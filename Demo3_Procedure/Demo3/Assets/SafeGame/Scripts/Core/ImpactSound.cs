using UnityEngine;

/// <summary>
/// Plays a knock when this object hits something hard enough. Louder for faster hits.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class ImpactSound : MonoBehaviour
{
    public enum Kind { Thud, Clack, Tink }

    public Kind kind = Kind.Clack;
    [Tooltip("Slower hits than this (m/s) make no sound.")]
    public float minSpeed = 0.3f;
    public float volume = 0.7f;

    float lastSoundTime;
    float mutedUntil;

    /// <summary>No knocks for the next few seconds (used while the screwdriver is locked onto a screw).</summary>
    public void MuteFor(float seconds)
    {
        mutedUntil = Time.time + seconds;
    }

    void OnCollisionEnter(Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        if (speed < minSpeed || Time.time - lastSoundTime < 0.1f || Time.time < mutedUntil)
            return;

        lastSoundTime = Time.time;
        float loudness = Mathf.Clamp01(speed / 3f) * volume;
        Sounds.Play(ClipFor(kind), collision.GetContact(0).point, loudness);
    }

    static AudioClip ClipFor(Kind kind)
    {
        switch (kind)
        {
            case Kind.Thud: return Sounds.Thud;
            case Kind.Tink: return Sounds.Tink;
            default: return Sounds.Clack;
        }
    }
}
