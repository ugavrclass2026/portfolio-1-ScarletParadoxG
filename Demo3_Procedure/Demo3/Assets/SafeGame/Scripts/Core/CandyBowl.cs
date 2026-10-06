using UnityEngine;

/// <summary>The prize. Shows one candy for every hint the player has not used.</summary>
public class CandyBowl : MonoBehaviour
{
    public GameObject[] candies;

    public void ShowCandies(int count)
    {
        for (int i = 0; i < candies.Length; i++)
            candies[i].SetActive(i < count);
    }
}
