using System;
using TMPro;
using UnityEngine;

/// <summary>A rounded button with a label. Lighter while the laser points at it, gold while "selected".</summary>
public class MenuButton : MenuControl
{
    static readonly Color Normal = new Color(0.22f, 0.3f, 0.2f, 0.95f);
    static readonly Color Hover = new Color(0.36f, 0.48f, 0.3f, 1f);
    static readonly Color SelectedColor = new Color(0.85f, 0.62f, 0.18f, 1f);

    public Action Clicked;
    public TextMeshPro Label { get; private set; }

    Material background;
    bool selected;

    public static MenuButton Create(string text, Transform parent, Vector3 position, Vector2 size, Action clicked)
    {
        Transform root = Shapes.Group(text + " Button", parent, position);
        var button = root.gameObject.AddComponent<MenuButton>();
        button.Clicked = clicked;
        button.background = Palette.Transparent(Normal, Icons.SquarePanel, true, 4011);
        Shapes.Quad("Background", root, Vector3.zero, size, button.background);
        button.Label = Labels.Create("Label", root, new Vector3(0f, 0f, -0.002f), text, 0.28f, size.x, Color.white, TextAlignmentOptions.Center, 4012);
        button.AddHitBox(size);
        return button;
    }

    public bool Selected
    {
        get => selected;
        set { selected = value; Refresh(); }
    }

    public override void SetHovered(bool isHovered)
    {
        base.SetHovered(isHovered);
        Refresh();
    }

    public override void Press(Vector3 point)
    {
        Sounds.Play(Sounds.Click, point, 0.6f);
        Clicked?.Invoke();
    }

    void Refresh()
    {
        background.color = selected ? SelectedColor : hovered ? Hover : Normal;
    }
}
