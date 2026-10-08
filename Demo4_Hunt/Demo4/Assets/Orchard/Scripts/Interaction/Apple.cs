using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A real apple. Reach for it (it glows) and press grip to collect it.
/// The radar and scanner read Apple.Remaining to find the nearest one.
/// </summary>
public class Apple : Interactable
{
    /// <summary>Every apple not collected yet.</summary>
    public static readonly List<Apple> Remaining = new List<Apple>();

    bool collected;

    public override bool CanUse => !collected;

    /// <summary>Builds an apple whose bottom rests at "position".</summary>
    public static Apple Create(Transform parent, Vector3 position)
    {
        Transform model = Props.AppleModel(parent, position);
        model.name = "Apple";
        return model.gameObject.AddComponent<Apple>();
    }

    protected override void Awake()
    {
        base.Awake();
        AddReachZone(0.1f, new Vector3(0f, 0.045f, 0f));
    }

    /// <summary>Straight-line distance from "position" to the closest apple not yet collected (infinity if none are left).</summary>
    public static float NearestDistance(Vector3 position)
    {
        float nearest = float.PositiveInfinity;
        foreach (Apple apple in Remaining)
            nearest = Mathf.Min(nearest, Vector3.Distance(position, apple.transform.position));
        return nearest;
    }

    void OnEnable() => Remaining.Add(this);
    void OnDisable() => Remaining.Remove(this);

    public override void Use(HandController hand)
    {
        collected = true;
        Remaining.Remove(this);
        Sounds.Play(Sounds.AppleCollected, transform.position);
        GameManager.Instance.AppleCollected();
        StartCoroutine(PopAway());
    }

    // A quick swell and shrink, then the apple is gone.
    IEnumerator PopAway()
    {
        Vector3 startScale = transform.localScale;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            float size = t < 0.08f ? 1f + t * 3f : Mathf.Lerp(1.24f, 0f, (t - 0.08f) / 0.17f);
            transform.localScale = startScale * size;
            yield return null;
        }
        Destroy(gameObject);
    }
}
