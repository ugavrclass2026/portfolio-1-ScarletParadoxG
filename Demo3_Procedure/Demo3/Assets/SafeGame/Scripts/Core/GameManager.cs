using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The game's state machine. It stores which container the player is working on,
/// moves to the next state when that container is solved, runs the timer and shows the win message.
/// </summary>
public class GameManager : MonoBehaviour
{
    // One GameManager exists in the scene; containers reach it through GameManager.Instance.
    public static GameManager Instance { get; private set; }

    [Header("Displays")]
    [Tooltip("Large timer above the wall safe.")]
    public TMP_Text timerText;
    [Tooltip("Line under the timer, used for the win message.")]
    public TMP_Text messageText;

    [Header("Other systems")]
    public HintSystem hints;

    [Tooltip("Held objects that leave this box (for example by falling through the floor) are put back where they started.")]
    public Bounds playArea = new Bounds(new Vector3(0f, 1.3f, -0.7f), new Vector3(3.2f, 2.6f, 3f));

    public GameState State { get; private set; } = GameState.OpenWallSafe;

    /// <summary>Raised after the state changes. Passes the new state.</summary>
    public event Action<GameState> StateChanged;

    float elapsedSeconds;

    void Awake()
    {
        Instance = this;

        // Quest headsets run this app at 72 Hz. Physics steps at the same rate so held objects
        // move once per displayed frame.
        Application.targetFrameRate = 72;
        Time.fixedDeltaTime = 1f / 72f;
    }

    void Update()
    {
        // The timer only runs until the player wins.
        if (State != GameState.Won)
            elapsedSeconds += Time.deltaTime;

        timerText.text = FormatTime(elapsedSeconds);
    }

    /// <summary>True when the game is in the given state. Containers use this to decide whether to react.</summary>
    public bool IsCurrent(GameState state)
    {
        return State == state;
    }

    /// <summary>
    /// Called by a container when its puzzle is solved. The game only advances if that container
    /// is the current one, so containers cannot be solved out of order.
    /// </summary>
    public void CompleteStage(GameState solvedStage)
    {
        if (solvedStage != State)
            return;

        // The enum lists the states in play order, so the next state is simply the next value.
        State = (GameState)((int)State + 1);
        Debug.Log($"Game state is now {State}");

        if (State == GameState.Won)
            messageText.text = WinMessage();

        StateChanged?.Invoke(State);
    }

    /// <summary>Restarts everything (containers, timer, hints and candy) by reloading the scene.</summary>
    public void ResetGame()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public string WinMessage()
    {
        int used = hints.HintsUsed;
        if (used == 0)
            return "Congrats! You won using 0 hints!";

        string hintWord = used == 1 ? "hint" : "hints";
        return $"Congrats! …But you used {used} {hintWord}!";
    }

    static string FormatTime(float seconds)
    {
        int minutes = (int)(seconds / 60f);
        int wholeSeconds = (int)(seconds % 60f);
        return $"{minutes:00}:{wholeSeconds:00}";
    }
}
