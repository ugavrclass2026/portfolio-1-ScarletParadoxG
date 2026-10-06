using UnityEngine;

/// <summary>
/// Container 1: the large wall safe.
/// Turning the handle far enough unlocks the door. The player then pulls the door open on its hinge,
/// either by the handle or by the grip bar on the side.
/// </summary>
public class WallSafe : MonoBehaviour
{
    public SafeHandle handle;
    public HingedDoor door;
    [Tooltip("Lets the player pull the door. Disabled until the handle has been turned.")]
    public PhysicsGrabbable doorGrab;

    [Tooltip("Degrees the handle must turn (either way) to unlock the door.")]
    public float unlockAngle = 80f;
    [Tooltip("Degrees the door must be opened for this stage to count as done.")]
    public float openedAngle = 70f;

    bool unlocked;

    void Start()
    {
        doorGrab.enabled = false;
    }

    void Update()
    {
        if (!GameManager.Instance.IsCurrent(GameState.OpenWallSafe))
            return;

        if (!unlocked && Mathf.Abs(handle.Angle) >= unlockAngle)
            Unlock();

        if (unlocked && door.Angle >= openedAngle)
            GameManager.Instance.CompleteStage(GameState.OpenWallSafe);
    }

    void Unlock()
    {
        unlocked = true;

        // The handle has done its job. Disabling it means touching it now grabs the door instead.
        HandController hand = handle.Holder;
        if (hand != null)
            hand.Release();
        handle.enabled = false;

        // The latch is free: the door pops open a few degrees and can now be pulled.
        door.Unlock(20f);
        doorGrab.enabled = true;

        // The hand that turned the handle keeps holding on, now pulling the door.
        if (hand != null)
            hand.Grab(doorGrab);
    }
}
