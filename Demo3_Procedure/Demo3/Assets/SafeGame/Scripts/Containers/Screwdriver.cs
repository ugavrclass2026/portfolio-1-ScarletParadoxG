using UnityEngine;

/// <summary>
/// The screwdriver. When its tip is brought close to a screw and roughly lined up, it snaps onto the screw:
/// from then on it stays on the screw's axis and only twists, turning the screw by 1.5x the hand's twist
/// (so it needs less wrist turning than a real one). Pulling the hand away or tilting it a lot unsnaps it.
/// It works like a ratchet: the first direction you twist is the unscrewing direction, and twisting back
/// is a free return stroke. Lift it off and snap it on again to pick the other direction.
/// The screwdriver's local +Z axis points from the handle to the tip.
/// </summary>
[RequireComponent(typeof(PhysicsGrabbable), typeof(ImpactSound))]
public class Screwdriver : MonoBehaviour
{
    public Transform tip;
    public Screw[] screws;

    [Header("Snapping onto a screw")]
    [Tooltip("How close (meters) the tip must come to a screw head to snap on.")]
    public float snapDistance = 0.04f;
    [Tooltip("How far (degrees) the screwdriver may be tilted from the screw's axis and still snap on.")]
    public float maxSnapTilt = 45f;
    [Tooltip("Unsnaps if the hand pulls back this far (meters) along the screw's axis...")]
    public float letGoDistance = 0.08f;
    [Tooltip("...or moves this far (meters) sideways from the axis...")]
    public float maxSideways = 0.15f;
    [Tooltip("...or tilts this far (degrees) from the axis.")]
    public float letGoTilt = 55f;

    [Header("Turning")]
    [Tooltip("The screw turns this many times as far as the hand twists.")]
    public float turnMultiplier = 1.5f;
    [Tooltip("A ratchet click plays every this many degrees of turning.")]
    public float clickEveryDegrees = 30f;

    PhysicsGrabbable grabbable;
    Rigidbody body;
    ImpactSound impactSound;

    Screw engagedScrew;       // the screw the screwdriver is snapped onto, or null
    Vector3 startUp;          // the screwdriver's "up" when it snapped on
    float twistAngle;         // how far it has turned since snapping on
    Vector3 lastHandSideways; // the hand's "up" last frame, flattened onto the screw's turning plane
    float degreesSinceClick;
    float tipDistance;        // distance from the screwdriver's origin to its tip
    int turnDirection;        // +1 or -1 once the player has picked a direction for this screw, 0 before that
    float undecidedTwist;     // twist so far, before a direction has been picked

    void Awake()
    {
        grabbable = GetComponent<PhysicsGrabbable>();
        body = GetComponent<Rigidbody>();
        impactSound = GetComponent<ImpactSound>();
        tipDistance = transform.InverseTransformPoint(tip.position).z;
        grabbable.Released += g => LetGoOfScrew();
    }

    void Update()
    {
        bool canTurnScrews = grabbable.IsHeld && GameManager.Instance.IsCurrent(GameState.UnscrewCrate);

        if (engagedScrew == null)
        {
            if (canTurnScrews)
                TrySnapOntoScrew();
            return;
        }

        if (!canTurnScrews || engagedScrew.IsOut || HandPulledAway())
        {
            LetGoOfScrew();
            return;
        }

        TurnWithHand();
    }

    // Detection: snap onto the first screw whose head is close to the tip and lined up with the screwdriver.
    void TrySnapOntoScrew()
    {
        foreach (Screw screw in screws)
        {
            if (screw == null || screw.IsOut)
                continue;

            bool tipIsClose = Vector3.Distance(tip.position, screw.transform.position) <= snapDistance;
            bool isLinedUp = Vector3.Angle(transform.forward, screw.Axis) <= maxSnapTilt;
            if (tipIsClose && isLinedUp)
            {
                SnapOnto(screw);
                return;
            }
        }
    }

    void SnapOnto(Screw screw)
    {
        engagedScrew = screw;
        twistAngle = 0f;
        degreesSinceClick = 0f;
        turnDirection = 0;
        undecidedTwist = 0f;
        startUp = Vector3.ProjectOnPlane(transform.up, screw.Axis).normalized;
        lastHandSideways = HandSideways();

        // From now on this script places the screwdriver, not the physics hand-following.
        // It also stops colliding, so it can't knock into the crate or the safe while it turns.
        grabbable.followHand = false;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.detectCollisions = false;
        PlaceOnScrew();

        Sounds.Play(Sounds.Tick, tip.position);
        grabbable.Holder.Vibrate(0.4f, 0.04f);
    }

    void TurnWithHand()
    {
        // How far the hand has twisted around the screw's axis since last frame.
        Vector3 sideways = HandSideways();
        float handTwist = Vector3.SignedAngle(lastHandSideways, sideways, engagedScrew.Axis);
        lastHandSideways = sideways;

        // The screwdriver itself always follows the wrist.
        float turn = handTwist * turnMultiplier;
        twistAngle += turn;

        // The first clear twist (10 degrees one way) picks the unscrewing direction for this screw.
        if (turnDirection == 0)
        {
            undecidedTwist += turn;
            if (Mathf.Abs(undecidedTwist) >= 10f)
                turnDirection = undecidedTwist > 0f ? 1 : -1;
        }

        // Like a ratchet: turning the chosen way turns the screw, turning back is a free return stroke.
        bool turningChosenWay = turnDirection != 0 && turn * turnDirection > 0f;
        if (!turningChosenWay)
        {
            PlaceOnScrew();
            return;
        }
        engagedScrew.Turn(turn);

        degreesSinceClick += Mathf.Abs(turn);
        if (degreesSinceClick >= clickEveryDegrees)
        {
            degreesSinceClick = 0f;
            Sounds.Play(Sounds.Tick, tip.position, 0.6f);
            grabbable.Holder.Vibrate(0.25f, 0.02f);
        }

        if (engagedScrew.IsOut)
        {
            grabbable.Holder.Vibrate(0.7f, 0.15f);
            LetGoOfScrew();
            return;
        }

        PlaceOnScrew();
    }

    // Puts the screwdriver on the screw's axis with its tip on the head, turned by twistAngle.
    void PlaceOnScrew()
    {
        Vector3 axis = engagedScrew.Axis;
        Quaternion rotation = Quaternion.AngleAxis(twistAngle, axis) * Quaternion.LookRotation(axis, startUp);
        Vector3 position = engagedScrew.transform.position - rotation * (Vector3.forward * tipDistance);
        transform.SetPositionAndRotation(position, rotation);
    }

    void LetGoOfScrew()
    {
        if (engagedScrew == null)
            return;

        engagedScrew = null;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.detectCollisions = true;
        body.WakeUp();
        grabbable.followHand = true;

        // Stay quiet while it swings back to the hand, which can brush the crate on the way.
        impactSound.MuteFor(0.3f);
    }

    bool HandPulledAway()
    {
        Transform hand = grabbable.Holder.grabPoint;
        Vector3 fromScrew = hand.position - engagedScrew.transform.position;

        // Measured along the screw's axis (pulling back) and across it (moving sideways).
        float pulledBack = Vector3.Dot(fromScrew, -engagedScrew.Axis) - tipDistance;
        float sideways = Vector3.ProjectOnPlane(fromScrew, engagedScrew.Axis).magnitude;
        bool tooTilted = Vector3.Angle(hand.forward, engagedScrew.Axis) > letGoTilt;

        return pulledBack > letGoDistance || sideways > maxSideways || tooTilted;
    }

    // The hand's "up" direction flattened onto the plane the screw turns in.
    Vector3 HandSideways()
    {
        return Vector3.ProjectOnPlane(grabbable.Holder.grabPoint.up, engagedScrew.Axis);
    }
}
