using System;
using UnityEngine;

/// <summary>
/// Base class for anything a hand can hold while the trigger is held down.
/// The HandController finds the closest enabled Grabbable and highlights it. Disable the component
/// to make the object ungrabbable for now (for example the crate lid while its screws are in).
/// Subclasses decide how the object moves: PhysicsGrabbable follows the hand with physics,
/// SafeHandle only turns around its axle.
/// </summary>
[RequireComponent(typeof(Highlight))]
public abstract class Grabbable : MonoBehaviour
{
    public Highlight Highlight { get; private set; }

    /// <summary>The hand holding this object, or null.</summary>
    public HandController Holder { get; private set; }
    public bool IsHeld => Holder != null;

    public event Action<Grabbable> Grabbed;
    public event Action<Grabbable> Released;

    protected virtual void Awake()
    {
        Highlight = GetComponent<Highlight>();
    }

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
