using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Input;

/// <summary>
/// Every controller input the game reads, in one place.
/// Bindings use "usages" ({TriggerButton}, {Primary2DAxis}, ...) so they work with any Quest controller profile.
///
///   Left stick   snap turn                 Right stick    drive (drive mode)
///   Left grip    pick up / use keyhole     Right grip     pick up / use keyhole
///   X            open / close settings     Right trigger  make and throw the teleport ball (ball mode),
///   Y (hold)     restart the game                         click in the settings menu
/// </summary>
public static class Controls
{
    const string Left = "<XRController>{LeftHand}/";
    const string Right = "<XRController>{RightHand}/";

    public static readonly InputAction LeftStick = Stick(Left);
    public static readonly InputAction RightStick = Stick(Right);
    public static readonly InputAction LeftGrip = Button(Left + "{GripButton}");
    public static readonly InputAction RightGrip = Button(Right + "{GripButton}");
    public static readonly InputAction RightTrigger = Button(Right + "{TriggerButton}");
    public static readonly InputAction XButton = Button(Left + "{PrimaryButton}");
    public static readonly InputAction YButton = Button(Left + "{SecondaryButton}");

    // The right controller's "aim" pose (where it points), used for the menu laser.
    // It is given relative to the play space, like the hand positions.
    public static readonly InputAction RightAimPosition = Value(Right + "pointerPosition", "Vector3");
    public static readonly InputAction RightAimRotation = Value(Right + "pointerRotation", "Quaternion");

    static readonly InputAction LeftHaptic = Haptic(Left);
    static readonly InputAction RightHaptic = Haptic(Right);

    public static InputAction Grip(bool leftHand) => leftHand ? LeftGrip : RightGrip;

    /// <summary>Buzzes one controller.</summary>
    public static void Vibrate(bool leftHand, float strength, float seconds)
    {
        InputAction haptic = leftHand ? LeftHaptic : RightHaptic;
        if (haptic.controls.Count > 0)
            OpenXRInput.SendHapticImpulse(haptic, strength, seconds);
    }

    static InputAction Button(string binding)
    {
        var action = new InputAction(binding: binding, type: InputActionType.Button);
        action.Enable();
        return action;
    }

    static InputAction Stick(string hand)
    {
        return Value(hand + "{Primary2DAxis}", "Vector2");
    }

    static InputAction Value(string binding, string controlType)
    {
        var action = new InputAction(binding: binding, type: InputActionType.Value, expectedControlType: controlType);
        action.Enable();
        return action;
    }

    static InputAction Haptic(string hand)
    {
        var action = new InputAction(binding: hand + "{Haptic}", type: InputActionType.PassThrough);
        action.Enable();
        return action;
    }
}
