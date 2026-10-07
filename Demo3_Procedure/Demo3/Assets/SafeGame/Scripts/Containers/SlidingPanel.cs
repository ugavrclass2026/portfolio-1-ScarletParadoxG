using System.Collections;
using UnityEngine;

/// <summary>
/// A scripted slider constraint: the panel can only move along one straight line (slideOffset),
/// from its closed position to its open position. Used for the stone box's front, which slides down into the floor.
/// </summary>
public class SlidingPanel : MonoBehaviour
{
    [Tooltip("Movement from closed to open, in the parent's space.")]
    public Vector3 slideOffset = new Vector3(0f, -0.4f, 0f);
    public float duration = 2.5f;
    [Tooltip("Hide the panel once it has finished sliding.")]
    public bool hideWhenOpen = true;

    public void SlideOpen()
    {
        StartCoroutine(Slide());
    }

    IEnumerator Slide()
    {
        Vector3 closed = transform.localPosition;
        Vector3 open = closed + slideOffset;
        Sounds.Play(Sounds.Grind, transform.position);

        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            // SmoothStep eases the movement in and out.
            transform.localPosition = Vector3.Lerp(closed, open, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }

        transform.localPosition = open;
        if (hideWhenOpen)
            gameObject.SetActive(false);
    }
}
