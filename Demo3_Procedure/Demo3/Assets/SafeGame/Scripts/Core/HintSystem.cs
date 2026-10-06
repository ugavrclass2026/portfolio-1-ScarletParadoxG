using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>One hint: the state it belongs to, what it says, and which objects it highlights.</summary>
[Serializable]
public class Hint
{
    public GameState state;
    [TextArea] public string text;
    public Highlight[] targets;
}

/// <summary>
/// Shows a hint for the current game state when the HINT button is pressed.
/// The first time a state's hint is shown it costs one candy from the prize bowl.
/// The hint disappears as soon as the game moves to the next state.
/// </summary>
public class HintSystem : MonoBehaviour
{
    public TMP_Text screenText;
    public CandyBowl candyBowl;
    public Hint[] hints;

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

        HideHint();
        shownHint = hint;
        screenText.text = hint.text;
        SetTargetsHinted(hint, true);
    }

    void OnStateChanged(GameState newState)
    {
        // The task the hint described is done, so remove it.
        HideHint();
        screenText.text = newState == GameState.Won ? GameManager.Instance.WinMessage() : idleText;
    }

    void HideHint()
    {
        if (shownHint == null)
            return;

        SetTargetsHinted(shownHint, false);
        shownHint = null;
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

    static void SetTargetsHinted(Hint hint, bool hinted)
    {
        foreach (Highlight target in hint.targets)
        {
            // Some targets (the screws) are destroyed during play.
            if (target != null)
                target.SetHinted(hinted);
        }
    }
}
