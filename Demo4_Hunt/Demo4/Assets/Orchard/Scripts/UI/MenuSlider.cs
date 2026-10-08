using System;
using UnityEngine;

/// <summary>
/// A horizontal slider. Point at it, hold the trigger and move the laser left or right.
/// The value snaps to steps (for example 15 degree steps for snap turning).
/// </summary>
public class MenuSlider : MenuControl
{
    const float TrackLength = 0.3f;

    public Action<float> Changed;

    float min, max, step, value;
    Transform knob;
    Material knobMaterial;

    public static MenuSlider Create(string name, Transform parent, Vector3 position, float min, float max, float step, float value, Action<float> changed)
    {
        Transform root = Shapes.Group(name + " Slider", parent, position);
        var slider = root.gameObject.AddComponent<MenuSlider>();
        slider.min = min;
        slider.max = max;
        slider.step = step;
        slider.Changed = changed;

        Shapes.Quad("Track", root, Vector3.zero, new Vector2(TrackLength, 0.012f), Palette.Transparent(new Color(0.5f, 0.55f, 0.45f), null, true, 4011));
        slider.knobMaterial = Palette.Transparent(new Color(0.95f, 0.75f, 0.3f), Icons.SquarePanel, true, 4012);
        slider.knob = Shapes.Quad("Knob", root, new Vector3(0f, 0f, -0.002f), new Vector2(0.035f, 0.05f), slider.knobMaterial).transform;
        slider.AddHitBox(new Vector2(TrackLength + 0.06f, 0.07f));
        slider.SetValue(value, false);
        return slider;
    }

    public override void SetHovered(bool isHovered)
    {
        base.SetHovered(isHovered);
        knob.localScale = new Vector3(0.035f, 0.05f, 1f) * (isHovered ? 1.25f : 1f);
    }

    public override void Press(Vector3 point) => Drag(point);

    public override void Drag(Vector3 point)
    {
        // Where along the track is the laser? 0 at the left end, 1 at the right end.
        float x = transform.InverseTransformPoint(point).x;
        float t = Mathf.Clamp01(x / TrackLength + 0.5f);
        SetValue(Mathf.Lerp(min, max, t), true);
    }

    void SetValue(float newValue, bool notify)
    {
        newValue = Mathf.Clamp(Mathf.Round((newValue - min) / step) * step + min, min, max);
        bool changed = !Mathf.Approximately(newValue, value);
        value = newValue;
        knob.localPosition = new Vector3((Mathf.InverseLerp(min, max, value) - 0.5f) * TrackLength, 0f, -0.002f);

        if (changed && notify)
        {
            Sounds.Play(Sounds.Click, transform.position, 0.3f);
            Changed?.Invoke(value);
        }
    }
}
