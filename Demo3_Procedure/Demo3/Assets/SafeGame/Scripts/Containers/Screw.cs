using UnityEngine;

/// <summary>
/// One screw in the crate lid. A scripted screw constraint: every degree it is turned also backs it out
/// a little along its axis. Once it has turned far enough it falls out and disappears.
/// The screw's local +Z axis points into the wood.
/// </summary>
public class Screw : MonoBehaviour
{
    [Tooltip("Total degrees of turning (either direction) needed to remove the screw.")]
    public float degreesToRemove = 720f;
    [Tooltip("How far the screw backs out of the wood over the whole unscrewing.")]
    public float backOutDistance = 0.012f;

    public bool IsOut { get; private set; }

    /// <summary>Direction the screw points into the wood. Spinning around this axis does not change it.</summary>
    public Vector3 Axis => transform.forward;

    float degreesTurned;
    Vector3 startLocalPosition;
    Quaternion startLocalRotation;

    void Awake()
    {
        startLocalPosition = transform.localPosition;
        startLocalRotation = transform.localRotation;
    }

    /// <summary>Turns the screw. Both directions count toward removing it.</summary>
    public void Turn(float degrees)
    {
        if (IsOut)
            return;

        degreesTurned += Mathf.Abs(degrees);
        float progress = Mathf.Clamp01(degreesTurned / degreesToRemove);

        // Spin around the axis and move back out of the hole, in proportion to the turning.
        transform.localRotation = startLocalRotation * Quaternion.AngleAxis(degreesTurned, Vector3.forward);
        transform.localPosition = startLocalPosition + startLocalRotation * Vector3.back * (backOutDistance * progress);

        if (progress >= 1f)
            FallOut();
    }

    void FallOut()
    {
        IsOut = true;

        // Leave the lid and let gravity take it, then remove it after a moment.
        transform.SetParent(null, true);
        Rigidbody body = gameObject.AddComponent<Rigidbody>();
        body.mass = 0.02f;
        body.linearVelocity = -Axis * 0.3f;
        Destroy(gameObject, 1.2f);
    }
}
