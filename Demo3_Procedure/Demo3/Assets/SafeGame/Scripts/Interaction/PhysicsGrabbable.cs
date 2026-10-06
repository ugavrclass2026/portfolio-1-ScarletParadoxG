using UnityEngine;

/// <summary>
/// An object with a Rigidbody that can be held. It is moved by setting its velocity (or pushing it with a force),
/// never by teleporting its transform, so walls and other colliders still stop it while it is held.
///
/// Two ways of following the hand:
/// - Free objects (screwdriver, tiles, crate lid) copy the hand's position and rotation.
/// - Objects with a Joint (doors, levers) are pulled by a spring at the point where the hand grabbed them.
///   The joint decides how they can move.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PhysicsGrabbable : Grabbable
{
    [Tooltip("Optional. If set, the object lines up so this point sits in the hand (used for the screwdriver). " +
             "If empty, the object keeps the position it had relative to the hand when grabbed.")]
    public Transform gripPoint;

    [Tooltip("Fastest speed (m/s) a held free object may move. Keeps physics stable if the hand jumps.")]
    public float maxSpeed = 6f;

    [Header("Jointed objects only")]
    [Tooltip("Spring strength pulling the grabbed point toward the hand.")]
    public float pullStrength = 250f;
    [Tooltip("Slows the pull down so the object does not overshoot or wobble.")]
    public float pullDamping = 25f;

    [Tooltip("If the hand ends up this far from the object (for example the object is stuck against a wall), the hand lets go.")]
    public float breakDistance = 0.4f;

    Rigidbody body;
    Joint joint;
    bool usedGravity;

    // Free objects: the object's pose relative to the hand.
    Vector3 positionInHand;
    Quaternion rotationInHand;

    // Jointed objects: the point on the object (in its own space) that the hand is pulling.
    Vector3 localGrabPoint;

    Vector3 startPosition;
    Quaternion startRotation;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody>();
        joint = GetComponent<Joint>();
        body.maxAngularVelocity = 30f;
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    protected override void OnGrab()
    {
        Transform hand = Holder.GrabPoint;

        body.isKinematic = false;
        usedGravity = body.useGravity;
        body.useGravity = false;

        if (gripPoint != null)
        {
            // Snap the object so its grip point lines up with the hand.
            Quaternion gripRotation = Quaternion.Inverse(transform.rotation) * gripPoint.rotation;
            Vector3 gripPosition = transform.InverseTransformPoint(gripPoint.position);
            rotationInHand = Quaternion.Inverse(gripRotation);
            positionInHand = -(rotationInHand * gripPosition);
        }
        else
        {
            // Keep the object exactly where it is relative to the hand.
            rotationInHand = Quaternion.Inverse(hand.rotation) * body.rotation;
            positionInHand = Quaternion.Inverse(hand.rotation) * (body.position - hand.position);
        }

        localGrabPoint = transform.InverseTransformPoint(hand.position);
    }

    protected override void OnRelease()
    {
        // The object keeps its current velocity, so it can be thrown.
        body.useGravity = usedGravity;
    }

    void FixedUpdate()
    {
        if (!IsHeld)
        {
            KeepInsidePlayArea();
            return;
        }

        float distanceFromHand = joint != null ? PullTowardHand() : FollowHand();

        if (distanceFromHand > breakDistance)
            Holder.Release();
    }

    // Returns how far the object is from where the hand wants it.
    float FollowHand()
    {
        Transform hand = Holder.GrabPoint;
        Vector3 targetPosition = hand.position + hand.rotation * positionInHand;
        Quaternion targetRotation = hand.rotation * rotationInHand;
        float dt = Time.fixedDeltaTime;

        // Velocity needed to reach the target in one physics step.
        Vector3 velocity = (targetPosition - body.position) / dt;
        body.linearVelocity = Vector3.ClampMagnitude(velocity, maxSpeed);

        // Angular velocity needed to reach the target rotation in one physics step.
        Quaternion rotationChange = targetRotation * Quaternion.Inverse(body.rotation);
        rotationChange.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f)
            angle -= 360f;

        if (Mathf.Abs(angle) > 0.01f)
            body.angularVelocity = axis * (angle * Mathf.Deg2Rad / dt);
        else
            body.angularVelocity = Vector3.zero;

        return Vector3.Distance(targetPosition, body.position);
    }

    float PullTowardHand()
    {
        Vector3 handPosition = Holder.GrabPoint.position;
        Vector3 grabPoint = transform.TransformPoint(localGrabPoint);
        Vector3 pointVelocity = body.GetPointVelocity(grabPoint);

        // A damped spring: pull toward the hand, push against the current motion.
        Vector3 acceleration = (handPosition - grabPoint) * pullStrength - pointVelocity * pullDamping;
        body.AddForceAtPosition(acceleration * body.mass, grabPoint);

        return Vector3.Distance(handPosition, grabPoint);
    }

    // Safety net: anything that escapes the room is put back where it started.
    void KeepInsidePlayArea()
    {
        if (body.isKinematic || GameManager.Instance == null)
            return;

        if (!GameManager.Instance.playArea.Contains(body.position))
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = startPosition;
            body.rotation = startRotation;
        }
    }
}
