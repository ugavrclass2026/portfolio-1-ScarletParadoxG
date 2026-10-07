using TMPro;
using UnityEngine;

/// <summary>
/// Tints an object's renderers.
/// Hover (a hand is close enough to grab it) tints it blue.
/// Hint (the HINT button points at it) pulses it yellow for a few seconds, then fades out.
/// The tint is applied with a MaterialPropertyBlock, so the shared material assets are never changed.
/// </summary>
public class Highlight : MonoBehaviour
{
    public static readonly Color HoverColor = new Color(0.3f, 0.85f, 1f);
    public static readonly Color HintColor = new Color(1f, 0.85f, 0.1f);

    const float HintFadeOutSeconds = 1f;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Renderer[] renderers;
    Color[] baseColors;
    MaterialPropertyBlock block;

    int hoverCount;        // how many hands are hovering (both hands can hover the same object)
    float hintEndTime;     // the hint highlight shows until this time
    bool hintWasShowing;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        CollectRenderers();
    }

    void Update()
    {
        // The hint tint animates (pulses, then fades), so it is updated every frame while it shows,
        // plus once more after it ends to clear it.
        bool hintShowing = IsHintShowing;
        if (hintShowing || hintWasShowing)
            Apply();
        hintWasShowing = hintShowing;
    }

    bool IsHintShowing => Time.time < hintEndTime;

    public void SetHovered(bool hovered)
    {
        hoverCount = Mathf.Max(0, hoverCount + (hovered ? 1 : -1));
        Apply();
    }

    /// <summary>Pulses yellow for the given number of seconds, fading out at the end.</summary>
    public void ShowHint(float seconds)
    {
        hintEndTime = Time.time + seconds;
        Apply();
    }

    public void HideHint()
    {
        hintEndTime = 0f;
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
        else if (IsHintShowing)
        {
            float pulse = 0.4f + 0.3f * Mathf.Sin(Time.time * 5f);
            float fadeOut = Mathf.Clamp01((hintEndTime - Time.time) / HintFadeOutSeconds);
            tint = HintColor;
            amount = pulse * fadeOut;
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
