using TMPro;
using UnityEngine;

/// <summary>
/// The settings panel, opened and closed with X. It appears in front of the player and stays put in the world
/// (a panel that follows the head is harder to aim at). While it is open the player cannot move or pick things up,
/// and the right controller becomes a laser pointer (see LaserPointer).
/// Every change is saved straight away by Settings, so it survives a restart.
/// </summary>
public class SettingsMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public static SettingsMenu Instance { get; private set; }

    /// <summary>
    /// True while the menu is open and for one frame after it closes. Movement, the ball and the hands
    /// wait for this, so the trigger press that clicked "Close" does not also start a teleport ball.
    /// </summary>
    public static bool BlocksInput => IsOpen || Time.frameCount <= closedOnFrame + 1;

    static int closedOnFrame = -10;

    const float Distance = 0.85f;
    const float LabelX = -0.37f;
    const float ControlX = 0.15f;

    MenuButton ballButton, driveButton, fadeButton, vignetteButton, seatedButton;
    TextMeshPro snapValue, speedValue;
    GameObject panel;

    void Awake()
    {
        Instance = this;
        IsOpen = false;
        Build();
        panel.SetActive(false);
    }

    void OnDestroy()
    {
        IsOpen = false;
    }

    public void Toggle()
    {
        if (IsOpen)
            Close();
        else
            Open();
    }

    public void Open()
    {
        // Place the panel in front of the player at about chest height, facing them.
        Transform head = PlayerRig.Instance.head;
        Vector3 forward = PlayerRig.Instance.FlatForward;
        transform.position = head.position + forward * Distance + Vector3.down * 0.15f;
        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);

        Refresh();
        panel.SetActive(true);
        IsOpen = true;
        Sounds.Play(Sounds.MenuOpen, head.position, 0.5f);
    }

    public void Close()
    {
        panel.SetActive(false);
        IsOpen = false;
        closedOnFrame = Time.frameCount;
        Sounds.Play(Sounds.MenuClose, PlayerRig.Instance.head.position, 0.5f);
    }

    // Shows the current value of every setting.
    void Refresh()
    {
        ballButton.Selected = Settings.Travel == TravelMode.Ball;
        driveButton.Selected = Settings.Travel == TravelMode.Drive;
        fadeButton.Label.text = Settings.TeleportFade ? "On" : "Off";
        vignetteButton.Label.text = Settings.DriveVignette ? "On" : "Off";
        seatedButton.Label.text = Settings.SeatedMode ? "On" : "Off";
        fadeButton.Selected = Settings.TeleportFade;
        vignetteButton.Selected = Settings.DriveVignette;
        seatedButton.Selected = Settings.SeatedMode;
        snapValue.text = $"{Settings.SnapTurnDegrees:0}°";
        speedValue.text = $"{Settings.DriveSpeed:0.00} m/s";
    }

    void Build()
    {
        panel = Shapes.Group("Panel", transform, Vector3.zero).gameObject;
        Transform p = panel.transform;
        Color text = new Color(0.92f, 0.95f, 0.88f);
        Color faint = new Color(0.7f, 0.78f, 0.68f);

        Shapes.Quad("Background", p, new Vector3(0f, -0.05f, 0.005f), new Vector2(0.92f, 1.02f), Palette.Transparent(new Color(0.06f, 0.09f, 0.05f, 0.97f), Icons.SquarePanel, true, 4010));
        Labels.Create("Title", p, new Vector3(0f, 0.37f, 0f), "Settings", 0.5f, 0.8f, new Color(1f, 0.85f, 0.4f), TextAlignmentOptions.Center, 4012);

        // Travel mode: two buttons, the active one is gold.
        Row(p, 0.24f, "Travel", text);
        ballButton = MenuButton.Create("Ball throw", p, new Vector3(0.06f, 0.24f, 0f), new Vector2(0.19f, 0.07f), () => SetTravel(TravelMode.Ball));
        driveButton = MenuButton.Create("Drive", p, new Vector3(0.27f, 0.24f, 0f), new Vector2(0.19f, 0.07f), () => SetTravel(TravelMode.Drive));

        // Sliders with their value to the right.
        Row(p, 0.13f, "Snap turn", text);
        MenuSlider.Create("Snap Turn", p, new Vector3(0.08f, 0.13f, 0f), Settings.MinSnapTurn, Settings.MaxSnapTurn, Settings.SnapTurnStep,
            Settings.SnapTurnDegrees, value => { Settings.SnapTurnDegrees = value; Refresh(); });
        snapValue = Labels.Create("Value", p, new Vector3(0.33f, 0.13f, 0f), "", 0.28f, 0.14f, text, TextAlignmentOptions.Left, 4012);

        Row(p, 0.02f, "Drive speed", text);
        MenuSlider.Create("Drive Speed", p, new Vector3(0.08f, 0.02f, 0f), Settings.MinDriveSpeed, Settings.MaxDriveSpeed, Settings.DriveSpeedStep,
            Settings.DriveSpeed, value => { Settings.DriveSpeed = value; Refresh(); });
        speedValue = Labels.Create("Value", p, new Vector3(0.33f, 0.02f, 0f), "", 0.28f, 0.14f, text, TextAlignmentOptions.Left, 4012);

        // On/off switches
        Row(p, -0.09f, "Teleport fade", text);
        fadeButton = MenuButton.Create("On", p, new Vector3(ControlX, -0.09f, 0f), new Vector2(0.14f, 0.07f), () => { Settings.TeleportFade = !Settings.TeleportFade; Refresh(); });
        Row(p, -0.2f, "Drive vignette", text);
        vignetteButton = MenuButton.Create("On", p, new Vector3(ControlX, -0.2f, 0f), new Vector2(0.14f, 0.07f), () => { Settings.DriveVignette = !Settings.DriveVignette; Refresh(); });
        Row(p, -0.31f, "Seated mode", text);
        seatedButton = MenuButton.Create("Off", p, new Vector3(ControlX, -0.31f, 0f), new Vector2(0.14f, 0.07f), () => { Settings.SeatedMode = !Settings.SeatedMode; Refresh(); });

        MenuButton.Create("Recenter view", p, new Vector3(-0.17f, -0.43f, 0f), new Vector2(0.3f, 0.07f), () => PlayerRig.Instance.Recenter());
        MenuButton.Create("Close", p, new Vector3(0.2f, -0.43f, 0f), new Vector2(0.3f, 0.07f), Close);

        Labels.Create("Help", p, new Vector3(0f, -0.52f, 0f), "Point and pull the right trigger.   X closes.   Settings are saved.", 0.2f, 0.85f, faint, TextAlignmentOptions.Center, 4012);
    }

    static void Row(Transform parent, float y, string label, Color color)
    {
        Labels.Create(label, parent, new Vector3(LabelX + 0.12f, y, 0f), label, 0.3f, 0.24f, color, TextAlignmentOptions.Left, 4012);
    }

    void SetTravel(TravelMode mode)
    {
        Settings.Travel = mode;
        Refresh();
    }
}
