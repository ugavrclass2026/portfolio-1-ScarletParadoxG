using UnityEngine;

/// <summary>The prize. Shows one candy for every hint the player has not used. The candies can be picked up.</summary>
public class CandyBowl : MonoBehaviour
{
    public GameObject[] candies;

    void Start()
    {
        foreach (GameObject candy in candies)
            candy.GetComponent<Grabbable>().Grabbed += OnCandyGrabbed;
    }

    public void ShowCandies(int count)
    {
        for (int i = 0; i < candies.Length; i++)
            candies[i].SetActive(i < count);
    }

    void OnCandyGrabbed(Grabbable candy)
    {
        Sounds.Play(Sounds.Pop, candy.transform.position, 0.6f);
    }
}
