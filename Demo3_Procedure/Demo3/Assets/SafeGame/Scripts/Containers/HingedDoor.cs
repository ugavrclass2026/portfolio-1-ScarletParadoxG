using UnityEngine;

/// <summary>
/// A door on a HingeJoint (a physics constraint that only lets it rotate around one axis, between limits).
/// The hinge's limits also act as the latch: while locked, the door can only open 1 degree,
/// so tugging the handle rattles it. Unlocking widens the limit so the door can be pulled all the way open.
/// The door never opens by itself; the player pulls it by its handle.
/// </summary>
[RequireComponent(typeof(HingeJoint), typeof(AudioSource))]
public class HingedDoor : MonoBehaviour
{
    [Tooltip("How far (degrees) the door can move while locked.")]
    public float latchedAngle = 1f;
    [Tooltip("How far (degrees) the door can open once unlocked.")]
    public float openAngle = 110f;
    [Tooltip("Hinge squeaks. One is picked at random each time the door starts swinging.")]
    public AudioClip[] squeakSounds;

    Rigidbody body;
    HingeJoint hinge;
    AudioSource squeakSource;
    bool locked = true;
    float nextRattleTime;

    /// <summary>How far the door is open, in degrees (0 = closed).</summary>
    public float Angle
    {
        get
        {
            float angle = hinge.angle;
            return float.IsNaN(angle) ? 0f : angle; // the hinge can report NaN when exactly closed
        }
    }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        hinge = GetComponent<HingeJoint>();
        squeakSource = GetComponent<AudioSource>();
        SetMaxAngle(latchedAngle);
    }

    void Update()
    {
        float speed = body.angularVelocity.magnitude;
        if (speed < 0.3f)
            return;

        if (locked)
        {
            // Tugging a locked door: it hits the latch and rattles.
            if (Angle >= latchedAngle - 0.5f && Time.time >= nextRattleTime)
            {
                Sounds.Play(Sounds.Rattle, transform.position, 0.6f);
                nextRattleTime = Time.time + 0.4f;
            }
        }
        else if (speed > 0.5f && !squeakSource.isPlaying)
        {
            // The door is swinging: squeak (one squeak at a time).
            squeakSource.clip = squeakSounds[Random.Range(0, squeakSounds.Length)];
            squeakSource.Play();
        }
    }

    /// <summary>Releases the latch: the door can now be pulled all the way open.</summary>
    public void Unlock()
    {
        locked = false;
        SetMaxAngle(openAngle);
        body.WakeUp();
        Sounds.Play(Sounds.Unlock, transform.position);
    }

    void SetMaxAngle(float maxAngle)
    {
        JointLimits limits = hinge.limits;
        limits.max = maxAngle;
        hinge.limits = limits;
    }
}
