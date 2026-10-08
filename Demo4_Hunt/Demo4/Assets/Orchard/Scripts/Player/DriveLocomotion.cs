using UnityEngine;

/// <summary>
/// Drive mode: push the right stick to walk in that direction, relative to where you are looking.
/// The body is a CharacterController, so hedges, gates, benches and statues stop you.
/// Comfort choices:
/// - full speed straight away and a dead stop on release (slow speeding up and slowing down causes more sickness),
/// - no up and down movement: the floor is flat everywhere,
/// - an optional vignette that darkens the edges of the view while moving.
/// </summary>
public class DriveLocomotion : MonoBehaviour
{
    const float DeadZone = 0.15f;
    const float StepLength = 0.75f; // meters between footstep sounds

    PlayerRig rig;
    float distanceSinceStep;

    void Awake()
    {
        rig = GetComponent<PlayerRig>();
    }

    void Update()
    {
        float speed = 0f;
        if (Settings.Travel == TravelMode.Drive && !SettingsMenu.BlocksInput && !rig.IsTeleporting)
            speed = Drive();

        // The vignette grows with how fast the player is actually moving (not while bumping into a wall).
        float vignette = Settings.DriveVignette ? Mathf.Clamp01(speed / Settings.DriveSpeed) : 0f;
        ComfortEffects.Instance.SetVignette(vignette);
    }

    // Moves the body and returns the speed it really moved at.
    float Drive()
    {
        Vector2 stick = Controls.RightStick.ReadValue<Vector2>();
        if (stick.magnitude < DeadZone)
            return 0f;

        Vector3 forward = rig.FlatForward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 direction = Vector3.ClampMagnitude(forward * stick.y + right * stick.x, 1f);

        Vector3 before = transform.position;
        rig.Body.Move(direction * Settings.DriveSpeed * Time.deltaTime);

        // Stay exactly on the floor.
        if (transform.position.y != 0f)
        {
            transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
            Physics.SyncTransforms();
        }

        float moved = Vector3.Distance(before, transform.position);
        distanceSinceStep += moved;
        if (distanceSinceStep > StepLength)
        {
            distanceSinceStep = 0f;
            Sounds.Play(Sounds.RandomFootstep(), rig.FeetPosition, 0.35f);
        }
        return moved / Time.deltaTime;
    }
}
