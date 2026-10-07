using UnityEngine;

/// <summary>
/// The spoked wheel on the wall safe door. A scripted constraint: it can only spin around its own
/// Z axis (the axle), up to maxAngle in either direction (several full turns).
/// While held, it turns by however much the hand moves around the axle each frame,
/// so the player can let go, grab a new spoke and keep turning.
/// </summary>
public class SafeHandle : Grabbable
{
    [Tooltip("How far (degrees) the wheel can turn either way. 720 = two full turns.")]
    public float maxAngle = 720f;
    [Tooltip("A ratchet click plays every this many degrees.")]
    public float clickEveryDegrees = 15f;

    /// <summary>Current turn in degrees, from -maxAngle to +maxAngle.</summary>
    public float Angle { get; private set; }

    Quaternion restRotation;
    Vector3 lastHandDirection;
    float angleAtLastClick;

    void Start()
    {
        restRotation = transform.localRotation;
    }

    protected override void OnGrab()
    {
        lastHandDirection = DirectionToHand();
    }

    void Update()
    {
        if (!IsHeld)
            return;

        // How far the hand has moved around the axle since last frame.
        Vector3 handDirection = DirectionToHand();
        float handTurn = Vector3.SignedAngle(lastHandDirection, handDirection, Axle);
        lastHandDirection = handDirection;

        Angle = Mathf.Clamp(Angle + handTurn, -maxAngle, maxAngle);
        transform.localRotation = restRotation * Quaternion.AngleAxis(Angle, Vector3.forward);

        if (Mathf.Abs(Angle - angleAtLastClick) >= clickEveryDegrees)
        {
            angleAtLastClick = Angle;
            Sounds.Play(Sounds.Tick, transform.position, 0.8f);
            Holder.Vibrate(0.2f, 0.02f);
        }
    }

    // Spinning around the axle does not change it.
    Vector3 Axle => transform.forward;

    // Direction from the axle to the hand, flattened onto the plane the wheel spins in.
    Vector3 DirectionToHand()
    {
        Vector3 toHand = Holder.grabPoint.position - transform.position;
        return Vector3.ProjectOnPlane(toHand, Axle);
    }
}
