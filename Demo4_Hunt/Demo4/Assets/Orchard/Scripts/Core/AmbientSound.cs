using UnityEngine;

/// <summary>
/// The orchard's background sound: a soft wind loop all around, and birds calling from the trees
/// outside the maze every few seconds, each time from a different direction.
/// </summary>
public class AmbientSound : MonoBehaviour
{
    float nextBirdTime;

    void Start()
    {
        var wind = gameObject.AddComponent<AudioSource>();
        wind.clip = Sounds.Wind;
        wind.loop = true;
        wind.volume = 0.18f;
        wind.spatialBlend = 0f; // all around, not from one place
        wind.Play();
        nextBirdTime = Time.time + 2f;
    }

    void Update()
    {
        if (Time.time < nextBirdTime)
            return;

        nextBirdTime = Time.time + Random.Range(3f, 8f);
        Vector3 player = PlayerRig.Instance.head.position;
        Vector3 offset = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(12f, 25f);
        AudioClip bird = Sounds.Birds[Random.Range(0, Sounds.Birds.Length)];
        Sounds.Play(bird, player + offset + Vector3.up * 6f, Random.Range(0.25f, 0.45f), 10f);
    }
}
