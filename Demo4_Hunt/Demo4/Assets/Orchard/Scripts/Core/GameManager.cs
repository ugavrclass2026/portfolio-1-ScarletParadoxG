using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs the hunt: starts the timer when the player leaves the start clearing, counts apples,
/// stops the timer and shows the victory panel when the last apple is collected,
/// opens the settings menu (X) and restarts the game when Y is held.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public const int TotalApples = 5;
    const float HoldToReset = 1.5f; // seconds

    public float ElapsedSeconds { get; private set; }
    public int ApplesCollected { get; private set; }
    public bool HasStarted { get; private set; }
    public bool HasWon { get; private set; }

    float resetHeld;

    void Awake()
    {
        Instance = this;

        // Quest 2 shows 72 frames a second; physics steps at the same rate so the ball moves once per frame.
        Application.targetFrameRate = 72;
        Time.fixedDeltaTime = 1f / 72f;
        Layers.SetUpCollisions();
    }

    void Update()
    {
        // The timer starts the moment the player's head leaves the start room S.
        // (Not in the first second, while the player is still being placed on the start spot.)
        bool placed = Time.timeSinceLevelLoad > 1.2f;
        if (!HasStarted && placed && MazeLayout.RoomAt(PlayerRig.Instance.head.position) != "S")
        {
            HasStarted = true;
            Hud.Instance.ShowMessage("Go!", 1f);
        }

        if (HasStarted && !HasWon)
            ElapsedSeconds += Time.deltaTime;

        if (Controls.XButton.WasPressedThisFrame())
            SettingsMenu.Instance.Toggle();

        UpdateReset();
    }

    // Holding Y fills the restart bar on the HUD; letting go early cancels it.
    void UpdateReset()
    {
        if (Controls.YButton.IsPressed())
        {
            int tickBefore = (int)(resetHeld * 4f);
            resetHeld += Time.deltaTime;
            if ((int)(resetHeld * 4f) != tickBefore)
                Sounds.Play(Sounds.ResetTick, PlayerRig.Instance.head.position, 0.4f);

            Hud.Instance.SetResetProgress(resetHeld / HoldToReset);
            if (resetHeld >= HoldToReset)
                Restart();
        }
        else if (resetHeld > 0f)
        {
            resetHeld = 0f;
            Hud.Instance.SetResetProgress(0f);
        }
    }

    /// <summary>Called by an apple when it is collected.</summary>
    public void AppleCollected()
    {
        ApplesCollected++;
        if (ApplesCollected < TotalApples)
        {
            Hud.Instance.ShowMessage($"Apple {ApplesCollected} of {TotalApples}!", 2f);
            return;
        }

        HasWon = true;
        float best = Settings.BestTime;
        bool newRecord = best <= 0f || ElapsedSeconds < best;
        if (newRecord)
            Settings.BestTime = ElapsedSeconds;

        Sounds.Play(Sounds.Win, PlayerRig.Instance.head.position, 0.8f);
        Hud.Instance.ShowWin(ElapsedSeconds, Settings.BestTime, newRecord);
    }

    /// <summary>Starts over by reloading the scene. Settings are kept because they are saved separately.</summary>
    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public static string FormatTime(float seconds)
    {
        int minutes = (int)(seconds / 60f);
        int wholeSeconds = (int)(seconds % 60f);
        return $"{minutes:00}:{wholeSeconds:00}";
    }
}
