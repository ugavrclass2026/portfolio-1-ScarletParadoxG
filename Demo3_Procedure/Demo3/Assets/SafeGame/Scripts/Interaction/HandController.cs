using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Input;

/// <summary>
/// One per controller. Each frame it finds the closest interactable object within reach and highlights it.
/// Pressing the trigger presses a button or grabs an object. A held object stays held until the trigger is released.
/// While holding, the hand model is hidden so it does not float away from the object.
/// The hand's own position comes from a TrackedPoseDriver on the same object.
/// </summary>
public class HandController : MonoBehaviour
{
    public bool isLeftHand;

    [Tooltip("Point in the palm used to find nearby objects and to hold them.")]
    public Transform grabPoint;
    [Tooltip("The visible hand. Hidden while holding something.")]
    public GameObject handModel;
    [Tooltip("How close (meters) an object must be to the grab point to be used.")]
    public float reach = 0.06f;

    public Transform GrabPoint => grabPoint;

    InputAction triggerAction;
    InputAction hapticAction;

    Interactable hovered;
    Grabbable held;

    readonly Collider[] nearbyColliders = new Collider[32];

    void OnEnable()
    {
        // Bindings use "usages" ({TriggerButton}, {Haptic}) so they work with any Quest controller profile.
        string device = isLeftHand ? "<XRController>{LeftHand}" : "<XRController>{RightHand}";
        triggerAction = new InputAction("Trigger", InputActionType.Button, device + "/{TriggerButton}");
        hapticAction = new InputAction("Haptic", InputActionType.PassThrough, device + "/{Haptic}");
        triggerAction.Enable();
        hapticAction.Enable();
    }

    void OnDisable()
    {
        Release();
        triggerAction.Dispose();
        hapticAction.Dispose();
    }

    void Update()
    {
        if (held == null)
            UpdateHovered();

        if (triggerAction.WasPressedThisFrame())
            PressTrigger();
        if (triggerAction.WasReleasedThisFrame())
            ReleaseTrigger();
    }

    /// <summary>Trigger went down: press the hovered button or grab the hovered object.</summary>
    public void PressTrigger()
    {
        if (held != null || hovered == null)
            return;

        if (hovered is PushButton button)
        {
            button.Press();
            Vibrate(0.4f, 0.05f);
        }
        else if (hovered is Grabbable grabbable)
        {
            Grab(grabbable);
        }
    }

    /// <summary>Trigger went up: let go of whatever is held.</summary>
    public void ReleaseTrigger()
    {
        Release();
    }

    public void Grab(Grabbable grabbable)
    {
        SetHovered(null);
        held = grabbable;
        handModel.SetActive(false);
        grabbable.BeginGrab(this);
        Vibrate(0.5f, 0.08f);
    }

    public void Release()
    {
        if (held == null)
            return;

        Grabbable letGo = held;
        held = null;
        handModel.SetActive(true);

        // If the other hand took the object, it is no longer ours to release.
        if (letGo.Holder == this)
            letGo.EndGrab();
    }

    public void Vibrate(float strength, float seconds)
    {
        if (hapticAction != null && hapticAction.controls.Count > 0)
            OpenXRInput.SendHapticImpulse(hapticAction, strength, seconds);
    }

    // Finds the closest enabled Interactable whose collider is within reach.
    void UpdateHovered()
    {
        Vector3 point = grabPoint.position;
        int count = Physics.OverlapSphereNonAlloc(point, reach, nearbyColliders, ~0, QueryTriggerInteraction.Collide);

        Interactable closest = null;
        float closestSurface = float.MaxValue;
        float closestCenter = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider collider = nearbyColliders[i];
            Interactable candidate = FindInteractable(collider.transform);
            if (candidate == null)
                continue;

            // Distance to the collider's surface (0 if the point is inside it).
            float surface = Vector3.Distance(point, collider.ClosestPoint(point));
            // Used to break ties when the point is inside several colliders.
            float center = Vector3.Distance(point, collider.bounds.center);

            bool isCloser = surface < closestSurface - 0.001f;
            bool isTiedButMoreCentered = Mathf.Abs(surface - closestSurface) <= 0.001f && center < closestCenter;
            if (isCloser || isTiedButMoreCentered)
            {
                closest = candidate;
                closestSurface = surface;
                closestCenter = center;
            }
        }

        SetHovered(closest);
    }

    // Walks up from a collider to the first enabled Interactable. Disabled ones are skipped,
    // so once the safe handle is disabled, touching it finds the door it is mounted on.
    static Interactable FindInteractable(Transform t)
    {
        while (t != null)
        {
            Interactable interactable = t.GetComponent<Interactable>();
            if (interactable != null && interactable.enabled)
                return interactable;
            t = t.parent;
        }
        return null;
    }

    void SetHovered(Interactable newHovered)
    {
        if (newHovered == hovered)
            return;

        if (hovered != null)
            hovered.Highlight.SetHovered(false);

        hovered = newHovered;

        if (hovered != null)
        {
            hovered.Highlight.SetHovered(true);
            Vibrate(0.1f, 0.02f);
        }
    }
}
