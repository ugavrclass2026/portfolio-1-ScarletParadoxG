using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.OpenXR.Input;

namespace BattingTrainer
{
    public enum Hand { Left, Right }
    public enum ControllerButton { Trigger, Grip, Primary, Secondary, StickClick }

    /// <summary>
    /// Controller buttons and haptics, bound by usage so they work with the Oculus Touch, Quest Touch
    /// Plus and Touch Pro OpenXR profiles. Poses are not read here: the controllers' TrackedPoseDrivers
    /// move their transforms and <see cref="TrackedBat"/> samples those.
    /// </summary>
    public class TrainerInput : MonoBehaviour
    {
        InputAction[,] buttons;
        InputAction[] sticks;
        InputAction[] haptics;

        static string Dev(Hand h) => h == Hand.Left ? "<XRController>{LeftHand}" : "<XRController>{RightHand}";

        // Created in OnEnable (and disposed in OnDisable) so the actions survive a script reload.
        void OnEnable()
        {
            if (buttons != null) return;
            buttons = new InputAction[2, 5];
            sticks = new InputAction[2];
            haptics = new InputAction[2];
            for (int h = 0; h < 2; h++)
            {
                string d = Dev((Hand)h);
                buttons[h, (int)ControllerButton.Trigger] = MakeButton($"{d}/{{TriggerButton}}");
                buttons[h, (int)ControllerButton.Grip] = MakeButton($"{d}/{{GripButton}}");
                buttons[h, (int)ControllerButton.Primary] = MakeButton($"{d}/{{PrimaryButton}}");
                buttons[h, (int)ControllerButton.Secondary] = MakeButton($"{d}/{{SecondaryButton}}");
                buttons[h, (int)ControllerButton.StickClick] = MakeButton($"{d}/{{Primary2DAxisClick}}");
                sticks[h] = new InputAction(type: InputActionType.Value, binding: $"{d}/{{Primary2DAxis}}", expectedControlType: "Vector2");
                sticks[h].Enable();
                haptics[h] = new InputAction(type: InputActionType.PassThrough, binding: $"{d}/{{Haptic}}");
                haptics[h].Enable();
            }
        }

        static InputAction MakeButton(string path)
        {
            var a = new InputAction(type: InputActionType.Button, binding: path);
            a.Enable();
            return a;
        }

        void OnDisable()
        {
            if (buttons == null) return;
            foreach (var a in buttons) a?.Dispose();
            foreach (var a in sticks) a?.Dispose();
            foreach (var a in haptics) a?.Dispose();
            buttons = null; sticks = null; haptics = null;
        }

        public bool Pressed(Hand h, ControllerButton b) => buttons != null && buttons[(int)h, (int)b].WasPressedThisFrame();
        public bool Held(Hand h, ControllerButton b) => buttons != null && buttons[(int)h, (int)b].IsPressed();
        public Vector2 Stick(Hand h) => sticks != null ? sticks[(int)h].ReadValue<Vector2>() : Vector2.zero;

        public void Haptic(Hand h, float amplitude, float duration)
        {
            if (haptics == null) return;
            var a = haptics[(int)h];
            if (a == null || a.controls.Count == 0) return;
            OpenXRInput.SendHapticImpulse(a, Mathf.Clamp01(amplitude), duration);
        }

        // Stick "flicks" -> discrete steps, so the thumbstick can be used as a 4-way menu.
        readonly int[] lastStickDir = new int[2];

        /// <summary>Returns -1/+1 once per flick on the given axis (0 = x, 1 = y), else 0.</summary>
        public int StickFlick(Hand h, int axis)
        {
            Vector2 s = Stick(h);
            int dir = 0;
            if (s.magnitude > 0.7f)
                dir = Mathf.Abs(s.x) > Mathf.Abs(s.y) ? (s.x > 0 ? 1 : 2) : (s.y > 0 ? 3 : 4);
            else if (s.magnitude > 0.3f) dir = lastStickDir[(int)h]; // hysteresis
            int prev = lastStickDir[(int)h];
            if (Time.frameCount != lastFlickFrame[(int)h]) { lastStickDir[(int)h] = dir; lastFlickFrame[(int)h] = Time.frameCount; prevDir[(int)h] = prev; }
            int p = prevDir[(int)h];
            int cur = lastStickDir[(int)h];
            if (cur == p || cur == 0) return 0;
            if (axis == 0) return cur == 1 ? 1 : cur == 2 ? -1 : 0;
            return cur == 3 ? 1 : cur == 4 ? -1 : 0;
        }
        readonly int[] lastFlickFrame = new int[2];
        readonly int[] prevDir = new int[2];
    }
}
