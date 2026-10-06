using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A button pressed with the trigger while a hand is close to it.
/// The cap sinks into the panel and comes back up, so the player can see the press happened.
/// The button's local +Z axis points into the panel.
/// </summary>
public class PushButton : Interactable
{
    [Tooltip("The part of the button that moves when pressed.")]
    public Transform cap;
    public float pressDepth = 0.008f;
    public float pressDuration = 0.15f;

    [Tooltip("Runs every time the button is pressed.")]
    public UnityEvent onPressed = new UnityEvent();

    Vector3 capRestPosition;
    Coroutine pressAnimation;

    void Start()
    {
        capRestPosition = cap.localPosition;
    }

    public void Press()
    {
        onPressed.Invoke();

        if (pressAnimation != null)
            StopCoroutine(pressAnimation);
        pressAnimation = StartCoroutine(AnimatePress());
    }

    IEnumerator AnimatePress()
    {
        Vector3 pressedPosition = capRestPosition + Vector3.forward * pressDepth;

        // Go down during the first half, come back up during the second half.
        for (float t = 0f; t < 1f; t += Time.deltaTime / pressDuration)
        {
            float depth = 1f - Mathf.Abs(t * 2f - 1f);
            cap.localPosition = Vector3.Lerp(capRestPosition, pressedPosition, depth);
            yield return null;
        }

        cap.localPosition = capRestPosition;
    }
}
