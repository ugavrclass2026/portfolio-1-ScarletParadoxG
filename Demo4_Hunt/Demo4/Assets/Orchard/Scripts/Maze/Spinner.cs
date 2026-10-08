using UnityEngine;

/// <summary>Turns an object steadily around its forward axis (the windmill's sails).</summary>
public class Spinner : MonoBehaviour
{
    public float degreesPerSecond = 20f;

    void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
