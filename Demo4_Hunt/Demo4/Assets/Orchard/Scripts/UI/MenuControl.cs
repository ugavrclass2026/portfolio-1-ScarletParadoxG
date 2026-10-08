using UnityEngine;

/// <summary>
/// Something in the settings menu the laser can point at: a button or a slider.
/// The laser calls these as the player aims and presses the right trigger.
/// </summary>
public abstract class MenuControl : MonoBehaviour
{
    protected bool hovered;

    public virtual void SetHovered(bool isHovered)
    {
        hovered = isHovered;
    }

    /// <summary>Trigger pressed while pointing at this control. "point" is where the laser hits it.</summary>
    public abstract void Press(Vector3 point);

    /// <summary>Trigger still held after pressing this control (sliders follow the laser).</summary>
    public virtual void Drag(Vector3 point) { }

    /// <summary>Adds the box the laser hits, on the Menu layer.</summary>
    protected void AddHitBox(Vector2 size)
    {
        gameObject.layer = Layers.Menu;
        var box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(size.x, size.y, 0.02f);
    }
}
