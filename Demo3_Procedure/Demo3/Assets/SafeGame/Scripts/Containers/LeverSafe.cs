using System.Collections;
using UnityEngine;

/// <summary>
/// Container 6: the gold safe. Each lever starts pointing straight up on a HingeJoint with a spring,
/// so it swings back up when let go. Pulling both levers all the way down at the same moment (one in each hand)
/// fades the door away to reveal the prize.
/// </summary>
public class LeverSafe : MonoBehaviour
{
    public HingeJoint leftLever;
    public HingeJoint rightLever;
    [Tooltip("Degrees a lever must be pulled to count (0 = pointing up, 180 = pointing down).")]
    public float pulledAngle = 160f;

    public Renderer door;
    public float fadeDuration = 1.5f;

    bool leftWasPulled;
    bool rightWasPulled;

    void Update()
    {
        if (!GameManager.Instance.IsCurrent(GameState.PullLevers))
            return;

        bool leftPulled = IsPulled(leftLever);
        bool rightPulled = IsPulled(rightLever);

        // A clunk each time a lever reaches the pulled position.
        if (leftPulled && !leftWasPulled)
            Sounds.Play(Sounds.Thud, leftLever.transform.position, 0.5f);
        if (rightPulled && !rightWasPulled)
            Sounds.Play(Sounds.Thud, rightLever.transform.position, 0.5f);
        leftWasPulled = leftPulled;
        rightWasPulled = rightPulled;

        if (leftPulled && rightPulled)
        {
            GameManager.Instance.CompleteStage(GameState.PullLevers);
            StartCoroutine(FadeDoor());
        }
    }

    bool IsPulled(HingeJoint lever)
    {
        return lever.angle >= pulledAngle;
    }

    IEnumerator FadeDoor()
    {
        Sounds.Play(Sounds.Chime, door.transform.position);
        Sounds.Play(Sounds.Win, door.transform.position, 0.8f);

        // The door's material is transparent, so lowering its alpha fades it out.
        door.GetComponent<Collider>().enabled = false;
        Material material = door.material; // a copy just for this door
        Color color = material.GetColor("_BaseColor");
        float startAlpha = color.a;

        for (float t = 0f; t < 1f; t += Time.deltaTime / fadeDuration)
        {
            color.a = Mathf.Lerp(startAlpha, 0f, t);
            material.SetColor("_BaseColor", color);
            yield return null;
        }

        door.gameObject.SetActive(false);
    }
}
