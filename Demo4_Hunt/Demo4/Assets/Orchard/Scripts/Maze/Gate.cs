using UnityEngine;

/// <summary>
/// A double gate across a path, silver or gold. Using its keyhole:
/// - with the matching key in the inventory, it unlocks and both halves swing open (away from you) and stay open;
/// - without it, the gate rattles and the HUD says which key is needed.
/// While closed, one invisible wall fills the gateway from the ground up to 20 m (as high as the hedge colliders),
/// so neither the player nor the teleport ball can get past it, not even over the top.
/// </summary>
public class Gate : MonoBehaviour
{
    const float Height = 1.9f;
    const float PanelWidth = 0.95f;
    const float OpenAngle = 75f;      // stops short of the hedges on both sides
    const float RattleSeconds = 0.45f;
    const float BlockerHeight = 20f;

    public GateKind Kind { get; private set; }
    public bool IsOpen { get; private set; }

    Transform leftPanel, rightPanel;   // each rotates around its hinge post
    GameObject blocker;                // the invisible wall, removed when the gate opens
    float leftAngle, rightAngle;       // current swing of each half
    float leftTarget, rightTarget;     // where each half is swinging to
    float rattleEndTime;

    /// <summary>Builds a gate in the two cells of "spot".</summary>
    public static Gate Create(GateSpot spot, Transform parent)
    {
        Vector3 first = MazeLayout.CellCenter(spot.First);
        Vector3 second = MazeLayout.CellCenter(spot.Second);

        var go = new GameObject(spot.Kind + " Gate");
        go.transform.SetParent(parent, false);
        go.transform.position = (first + second) / 2f;
        // The gate object faces along the path, so its local x runs across the path.
        go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(second - first, Vector3.up).normalized, Vector3.up);

        var gate = go.AddComponent<Gate>();
        gate.Kind = spot.Kind;
        gate.Build();
        return gate;
    }

    void Build()
    {
        Material metal = Kind == GateKind.Silver ? Palette.Silver : Palette.Gold;

        // Posts, half buried in the hedges on both sides.
        foreach (float side in new[] { -1f, 1f })
        {
            Shapes.Box("Post", transform, new Vector3(side * 1.02f, 1.05f, 0f), new Vector3(0.12f, 2.1f, 0.12f), Palette.Iron);
            Shapes.Sphere("Post Cap", transform, new Vector3(side * 1.02f, 2.15f, 0f), Vector3.one * 0.14f, metal);
        }

        leftPanel = BuildPanel("Left Half", -0.97f, 1f, metal);
        rightPanel = BuildPanel("Right Half", 0.97f, -1f, metal);

        // The lock sits on the right half where the two halves meet, and moves with it.
        Transform lockBox = Shapes.Group("Lock", rightPanel, new Vector3(-0.9f, 1.05f, 0f));
        Shapes.Box("Case", lockBox, Vector3.zero, new Vector3(0.14f, 0.18f, 0.1f), Palette.Iron);
        Material hole = Palette.Unlit(new Color(0.05f, 0.04f, 0.03f));
        foreach (float face in new[] { -1f, 1f })
        {
            Shapes.Box("Plate", lockBox, new Vector3(0f, 0f, face * 0.052f), new Vector3(0.11f, 0.14f, 0.005f), metal);
            Shapes.Box("Keyhole", lockBox, new Vector3(0f, -0.01f, face * 0.056f), new Vector3(0.02f, 0.06f, 0.003f), hole);
        }
        var keyhole = lockBox.gameObject.AddComponent<Keyhole>();
        keyhole.Gate = this;

        // The invisible wall across the whole gateway, on the Solid layer like the hedges.
        blocker = new GameObject("Blocker");
        blocker.transform.SetParent(transform, false);
        blocker.layer = Layers.Solid;
        var box = blocker.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, BlockerHeight / 2f, 0f);
        box.size = new Vector3(2f, BlockerHeight, 0.1f);
    }

    // One half of the gate: a frame with upright bars, hinged at "hingeX". "toward" is the direction to the middle.
    Transform BuildPanel(string name, float hingeX, float toward, Material metal)
    {
        Transform hinge = Shapes.Group(name, transform, new Vector3(hingeX, 0f, 0f));

        Shapes.Box("Bottom Rail", hinge, new Vector3(toward * PanelWidth / 2f, 0.12f, 0f), new Vector3(PanelWidth, 0.05f, 0.05f), metal);
        Shapes.Box("Top Rail", hinge, new Vector3(toward * PanelWidth / 2f, Height - 0.15f, 0f), new Vector3(PanelWidth, 0.05f, 0.05f), metal);
        Shapes.Box("Hinge Stile", hinge, new Vector3(toward * 0.03f, Height / 2f, 0f), new Vector3(0.05f, Height, 0.05f), metal);
        Shapes.Box("End Stile", hinge, new Vector3(toward * (PanelWidth - 0.03f), Height / 2f, 0f), new Vector3(0.05f, Height, 0.05f), metal);
        for (int i = 1; i <= 6; i++)
        {
            float x = toward * PanelWidth * i / 7f;
            Shapes.Box("Bar", hinge, new Vector3(x, Height / 2f, 0f), new Vector3(0.025f, Height - 0.1f, 0.025f), metal);
            Shapes.Sphere("Finial", hinge, new Vector3(x, Height, 0f), Vector3.one * 0.06f, metal);
        }
        return hinge;
    }

    void Update()
    {
        // Ease each half toward its target angle.
        float ease = 1f - Mathf.Exp(-3f * Time.deltaTime);
        leftAngle = Mathf.Lerp(leftAngle, leftTarget, ease);
        rightAngle = Mathf.Lerp(rightAngle, rightTarget, ease);

        // A short, fading shake while rattling.
        float shake = 0f;
        float rattleLeft = rattleEndTime - Time.time;
        if (rattleLeft > 0f)
            shake = Mathf.Sin(Time.time * 70f) * 4f * (rattleLeft / RattleSeconds);

        leftPanel.localRotation = Quaternion.Euler(0f, leftAngle + shake, 0f);
        rightPanel.localRotation = Quaternion.Euler(0f, rightAngle - shake, 0f);
    }

    /// <summary>Called by the keyhole. "handPosition" decides which way the gate swings (away from the player).</summary>
    public void TryUnlock(ItemType heldItem, Vector3 handPosition)
    {
        if (IsOpen)
            return;

        ItemType needed = Kind == GateKind.Silver ? ItemType.SilverKey : ItemType.GoldKey;
        if (heldItem != needed)
        {
            rattleEndTime = Time.time + RattleSeconds;
            Sounds.Play(Sounds.GateRattle, transform.position + Vector3.up);
            Hud.Instance.ShowMessage("Locked\n<size=70%>This gate needs the " + ItemPickup.Name(needed).ToLower(), 2.5f);
            return;
        }

        IsOpen = true;
        blocker.SetActive(false);

        // Which side is the player on? Swing the halves to the other side.
        // Turning the left half by a positive angle about y moves its free end toward -forward (the right half mirrors it).
        bool playerInFront = Vector3.Dot(handPosition - transform.position, transform.forward) > 0f;
        float direction = playerInFront ? 1f : -1f;
        leftTarget = OpenAngle * direction;
        rightTarget = -OpenAngle * direction;

        Sounds.Play(Sounds.GateUnlock, transform.position + Vector3.up);
        Sounds.Play(Sounds.GateCreak, transform.position + Vector3.up, 0.7f);
        Hud.Instance.ShowMessage("Unlocked!", 1.5f);
    }
}
