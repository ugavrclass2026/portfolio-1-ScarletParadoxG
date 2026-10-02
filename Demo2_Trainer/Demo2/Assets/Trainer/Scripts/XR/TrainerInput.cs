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
        public Vector2 Stick(Hand h) => sticks != null ? sticks[(int)h].ReadValue<Vector2>() : Vector2.zero;

        public void Haptic(Hand h, float amplitude, float duration)
        {
            if (haptics == null) return;
            var a = haptics[(int)h];
            if (a == null || a.controls.Count == 0) return;
            OpenXRInput.SendHapticImpulse(a, Mathf.Clamp01(amplitude), duration);
        }

        // Thumbstick used as a 4-way menu: StickFlick returns +1/-1 once, on the frame the stick is
        // pushed past 70% along an axis. It must return to near the centre before it can step again.
        readonly Vector2Int[] stickHeld = new Vector2Int[2];
        readonly Vector2Int[] stickStep = new Vector2Int[2];
        readonly int[] stickFrame = new int[2];

        /// <summary>+1 / -1 on the frame the stick is flicked along the axis (0 = left/right, 1 = up/down), else 0.</summary>
        public int StickFlick(Hand h, int axis)
        {
            int i = (int)h;
            if (stickFrame[i] != Time.frameCount)            // update once per frame for both axes
            {
                stickFrame[i] = Time.frameCount;
                Vector2 s = Stick(h);
                var dir = Vector2Int.zero;
                if (Mathf.Abs(s.x) > 0.7f && Mathf.Abs(s.x) > Mathf.Abs(s.y)) dir.x = s.x > 0f ? 1 : -1;
                else if (Mathf.Abs(s.y) > 0.7f) dir.y = s.y > 0f ? 1 : -1;
                stickStep[i] = dir != Vector2Int.zero && dir != stickHeld[i] ? dir : Vector2Int.zero;
                if (dir != Vector2Int.zero || s.magnitude < 0.3f) stickHeld[i] = dir;
            }
            return axis == 0 ? stickStep[i].x : stickStep[i].y;
        }
    }
}
