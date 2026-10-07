using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>One hint: the state it belongs to, what it says, and which parts it highlights.</summary>
[Serializable]
public class Hint
{
    public GameState state;
    [TextArea] public string text;
    public Highlight[] targets;
}

/// <summary>
/// Shows a hint for the current game state when the HINT button is pressed.
/// The text stays on the screen until the step is done. The highlight on the relevant parts fades
/// after a few seconds; pressing HINT again highlights them again.
/// Only the first time a state's hint is shown costs a candy.
/// </summary>
public class HintSystem : MonoBehaviour
{
    public TMP_Text screenText;
    public CandyBowl candyBowl;
    public Hint[] hints;
    [Tooltip("How long the highlight stays on after HINT is pressed.")]
    public float highlightSeconds = 4f;

    [TextArea] public string idleText = "Stuck? Press HINT.\nEach new hint costs one candy.";

    public int HintsUsed { get; private set; }

    // States whose hint has already been paid for. Showing the same hint again is free.
    readonly HashSet<GameState> paidHints = new HashSet<GameState>();
    Hint shownHint;

    void Start()
    {
        GameManager.Instance.StateChanged += OnStateChanged;
        screenText.text = idleText;

        // The bowl starts with one candy per possible hint.
        candyBowl.ShowCandies(hints.Length);
    }

    /// <summary>Called by the HINT button.</summary>
    public void ShowHint()
    {
        GameState state = GameManager.Instance.State;
        Hint hint = FindHint(state);
        if (hint == null)
            return;

        if (!paidHints.Contains(state))
        {
            paidHints.Add(state);
            HintsUsed++;
            candyBowl.ShowCandies(hints.Length - HintsUsed);
        }

        shownHint = hint;
        screenText.text = hint.text;
        foreach (Highlight target in hint.targets)
        {
            // Some targets (the screws) are destroyed during play.
            if (target != null)
                target.ShowHint(highlightSeconds);
        }
        Sounds.Play(Sounds.HintChime, screenText.transform.position, 0.6f);
    }

    void OnStateChanged(GameState newState)
    {
        // The task the hint described is done, so remove it.
        if (shownHint != null)
        {
            foreach (Highlight target in shownHint.targets)
            {
                if (target != null)
                    target.HideHint();
            }
            shownHint = null;
        }
        screenText.text = newState == GameState.Won ? GameManager.Instance.WinMessage() : idleText;
    }

    Hint FindHint(GameState state)
    {
        foreach (Hint hint in hints)
        {
            if (hint.state == state)
                return hint;
        }
        return null;
    }
}
