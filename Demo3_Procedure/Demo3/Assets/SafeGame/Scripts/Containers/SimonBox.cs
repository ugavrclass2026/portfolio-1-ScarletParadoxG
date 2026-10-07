using System.Collections;
using UnityEngine;

/// <summary>
/// Container 5: the electronic box with a Simon Says game.
/// A new random sequence is picked every game. The white button starts the game. Each round flashes the
/// start of the sequence (3 flashes, then 4, 5, 6), and the player repeats it. A mistake grays the buttons
/// out again. Winning round 4 unlatches the face, which the player then pulls open by its handle.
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

    public int rounds = 4;
    public int firstRoundLength = 3;

    public float flashTime = 0.45f;
    public float gapTime = 0.25f;

    public HingedDoor door;
    [Tooltip("Degrees the face must be opened for this stage to count as done.")]
    public float openedAngle = 60f;

    Phase phase = Phase.Idle;
    int[] sequence;     // button indexes, picked at random each game
    int round;          // 0-based round number
    int inputIndex;     // how many buttons the player has pressed correctly this round

    int RoundLength => firstRoundLength + round;

    void Awake()
    {
        // Enough flashes for the last round. The same color never comes twice in a row,
        // so every flash is easy to tell apart.
        sequence = new int[firstRoundLength + rounds - 1];
        for (int i = 0; i < sequence.Length; i++)
        {
            int button;
            do
            {
                button = Random.Range(0, colorButtons.Length);
            } while (i > 0 && button == sequence[i - 1]);
            sequence[i] = button;
        }
    }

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

    void Update()
    {
        if (phase == Phase.Finished && GameManager.Instance.IsCurrent(GameState.PlaySimon) && door.Angle >= openedAngle)
            GameManager.Instance.CompleteStage(GameState.PlaySimon);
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
        Sounds.Play(Sounds.Buzz, transform.position);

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
        Sounds.Play(Sounds.Chime, transform.position);
        door.Unlock();
    }

    IEnumerator Flash(int button)
    {
        SetButtonColor(button, colors[button]);
        Sounds.Play(Sounds.SimonTones[button], colorButtons[button].transform.position, 0.8f);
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
