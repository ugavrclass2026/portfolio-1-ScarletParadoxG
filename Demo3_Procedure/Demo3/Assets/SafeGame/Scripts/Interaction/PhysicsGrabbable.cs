using UnityEngine;

/// <summary>
/// Something held that is moved by physics: it moves the Rigidbody on this object or, for a door handle,
/// the door's Rigidbody above it. It sets velocities or pushes with a force, never teleports the transform,
/// so walls and other colliders still stop it while it is held.
///
/// Two ways of following the hand:
/// - Free objects (screwdriver, tiles, crate lid, candy) copy the hand's position and rotation.
/// - Objects on a Joint (door handles, levers) are pulled by a spring at the point where the hand grabbed them.
///   The joint decides how they can move.
/// </summary>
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

    /// <summary>When false the object ignores the hand (the screwdriver turns this off while it is locked onto a screw).</summary>
    [HideInInspector] public bool followHand = true;

    Rigidbody body;

    Joint joint;
    bool normallyUsesGravity;

    // Free objects: the object's pose relative to the hand.
    Vector3 positionInHand;
    Quaternion rotationInHand;

    // Jointed objects: the point on the object (in the body's own space) that the hand is pulling.
    Vector3 localGrabPoint;

    Vector3 startPosition;
    Quaternion startRotation;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponentInParent<Rigidbody>();
        joint = body.GetComponent<Joint>();
        body.maxAngularVelocity = 30f;

        // Remember the gravity setting once. Reading it at grab time would go wrong if the object
        // is taken from the other hand, because gravity is already off then.
        normallyUsesGravity = body.useGravity;

        startPosition = body.position;
        startRotation = body.rotation;
    }

    protected override void OnGrab()
    {
        Transform hand = Holder.grabPoint;
        Transform bodyTransform = body.transform;

        body.isKinematic = false;
        body.useGravity = false;
        body.WakeUp();

        if (gripPoint != null)
        {
            // Snap the object so its grip point lines up with the hand.
            Quaternion gripRotation = Quaternion.Inverse(bodyTransform.rotation) * gripPoint.rotation;
            Vector3 gripPosition = bodyTransform.InverseTransformPoint(gripPoint.position);
            rotationInHand = Quaternion.Inverse(gripRotation);
            positionInHand = -(rotationInHand * gripPosition);
        }
        else
        {
            // Keep the object exactly where it is relative to the hand.
            rotationInHand = Quaternion.Inverse(hand.rotation) * body.rotation;
            positionInHand = Quaternion.Inverse(hand.rotation) * (body.position - hand.position);
        }

        localGrabPoint = bodyTransform.InverseTransformPoint(hand.position);
    }

    protected override void OnRelease()
    {
        body.useGravity = normallyUsesGravity;

        // A body that sat still while held may have been put to sleep by the physics engine.
        // Turning gravity back on does not wake it, so it would float. Wake it explicitly.
        body.WakeUp();
        // The object keeps its current velocity, so it can be thrown.
    }

    void FixedUpdate()
    {
        if (!IsHeld)
        {
            KeepInsidePlayArea();
            return;
        }

        if (!followHand)
            return;

        float distanceFromHand = joint != null ? PullTowardHand() : FollowHand();

        if (distanceFromHand > breakDistance)
            Holder.Release();
    }

    // Returns how far the object is from where the hand wants it.
    float FollowHand()
    {
        Transform hand = Holder.grabPoint;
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
        Vector3 handPosition = Holder.grabPoint.position;
        Vector3 grabPoint = body.transform.TransformPoint(localGrabPoint);
        Vector3 pointVelocity = body.GetPointVelocity(grabPoint);

        // A damped spring: pull toward the hand, push against the current motion.
        Vector3 acceleration = (handPosition - grabPoint) * pullStrength - pointVelocity * pullDamping;
        body.AddForceAtPosition(acceleration * body.mass, grabPoint);

        return Vector3.Distance(handPosition, grabPoint);
    }

    // Safety net: a loose object that escapes the room is put back where it started.
    void KeepInsidePlayArea()
    {
        if (joint != null || body.isKinematic || GameManager.Instance == null)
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
