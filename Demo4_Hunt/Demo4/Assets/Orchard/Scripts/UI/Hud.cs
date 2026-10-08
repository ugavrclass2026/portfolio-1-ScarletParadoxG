using TMPro;
using UnityEngine;

/// <summary>
/// The heads-up display near the top of the view:
///   [ timer ]  [ 5 apples, grey until found ]  [ item box ]
/// with lines underneath for the apple radar, short messages and the restart bar,
/// and a victory panel in the middle of the view at the end.
///
/// It floats 1.3 m in front of the eyes and follows the head smoothly (a slight lag feels calmer than being
/// glued to the face). Everything draws on top of the world, so hedges never cut through it.
/// </summary>
public class Hud : MonoBehaviour
{
    public static Hud Instance { get; private set; }

    const float Distance = 1.3f;
    const float RaiseAbove = 0.3f;   // how far above the middle of the view the bar sits (about 13 degrees)
    const float FollowSpeed = 6f;

    TextMeshPro timerText, infoText, messageText, winText;
    Renderer[] appleIcons;
    Renderer itemIcon;
    GameObject messagePanel, resetPanel, winPanel;
    Transform resetFill;
    float messageEndTime;
    float itemPulse;
    int shownApples = -1;

    Transform Head => PlayerRig.Instance.head;

    void Awake()
    {
        Instance = this;
        Build();
    }

    void Start()
    {
        Inventory.Instance.Changed += UpdateItemIcon;
        UpdateItemIcon();
        SnapInFront();
        ShowMessage("Find the 5 real apples!\n<size=70%>The timer starts when you leave the clearing", 6f);
    }

    void OnDestroy()
    {
        if (Inventory.Instance != null)
            Inventory.Instance.Changed -= UpdateItemIcon;
    }

    void LateUpdate()
    {
        FollowHead(1f - Mathf.Exp(-FollowSpeed * Time.deltaTime));

        GameManager game = GameManager.Instance;
        timerText.text = GameManager.FormatTime(game.ElapsedSeconds);
        timerText.color = game.HasWon ? new Color(1f, 0.85f, 0.3f) : Color.white;

        if (game.ApplesCollected != shownApples)
        {
            shownApples = game.ApplesCollected;
            for (int i = 0; i < appleIcons.Length; i++)
                appleIcons[i].sharedMaterial = i < shownApples ? fullAppleMaterial : emptyAppleMaterial;
        }

        // The radar adds a distance readout.
        if (Inventory.Instance.Held == ItemType.AppleRadar)
        {
            float distance = Apple.NearestDistance(Head.position);
            infoText.text = float.IsInfinity(distance) ? "Radar: no apples left" : $"Radar: nearest apple {distance:0} m";
        }
        else
        {
            infoText.text = "";
        }

        messagePanel.SetActive(Time.time < messageEndTime);

        // The item icon swells briefly when the scanner beeps.
        itemPulse = Mathf.MoveTowards(itemPulse, 0f, Time.deltaTime * 5f);
        itemIcon.transform.localScale = Vector3.one * 0.085f * (1f + itemPulse * 0.35f);
    }

    // ---------------------------------------------------------------- called by other scripts

    public void ShowMessage(string text, float seconds)
    {
        messageText.text = text;
        messageEndTime = Time.time + seconds;
        messagePanel.SetActive(true);
    }

    /// <summary>0 hides the restart bar; anything above shows it filled that far.</summary>
    public void SetResetProgress(float progress)
    {
        resetPanel.SetActive(progress > 0f);
        // The fill grows from the left end of a 0.4 m long bar.
        resetFill.localScale = new Vector3(Mathf.Max(0.001f, progress) * 0.4f, 0.018f, 1f);
        resetFill.localPosition = new Vector3(-0.2f + progress * 0.2f, -0.022f, -0.001f);
    }

    public void ShowWin(float seconds, float best, bool newRecord)
    {
        string record = newRecord ? "<color=#ffd34d>New best time!</color>" : "Best time  " + GameManager.FormatTime(best);
        winText.text = "<size=140%>You found all 5 apples!</size>\n\n" +
                       "Your time  <color=#ffd34d>" + GameManager.FormatTime(seconds) + "</color>\n" + record +
                       "\n\n<size=80%>Hold Y to play again</size>";
        winPanel.SetActive(true);
    }

    /// <summary>Makes the item icon swell once (the scanner calls this on every beep).</summary>
    public void PulseItem()
    {
        itemPulse = 1f;
    }

    /// <summary>Jumps straight to the spot in front of the eyes (no smooth follow).</summary>
    public void SnapInFront()
    {
        FollowHead(1f);
    }

    // ---------------------------------------------------------------- following and building

    // Moves part of the way ("amount" 0..1) toward the spot in front of the eyes. Head roll is ignored so the HUD stays level.
    void FollowHead(float amount)
    {
        Quaternion look = Quaternion.LookRotation(Head.forward, Vector3.up);
        Vector3 target = Head.position + look * new Vector3(0f, RaiseAbove, Distance);
        transform.position = Vector3.Lerp(transform.position, target, amount);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, amount);
    }

    void UpdateItemIcon()
    {
        Texture2D icon = Icons.ForItem(Inventory.Instance.Held);
        itemIcon.gameObject.SetActive(icon != null);
        if (icon != null)
        {
            if (!itemMaterials.ContainsKey(icon))
                itemMaterials[icon] = Palette.Transparent(Color.white, icon, true, 4002);
            itemIcon.sharedMaterial = itemMaterials[icon];
        }
    }

    static Material fullAppleMaterial, emptyAppleMaterial;
    static readonly System.Collections.Generic.Dictionary<Texture2D, Material> itemMaterials = new System.Collections.Generic.Dictionary<Texture2D, Material>();

    void Build()
    {
        fullAppleMaterial ??= Palette.Transparent(Color.white, Icons.AppleFull, true, 4001);
        emptyAppleMaterial ??= Palette.Transparent(Color.white, Icons.AppleEmpty, true, 4001);
        Material panel = Palette.Transparent(new Color(0.07f, 0.1f, 0.06f, 0.82f), Icons.Panel, true, 4000);
        Material box = Palette.Transparent(new Color(0.2f, 0.25f, 0.18f, 0.9f), Icons.SquarePanel, true, 4001);
        Color soft = new Color(0.85f, 0.9f, 0.8f);

        // Top bar
        Shapes.Quad("Bar", transform, Vector3.zero, new Vector2(0.72f, 0.12f), panel);
        timerText = Labels.Create("Timer", transform, new Vector3(-0.235f, 0f, -0.002f), "00:00", 0.55f, 0.22f, Color.white, TextAlignmentOptions.Center, 4002);

        appleIcons = new Renderer[5];
        for (int i = 0; i < appleIcons.Length; i++)
            appleIcons[i] = Shapes.Quad("Apple " + (i + 1), transform, new Vector3(0.02f + (i - 2) * 0.066f, 0f, -0.001f), new Vector2(0.062f, 0.062f), emptyAppleMaterial).GetComponent<Renderer>();

        Shapes.Quad("Item Box", transform, new Vector3(0.3f, 0f, -0.001f), new Vector2(0.1f, 0.1f), box);
        itemIcon = Shapes.Quad("Item Icon", transform, new Vector3(0.3f, 0f, -0.002f), new Vector2(1f, 1f), box).GetComponent<Renderer>();

        // Lines under the bar
        infoText = Labels.Create("Radar", transform, new Vector3(0f, -0.095f, -0.002f), "", 0.34f, 0.7f, new Color(0.6f, 1f, 0.6f), TextAlignmentOptions.Center, 4002);

        // Each panel is a group holding a background and its text, so the group can be shown or hidden as one.
        messagePanel = Shapes.Group("Message", transform, new Vector3(0f, -0.19f, 0f)).gameObject;
        Shapes.Quad("Background", messagePanel.transform, Vector3.zero, new Vector2(0.66f, 0.11f), panel);
        messageText = Labels.Create("Text", messagePanel.transform, new Vector3(0f, 0f, -0.001f), "", 0.34f, 0.62f, soft, TextAlignmentOptions.Center, 4002);

        resetPanel = Shapes.Group("Restart", transform, new Vector3(0f, -0.31f, 0f)).gameObject;
        Shapes.Quad("Background", resetPanel.transform, Vector3.zero, new Vector2(0.46f, 0.09f), panel);
        Labels.Create("Text", resetPanel.transform, new Vector3(0f, 0.015f, -0.001f), "Restarting...", 0.26f, 0.4f, soft, TextAlignmentOptions.Center, 4002);
        resetFill = Shapes.Quad("Fill", resetPanel.transform, Vector3.zero, Vector2.one, Palette.Transparent(new Color(1f, 0.8f, 0.3f), null, true, 4001)).transform;
        SetResetProgress(0f);

        // Victory panel, in the middle of the view
        winPanel = Shapes.Group("Victory", transform, new Vector3(0f, -RaiseAbove, 0.05f)).gameObject;
        Shapes.Quad("Background", winPanel.transform, Vector3.zero, new Vector2(0.7f, 0.42f), Palette.Transparent(new Color(0.07f, 0.1f, 0.06f, 0.88f), Icons.SquarePanel, true, 4003));
        winText = Labels.Create("Text", winPanel.transform, new Vector3(0f, 0f, -0.001f), "", 0.36f, 0.64f, Color.white, TextAlignmentOptions.Center, 4004);
        winPanel.SetActive(false);
    }
}
