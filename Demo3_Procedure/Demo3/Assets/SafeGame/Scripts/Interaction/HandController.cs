using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Input;

/// <summary>
/// One per controller.
/// - Trigger: grabs the closest grabbable object within reach (highlighted blue) and holds it until released.
///   While holding, the hand model is hidden so it does not float away from the object.
/// - Grip: curls the fingers and points the index finger, which makes pressing buttons more precise.
/// - Fingertips: buttons read them to see if they are being pushed (see PushButton).
/// The hand's own position comes from a TrackedPoseDriver on the same object.
/// </summary>
public class HandController : MonoBehaviour
{
    /// <summary>Every hand in the scene, so buttons can check their fingertips.</summary>
    public static readonly List<HandController> All = new List<HandController>();

    /// <summary>Radius of a fingertip, used when pushing buttons.</summary>
    public const float FingertipRadius = 0.009f;

    public bool isLeftHand;

    [Header("Grabbing")]
    [Tooltip("Point in the palm used to find nearby objects and to hold them.")]
    public Transform grabPoint;
    [Tooltip("The visible hand. Hidden while holding something.")]
    public GameObject handModel;
    [Tooltip("How close (meters) an object must be to the grab point to be grabbed.")]
    public float reach = 0.06f;

    [Header("Pointing")]
    public Transform indexTip;
    [Tooltip("Middle finger tip. It can also push buttons when the hand is open.")]
    public Transform middleTip;
    [Tooltip("Finger joints that curl in when pointing (middle, ring, little finger, thumb).")]
    public Transform[] curlingFingers;
    public float curlAngle = 100f;

    InputAction triggerAction;
    InputAction gripAction;
    InputAction hapticAction;

    Grabbable hovered;
    Grabbable held;

    float pointAmount; // 0 = open hand, 1 = pointing
    Quaternion[] fingerOpenRotations;
    Quaternion[] fingerCurledRotations;

    readonly Collider[] nearbyColliders = new Collider[32];
    readonly List<Vector3> fingertips = new List<Vector3>();

    void Awake()
    {
        // Curling turns each finger toward the palm (the palm faces the other hand).
        float towardPalm = isLeftHand ? 1f : -1f;
        fingerOpenRotations = new Quaternion[curlingFingers.Length];
        fingerCurledRotations = new Quaternion[curlingFingers.Length];
        for (int i = 0; i < curlingFingers.Length; i++)
        {
            fingerOpenRotations[i] = curlingFingers[i].localRotation;
            fingerCurledRotations[i] = fingerOpenRotations[i] * Quaternion.AngleAxis(towardPalm * curlAngle, Vector3.up);
        }
    }

    void OnEnable()
    {
        All.Add(this);

        // Bindings use "usages" ({TriggerButton}, {GripButton}, {Haptic}) so they work with any Quest controller profile.
        string device = isLeftHand ? "<XRController>{LeftHand}" : "<XRController>{RightHand}";
        triggerAction = new InputAction("Trigger", InputActionType.Button, device + "/{TriggerButton}");
        gripAction = new InputAction("Grip", InputActionType.Button, device + "/{GripButton}");
        hapticAction = new InputAction("Haptic", InputActionType.PassThrough, device + "/{Haptic}");
        triggerAction.Enable();
        gripAction.Enable();
        hapticAction.Enable();
    }

    void OnDisable()
    {
        All.Remove(this);
        Release();
        triggerAction.Dispose();
        gripAction.Dispose();
        hapticAction.Dispose();
    }

    void Update()
    {
        UpdatePointing();

        if (held == null)
            UpdateHovered();

        // Trigger down grabs the hovered object; trigger up lets go.
        if (triggerAction.WasPressedThisFrame() && held == null && hovered != null)
            Grab(hovered);
        if (triggerAction.WasReleasedThisFrame())
            Release();
    }

    /// <summary>
    /// Fingertip positions that can push buttons: just the index finger when pointing, the index and middle
    /// fingers when the hand is open, none while holding something. (The ring and little fingers are left out:
    /// they sit a whole numpad row below the index finger and would press the wrong key.)
    /// </summary>
    public List<Vector3> Fingertips()
    {
        fingertips.Clear();
        if (held != null)
            return fingertips;

        fingertips.Add(indexTip.position);
        if (pointAmount < 0.5f)
            fingertips.Add(middleTip.position);
        return fingertips;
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

    // Grip held: blend the fingers toward the curled pose. Released: blend back to open.
    void UpdatePointing()
    {
        float target = gripAction.IsPressed() ? 1f : 0f;
        pointAmount = Mathf.MoveTowards(pointAmount, target, Time.deltaTime * 8f);

        for (int i = 0; i < curlingFingers.Length; i++)
            curlingFingers[i].localRotation = Quaternion.Slerp(fingerOpenRotations[i], fingerCurledRotations[i], pointAmount);
    }

    // Finds the closest enabled Grabbable whose collider is within reach.
    void UpdateHovered()
    {
        Vector3 point = grabPoint.position;
        int count = Physics.OverlapSphereNonAlloc(point, reach, nearbyColliders, ~0, QueryTriggerInteraction.Collide);

        Grabbable closest = null;
        float closestSurface = float.MaxValue;
        float closestCenter = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider collider = nearbyColliders[i];
            Grabbable candidate = FindGrabbable(collider.transform);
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

    // Walks up from a collider to the first enabled Grabbable. Disabled ones are skipped.
    // Door panels have no Grabbable, so a door can only be grabbed by its handle.
    static Grabbable FindGrabbable(Transform t)
    {
        while (t != null)
        {
            foreach (Grabbable grabbable in t.GetComponents<Grabbable>())
            {
                if (grabbable.enabled)
                    return grabbable;
            }
            t = t.parent;
        }
        return null;
    }

    void SetHovered(Grabbable newHovered)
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
