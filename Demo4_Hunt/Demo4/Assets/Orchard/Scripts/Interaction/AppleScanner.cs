using UnityEngine;

/// <summary>
/// While the apple scanner is in the inventory it beeps when an apple is within range,
/// faster the closer the apple is: about once a second at the edge of range, about 7 times a second right next to it.
/// (The apple radar needs no script of its own: the HUD shows Apple.NearestDistance while it is held.)
/// </summary>
public class AppleScanner : MonoBehaviour
{
    const float Range = 12f;          // meters
    const float SlowestGap = 1.1f;    // seconds between beeps at the edge of range
    const float FastestGap = 0.14f;   // seconds between beeps right next to an apple

    float nextBeepTime;

    void Update()
    {
        if (Inventory.Instance.Held != ItemType.AppleScanner)
            return;

        Vector3 head = PlayerRig.Instance.head.position;
        float distance = Apple.NearestDistance(head);
        if (distance > Range)
            return;

        float gap = Mathf.Lerp(FastestGap, SlowestGap, distance / Range);
        // If the player walked closer, the next beep may come sooner than planned.
        nextBeepTime = Mathf.Min(nextBeepTime, Time.time + gap);
        if (Time.time < nextBeepTime)
            return;

        nextBeepTime = Time.time + gap;
        Sounds.Play(Sounds.ScannerBeep, head + Vector3.down * 0.4f, 0.7f);
        Hud.Instance.PulseItem();
    }
}
