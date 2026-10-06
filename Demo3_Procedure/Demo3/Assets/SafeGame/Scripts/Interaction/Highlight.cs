using TMPro;
using UnityEngine;

/// <summary>
/// Tints an object's renderers to show it can be used.
/// Hover (a hand is close enough to use it) tints it blue. Hint (the HINT button points at it) pulses it yellow.
/// The tint is applied with a MaterialPropertyBlock, so the shared material assets are never changed.
/// </summary>
public class Highlight : MonoBehaviour
{
    public static readonly Color HoverColor = new Color(0.3f, 0.85f, 1f);
    public static readonly Color HintColor = new Color(1f, 0.85f, 0.1f);

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Renderer[] renderers;
    Color[] baseColors;
    MaterialPropertyBlock block;

    int hoverCount;   // how many hands are hovering (both hands can hover the same object)
    bool hinted;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        CollectRenderers();
    }

    void Update()
    {
        // Only the hint tint animates (it pulses), so only it needs updating every frame.
        if (hinted && hoverCount == 0)
            Apply();
    }

    public void SetHovered(bool hovered)
    {
        hoverCount = Mathf.Max(0, hoverCount + (hovered ? 1 : -1));
        Apply();
    }

    public void SetHinted(bool isHinted)
    {
        hinted = isHinted;
        Apply();
    }

    /// <summary>Changes the color the tint starts from (used by the Simon buttons to light up).</summary>
    public void SetBaseColor(Color color)
    {
        for (int i = 0; i < baseColors.Length; i++)
            baseColors[i] = color;
        Apply();
    }

    void Apply()
    {
        Color tint = Color.white;
        float amount = 0f;

        if (hoverCount > 0)
        {
            tint = HoverColor;
            amount = 0.55f;
        }
        else if (hinted)
        {
            tint = HintColor;
            amount = 0.4f + 0.3f * Mathf.Sin(Time.time * 5f);
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            block.SetColor(BaseColorId, Color.Lerp(baseColors[i], tint, amount));
            renderers[i].SetPropertyBlock(block);
        }
    }

    // Uses every renderer below this object except text and anything that has its own Highlight.
    void CollectRenderers()
    {
        var found = new System.Collections.Generic.List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponent<TMP_Text>() != null)
                continue;
            if (r.GetComponentInParent<Highlight>(true) != this)
                continue;
            found.Add(r);
        }

        renderers = found.ToArray();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            baseColors[i] = renderers[i].sharedMaterial.GetColor(BaseColorId);
    }
}
