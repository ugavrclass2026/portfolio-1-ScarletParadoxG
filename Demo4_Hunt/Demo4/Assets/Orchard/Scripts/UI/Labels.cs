using TMPro;
using UnityEngine;

/// <summary>Makes TextMeshPro text in the world: on signs, the HUD and the settings menu.</summary>
public static class Labels
{
    /// <summary>
    /// Creates a text block centered on "position", "width" meters wide.
    /// A fontSize of 0.3 makes capital letters roughly 2 cm tall.
    /// "onTopQueue" above 0 makes it draw over everything (for the HUD and menu), in that drawing order.
    /// </summary>
    public static TextMeshPro Create(string name, Transform parent, Vector3 position, string text, float fontSize, float width,
                                     Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center, int onTopQueue = 0)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;

        var label = go.AddComponent<TextMeshPro>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.rectTransform.sizeDelta = new Vector2(width, fontSize * 2f);
        label.overflowMode = TextOverflowModes.Overflow;

        if (onTopQueue > 0)
            label.fontSharedMaterial = Palette.TextOnTop(onTopQueue);
        return label;
    }
}
