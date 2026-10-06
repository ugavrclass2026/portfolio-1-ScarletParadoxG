using System.Collections;
using UnityEngine;

/// <summary>
/// Container 5: the electronic box with a Simon Says game.
/// The white button starts the game. Each round flashes the start of a fixed sequence (3 flashes, then 4, 5, 6),
/// and the player repeats it. A mistake grays the buttons out again. Winning round 4 swings the box's face open.
/// The game runs its own small state machine (Phase) inside the main game state.
/// </summary>
public class SimonBox : MonoBehaviour
{
    enum Phase { Idle, ShowingPattern, WaitingForPlayer, Finished }

    public PushButton startButton;
    [Tooltip("Red, blue, yellow, green.")]
    public PushButton[] colorButtons;
    public Color[] colors;
    public Color grayColor = new Color(0.3f, 0.3f, 0.3f);

    [Tooltip("The fixed pattern (button indexes). Round N plays the first (firstRoundLength + N - 1) entries.")]
    public int[] sequence = { 0, 2, 1, 3, 0, 1 };
    public int rounds = 4;
    public int firstRoundLength = 3;

    public float flashTime = 0.45f;
    public float gapTime = 0.25f;

    public HingedDoor door;

    Phase phase = Phase.Idle;
    int round;          // 0-based round number
    int inputIndex;     // how many buttons the player has pressed correctly this round

    int RoundLength => firstRoundLength + round;

    void Start()
    {
        startButton.onPressed.AddListener(StartGame);
        for (int i = 0; i < colorButtons.Length; i++)
        {
            int buttonIndex = i; // copy, so each listener remembers its own button
            colorButtons[i].onPressed.AddListener(() => PlayerPressed(buttonIndex));
        }
        SetAllGray();
    }

    void StartGame()
    {
        if (!GameManager.Instance.IsCurrent(GameState.PlaySimon) || phase != Phase.Idle)
            return;

        round = 0;
        SetAllDim();
        StartCoroutine(ShowPattern());
    }

    IEnumerator ShowPattern()
    {
        phase = Phase.ShowingPattern;
        yield return new WaitForSeconds(0.8f);

        for (int i = 0; i < RoundLength; i++)
        {
            yield return Flash(sequence[i]);
            yield return new WaitForSeconds(gapTime);
        }

        inputIndex = 0;
        phase = Phase.WaitingForPlayer;
    }

    void PlayerPressed(int button)
    {
        if (phase != Phase.WaitingForPlayer)
            return;

        StartCoroutine(Flash(button));

        if (button != sequence[inputIndex])
        {
            StartCoroutine(Lose());
            return;
        }

        inputIndex++;
        if (inputIndex < RoundLength)
            return;

        // The whole round was repeated correctly.
        round++;
        if (round == rounds)
            StartCoroutine(Win());
        else
            StartCoroutine(ShowPattern());
    }

    IEnumerator Lose()
    {
        phase = Phase.ShowingPattern; // ignore presses while the fail effect plays
        yield return new WaitForSeconds(flashTime);

        // Blink everything twice, then gray out so the player has to press the white button again.
        for (int i = 0; i < 2; i++)
        {
            SetAllGray();
            yield return new WaitForSeconds(0.2f);
            SetAllLit();
            yield return new WaitForSeconds(0.2f);
        }
        SetAllGray();
        phase = Phase.Idle;
    }

    IEnumerator Win()
    {
        phase = Phase.Finished;
        yield return new WaitForSeconds(flashTime);
        SetAllLit();

        GameManager.Instance.CompleteStage(GameState.PlaySimon);
        door.SwingOpen();
    }

    IEnumerator Flash(int button)
    {
        SetButtonColor(button, colors[button]);
        yield return new WaitForSeconds(flashTime);
        if (phase != Phase.Finished)
            SetButtonColor(button, colors[button] * 0.35f);
    }

    void SetButtonColor(int button, Color color)
    {
        color.a = 1f;
        colorButtons[button].Highlight.SetBaseColor(color);
    }

    void SetAllGray()
    {
        for (int i = 0; i < colorButtons.Length; i++)
            SetButtonColor(i, grayColor);
    }

    void SetAllDim()
    {
        for (int i = 0; i < colorButtons.Length; i++)
            SetButtonColor(i, colors[i] * 0.35f);
    }

    void SetAllLit()
    {
        for (int i = 0; i < colorButtons.Length; i++)
            SetButtonColor(i, colors[i]);
    }
}
