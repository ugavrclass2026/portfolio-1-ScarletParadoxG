using UnityEngine;

/// <summary>
/// Detects when the held screwdriver's tip is on a screw and lined up with it,
/// then turns that screw by however much the screwdriver twists around the screw's axis.
/// The screwdriver's local +Z axis points from the handle to the tip.
/// </summary>
[RequireComponent(typeof(PhysicsGrabbable))]
public class Screwdriver : MonoBehaviour
{
    public Transform tip;
    public Screw[] screws;

    [Tooltip("How close (meters) the tip must be to a screw head.")]
    public float tipReach = 0.03f;
    [Tooltip("How far (degrees) the screwdriver may tilt away from the screw's axis and still turn it.")]
    public float maxTilt = 40f;

    PhysicsGrabbable grabbable;
    Screw engagedScrew;
    Vector3 lastSideways;

    void Awake()
    {
        grabbable = GetComponent<PhysicsGrabbable>();
    }

    void Update()
    {
        Screw screw = null;
        if (grabbable.IsHeld && GameManager.Instance.IsCurrent(GameState.UnscrewCrate))
            screw = FindScrewAtTip();

        if (screw != engagedScrew)
        {
            // Just touched a new screw (or left one): start measuring the twist from here.
            engagedScrew = screw;
            if (engagedScrew != null)
                lastSideways = SidewaysDirection(engagedScrew);
            return;
        }

        if (engagedScrew == null)
            return;

        // Twist since last frame = angle between the old and new sideways direction, around the screw axis.
        Vector3 sideways = SidewaysDirection(engagedScrew);
        float twist = Vector3.SignedAngle(lastSideways, sideways, engagedScrew.Axis);
        lastSideways = sideways;

        engagedScrew.Turn(twist);

        if (engagedScrew.IsOut)
        {
            grabbable.Holder.Vibrate(0.7f, 0.15f);
            engagedScrew = null;
        }
    }

    // The screwdriver's "up" direction flattened onto the plane the screw turns in.
    Vector3 SidewaysDirection(Screw screw)
    {
        return Vector3.ProjectOnPlane(transform.up, screw.Axis);
    }

    Screw FindScrewAtTip()
    {
        foreach (Screw screw in screws)
        {
            if (screw == null || screw.IsOut)
                continue;

            bool tipIsClose = Vector3.Distance(tip.position, screw.transform.position) <= tipReach;
            bool isLinedUp = Vector3.Angle(transform.forward, screw.Axis) <= maxTilt;
            if (tipIsClose && isLinedUp)
                return screw;
        }
        return null;
    }
}
