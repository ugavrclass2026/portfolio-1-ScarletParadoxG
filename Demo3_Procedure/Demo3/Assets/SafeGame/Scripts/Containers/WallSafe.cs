using UnityEngine;

/// <summary>
/// Container 1: the large wall safe.
/// Turning the spoked wheel two full turns unlocks the door. The player then pulls the door open,
/// either by the spoked handle or by the grip bar on the side. While locked, the grip bar can only rattle the door.
/// </summary>
public class WallSafe : MonoBehaviour
{
    public SafeHandle handle;
    [Tooltip("On the same object as the handle. Lets the handle pull the door once it is unlocked.")]
    public PhysicsGrabbable handlePull;
    public HingedDoor door;

    [Tooltip("Degrees the wheel must turn (either way) to unlock the door. 720 = two full turns.")]
    public float unlockAngle = 720f;
    [Tooltip("Degrees the door must be opened for this stage to count as done.")]
    public float openedAngle = 70f;

    bool unlocked;

    void Start()
    {
        handlePull.enabled = false;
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

        // The handle stops turning and becomes a pull handle for the door.
        HandController hand = handle.Holder;
        if (hand != null)
            hand.Release();
        handle.enabled = false;
        handlePull.enabled = true;

        door.Unlock();

        // The hand that turned the handle keeps holding on, now pulling the door.
        if (hand != null)
            hand.Grab(handlePull);
    }
}
