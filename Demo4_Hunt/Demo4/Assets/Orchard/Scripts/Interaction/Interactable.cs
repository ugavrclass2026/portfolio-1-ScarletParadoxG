using UnityEngine;

/// <summary>
/// Anything a hand can use with the grip button: apples, items and gate keyholes.
/// It needs a trigger collider on the Interactable layer so hands can find it (see AddReachZone).
/// </summary>
public abstract class Interactable : MonoBehaviour
{
    public Highlight Highlight { get; private set; }

    /// <summary>False when it should be ignored, for example a keyhole whose gate is already open.</summary>
    public virtual bool CanUse => true;

    /// <summary>Called when a hand that is close presses grip.</summary>
    public abstract void Use(HandController hand);

    protected virtual void Awake()
    {
        Highlight = gameObject.AddComponent<Highlight>();
    }

    /// <summary>
    /// Adds the invisible ball around the object that a hand has to touch.
    /// It is a bit bigger than the object, so you do not have to be exact.
    /// </summary>
    protected void AddReachZone(float radius, Vector3 center = default)
    {
        var zone = gameObject.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = radius / Mathf.Max(0.0001f, transform.lossyScale.x);
        zone.center = center;
        gameObject.layer = Layers.Interactable;
    }
}
