using UnityEngine;

/// <summary>
/// While the settings menu is open, the right controller shows a laser.
/// Point at a button or slider and press the right trigger to use it.
/// </summary>
public class LaserPointer : MonoBehaviour
{
    const float MaxLength = 3f;

    PlayerRig rig;
    LineRenderer line;
    GameObject dot;
    MenuControl hovered, dragging;

    void Awake()
    {
        rig = GetComponent<PlayerRig>();

        var go = new GameObject("Laser");
        go.transform.SetParent(transform, false);
        line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = Palette.Transparent(new Color(1f, 0.85f, 0.4f, 0.7f), null, true, 4013);
        line.startWidth = 0.004f;
        line.endWidth = 0.002f;
        line.positionCount = 2;
        line.useWorldSpace = true;

        dot = Shapes.Sphere("Laser Dot", go.transform, Vector3.zero, Vector3.one * 0.012f, Palette.Transparent(new Color(1f, 0.9f, 0.5f), null, true, 4013));
        go.SetActive(false);
    }

    void Update()
    {
        bool show = SettingsMenu.IsOpen;
        line.gameObject.SetActive(show);
        if (!show)
        {
            SetHovered(null);
            dragging = null;
            return;
        }

        GetAim(out Vector3 origin, out Vector3 direction);
        Vector3 end = origin + direction * MaxLength;
        MenuControl target = null;

        if (Physics.Raycast(origin, direction, out RaycastHit hit, MaxLength, 1 << Layers.Menu, QueryTriggerInteraction.Collide))
        {
            end = hit.point;
            target = hit.collider.GetComponent<MenuControl>();
        }

        line.SetPosition(0, origin);
        line.SetPosition(1, end);
        dot.transform.position = end;
        dot.SetActive(target != null);
        SetHovered(target);

        if (Controls.RightTrigger.WasPressedThisFrame() && target != null)
        {
            dragging = target;
            target.Press(end);
            rig.rightHand.Vibrate(0.3f, 0.03f);
        }
        else if (Controls.RightTrigger.IsPressed() && dragging != null && target == dragging)
        {
            dragging.Drag(end);
        }

        if (Controls.RightTrigger.WasReleasedThisFrame())
            dragging = null;
    }

    // The controller's aim pose points where the player expects a laser to go. If the headset does not
    // report one (for example in the editor), the hand's own forward direction is used instead.
    void GetAim(out Vector3 origin, out Vector3 direction)
    {
        Quaternion aim = Controls.RightAimRotation.ReadValue<Quaternion>();
        bool hasAim = aim.x != 0f || aim.y != 0f || aim.z != 0f || aim.w != 0f; // all zero = no value reported
        if (hasAim)
        {
            origin = rig.cameraOffset.TransformPoint(Controls.RightAimPosition.ReadValue<Vector3>());
            direction = rig.cameraOffset.rotation * aim * Vector3.forward;
        }
        else
        {
            origin = rig.rightHand.transform.position;
            direction = rig.rightHand.transform.forward;
        }
    }

    void SetHovered(MenuControl control)
    {
        if (control == hovered)
            return;
        if (hovered != null)
            hovered.SetHovered(false);
        hovered = control;
        if (hovered != null)
        {
            hovered.SetHovered(true);
            rig.rightHand.Vibrate(0.1f, 0.02f);
        }
    }
}
