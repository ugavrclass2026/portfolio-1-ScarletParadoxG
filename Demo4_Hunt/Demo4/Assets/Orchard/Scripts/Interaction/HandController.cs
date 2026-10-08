using UnityEngine;

/// <summary>
/// One per controller. Its position comes from a TrackedPoseDriver on the same object.
/// - Finds the closest Interactable within reach of the palm and highlights it.
/// - Grip uses it: collects an apple, picks up an item, or tries a gate's keyhole.
/// - Builds a simple glove so the player can see their hand.
/// </summary>
public class HandController : MonoBehaviour
{
    /// <summary>How close (meters) the palm must be to an object to use it.</summary>
    public const float Reach = 0.12f;

    public bool isLeftHand;

    /// <summary>The point in front of the palm used for reaching. The teleport ball also forms here.</summary>
    public Transform Palm { get; private set; }

    Interactable hovered;
    GameObject hoverGlow;
    readonly Collider[] nearby = new Collider[16];

    void Awake()
    {
        BuildGlove();
    }

    void Update()
    {
        // Hands do nothing while the settings menu is open.
        if (SettingsMenu.BlocksInput)
        {
            SetHovered(null);
            return;
        }

        UpdateHovered();

        if (hovered != null && Controls.Grip(isLeftHand).WasPressedThisFrame())
        {
            Interactable used = hovered;
            SetHovered(null);
            Vibrate(0.6f, 0.08f);
            used.Use(this);
        }
    }

    public void Vibrate(float strength, float seconds)
    {
        Controls.Vibrate(isLeftHand, strength, seconds);
    }

    // Looks for Interactable trigger colliders around the palm and keeps the closest usable one.
    void UpdateHovered()
    {
        Vector3 point = Palm.position;
        int count = Physics.OverlapSphereNonAlloc(point, Reach, nearby, 1 << Layers.Interactable, QueryTriggerInteraction.Collide);

        Interactable closest = null;
        float closestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Interactable candidate = nearby[i].GetComponentInParent<Interactable>();
            if (candidate == null || !candidate.CanUse)
                continue;

            float distance = Vector3.Distance(point, nearby[i].bounds.center);
            if (distance < closestDistance)
            {
                closest = candidate;
                closestDistance = distance;
            }
        }
        SetHovered(closest);
    }

    void SetHovered(Interactable newHovered)
    {
        if (newHovered == hovered)
            return;

        if (hovered != null)
            hovered.Highlight.SetHovered(false);

        hovered = newHovered;
        hoverGlow.SetActive(hovered != null);

        if (hovered != null)
        {
            hovered.Highlight.SetHovered(true);
            Vibrate(0.15f, 0.03f);
        }
    }

    void OnDisable()
    {
        SetHovered(null);
    }

    // A rounded glove made of a few low-poly blobs, plus a small glow that shows when something can be used.
    // The controller's forward (+z) points out of the front of the fist; the palm faces the other hand.
    void BuildGlove()
    {
        float inward = isLeftHand ? 1f : -1f;
        Material glove = Palette.Lit(new Color(0.78f, 0.6f, 0.4f), null, 0.25f); // a leather gardening glove
        Material cuff = Palette.Lit(new Color(0.3f, 0.5f, 0.25f), Textures.Hedge, 0.1f);

        Transform model = Shapes.Group("Glove", transform, Vector3.zero);
        Shapes.Blob("Palm", model, new Vector3(0f, 0f, -0.01f), new Vector3(0.075f, 0.09f, 0.1f), glove);
        Shapes.Blob("Fingers", model, new Vector3(inward * 0.015f, -0.01f, 0.045f), new Vector3(0.06f, 0.075f, 0.06f), glove);
        Shapes.Blob("Thumb", model, new Vector3(inward * 0.025f, 0.035f, 0.02f), new Vector3(0.03f, 0.03f, 0.06f), glove);
        Shapes.Cylinder("Cuff", model, new Vector3(0f, 0f, -0.075f), 0.075f, 0.04f, cuff).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        Palm = Shapes.Group("Palm Point", transform, new Vector3(inward * 0.03f, -0.01f, 0.05f));

        hoverGlow = Shapes.Sphere("Hover Glow", Palm, Vector3.zero, Vector3.one * 0.025f, Palette.Unlit(new Color(1f, 0.92f, 0.5f)));
        hoverGlow.SetActive(false);
    }
}
