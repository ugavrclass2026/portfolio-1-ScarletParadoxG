using UnityEngine;

/// <summary>
/// The spoked handle on the wall safe door. A scripted constraint: it can only spin around its own
/// Z axis (the axle), and only up to maxAngle in either direction.
/// While held, it turns by the same angle the hand moves around the axle.
/// </summary>
public class SafeHandle : Grabbable
{
    public float maxAngle = 90f;

    /// <summary>Current turn in degrees, from -maxAngle to +maxAngle.</summary>
    public float Angle { get; private set; }

    Quaternion restRotation;
    Vector3 handDirectionAtGrab;
    float angleAtGrab;

    void Start()
    {
        restRotation = transform.localRotation;
    }

    protected override void OnGrab()
    {
        handDirectionAtGrab = DirectionToHand();
        angleAtGrab = Angle;
    }

    void Update()
    {
        if (!IsHeld)
            return;

        // How far the hand has moved around the axle since it grabbed the handle.
        float handTurn = Vector3.SignedAngle(handDirectionAtGrab, DirectionToHand(), Axle);

        Angle = Mathf.Clamp(angleAtGrab + handTurn, -maxAngle, maxAngle);
        transform.localRotation = restRotation * Quaternion.AngleAxis(Angle, Vector3.forward);
    }

    Vector3 Axle => transform.forward;

    // Direction from the axle to the hand, flattened onto the plane the handle spins in.
    Vector3 DirectionToHand()
    {
        Vector3 toHand = Holder.GrabPoint.position - transform.position;
        return Vector3.ProjectOnPlane(toHand, Axle);
    }
}
