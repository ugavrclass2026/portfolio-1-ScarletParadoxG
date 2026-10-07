using UnityEngine;

/// <summary>
/// One tile of the stone box puzzle, made of square cells. While held near the grid, a see-through
/// "ghost" shows where it will snap. Letting go there places it on the grid.
/// Grabbing a placed tile takes it off the grid again.
/// </summary>
[RequireComponent(typeof(PhysicsGrabbable))]
public class PuzzleTile : MonoBehaviour
{
    [Tooltip("The squares this tile covers, in cells. (0,0) is the square at the tile's origin. " +
             "Cell (x, y) sits at local position (x, y) * cell size.")]
    public Vector2Int[] cells;

    public TileGrid grid;
    [Tooltip("See-through copy of the tile shown at the snap position.")]
    public GameObject ghost;

    PhysicsGrabbable grabbable;
    Rigidbody body;
    Transform startParent;

    void Awake()
    {
        grabbable = GetComponent<PhysicsGrabbable>();
        body = GetComponent<Rigidbody>();
        startParent = transform.parent;

        grabbable.Grabbed += OnGrabbed;
        grabbable.Released += OnReleased;
    }

    void Update()
    {
        Pose snapPose = default;
        bool showGhost = grabbable.IsHeld && grid.TryGetSnapPose(this, out snapPose);

        ghost.SetActive(showGhost);
        if (showGhost)
            ghost.transform.SetPositionAndRotation(snapPose.position, snapPose.rotation);
    }

    void OnGrabbed(Grabbable g)
    {
        grid.Remove(this);
        transform.SetParent(startParent, true);
        body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void OnReleased(Grabbable g)
    {
        ghost.SetActive(false);
        grid.TryPlace(this);
    }

    /// <summary>Called by the grid: freeze the tile at its snap position.</summary>
    public void SnapTo(Pose pose, Transform newParent)
    {
        body.isKinematic = true;

        // Interpolation smooths a body between physics steps using its own physics position, which ignores
        // movement of the parent. Without turning it off, placed tiles lag behind the sliding panel.
        body.interpolation = RigidbodyInterpolation.None;

        transform.SetPositionAndRotation(pose.position, pose.rotation);
        transform.SetParent(newParent, true);
    }

    /// <summary>Called by the grid when the puzzle is solved: the tile can no longer be picked up.</summary>
    public void Lock()
    {
        grabbable.enabled = false;
    }
}
