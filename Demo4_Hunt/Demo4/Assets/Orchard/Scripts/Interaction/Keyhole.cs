/// <summary>
/// The lock in the middle of a gate. Grip on it tries the key in the inventory.
/// </summary>
public class Keyhole : Interactable
{
    public Gate Gate;

    public override bool CanUse => !Gate.IsOpen;

    protected override void Awake()
    {
        base.Awake();
        AddReachZone(0.16f);
    }

    public override void Use(HandController hand)
    {
        Gate.TryUnlock(Inventory.Instance.Held, hand.transform.position);
    }
}
