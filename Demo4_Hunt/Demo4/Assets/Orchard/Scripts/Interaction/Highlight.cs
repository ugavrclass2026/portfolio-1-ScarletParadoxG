using UnityEngine;

/// <summary>
/// Makes an object glow softly while a hand is close enough to use it.
/// The tint is applied with a MaterialPropertyBlock, so the shared materials are never changed.
/// </summary>
public class Highlight : MonoBehaviour
{
    static readonly Color GlowColor = new Color(1f, 0.95f, 0.6f);
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Renderer[] renderers;
    Color[] baseColors;
    MaterialPropertyBlock block;
    int hoverCount; // both hands can hover the same object

    void Awake()
    {
        block = new MaterialPropertyBlock();
        renderers = GetComponentsInChildren<Renderer>(true);
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material material = renderers[i].sharedMaterial;
            baseColors[i] = material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
        }
    }

    void Update()
    {
        // Pulse gently while hovered so it is obvious even out of the corner of your eye.
        if (hoverCount > 0)
            Apply(0.45f + 0.15f * Mathf.Sin(Time.time * 8f));
    }

    public void SetHovered(bool hovered)
    {
        hoverCount = Mathf.Max(0, hoverCount + (hovered ? 1 : -1));
        if (hoverCount == 0)
            Apply(0f);
    }

    void Apply(float amount)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;
            renderers[i].GetPropertyBlock(block);
            block.SetColor(BaseColorId, Color.Lerp(baseColors[i], GlowColor, amount) * (1f + amount * 0.6f));
            renderers[i].SetPropertyBlock(block);
        }
    }
}
