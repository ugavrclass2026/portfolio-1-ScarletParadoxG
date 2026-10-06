using UnityEngine;

/// <summary>
/// Container 3: the wooden crate. Its lid is held on by four screws.
/// When every screw is out the lid can be grabbed. Pulling it away from the crate finishes the stage.
/// </summary>
public class ScrewCrate : MonoBehaviour
{
    public Screw[] screws;
    public PhysicsGrabbable lid;
    [Tooltip("How far (meters) the lid must be moved away for the crate to count as open.")]
    public float lidRemovedDistance = 0.15f;

    Vector3 lidStartPosition;
    bool lidFree;

    void Start()
    {
        lidStartPosition = lid.transform.position;
        lid.enabled = false;
    }

    void Update()
    {
        if (!GameManager.Instance.IsCurrent(GameState.UnscrewCrate))
            return;

        if (!lidFree && AllScrewsOut())
        {
            lidFree = true;
            lid.enabled = true;
        }

        if (lidFree && Vector3.Distance(lid.transform.position, lidStartPosition) > lidRemovedDistance)
            GameManager.Instance.CompleteStage(GameState.UnscrewCrate);
    }

    bool AllScrewsOut()
    {
        foreach (Screw screw in screws)
        {
            // A screw that has fallen out is destroyed, which makes it null.
            if (screw != null && !screw.IsOut)
                return false;
        }
        return true;
    }
}
