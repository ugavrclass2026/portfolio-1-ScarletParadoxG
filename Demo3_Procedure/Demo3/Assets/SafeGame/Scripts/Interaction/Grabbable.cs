using System;

/// <summary>
/// Base class for anything a hand can hold while the trigger is held down.
/// It only tracks who is holding it. Subclasses decide how the object moves:
/// PhysicsGrabbable follows the hand with physics, SafeHandle only turns around its axle.
/// </summary>
public abstract class Grabbable : Interactable
{
    /// <summary>The hand holding this object, or null.</summary>
    public HandController Holder { get; private set; }
    public bool IsHeld => Holder != null;

    public event Action<Grabbable> Grabbed;
    public event Action<Grabbable> Released;

    /// <summary>Called by a HandController when it grabs this object.</summary>
    public void BeginGrab(HandController hand)
    {
        // If the other hand is holding this object, it lets go so this hand can take it.
        HandController previousHolder = Holder;
        Holder = hand;
        if (previousHolder != null)
            previousHolder.Release();

        OnGrab();
        Grabbed?.Invoke(this);
    }

    /// <summary>Called by the HandController that is holding this object when it lets go.</summary>
    public void EndGrab()
    {
        Holder = null;
        OnRelease();
        Released?.Invoke(this);
    }

    protected virtual void OnGrab() { }
    protected virtual void OnRelease() { }
}
