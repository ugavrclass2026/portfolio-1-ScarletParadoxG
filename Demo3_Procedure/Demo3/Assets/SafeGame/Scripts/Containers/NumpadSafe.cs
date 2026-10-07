using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Container 2: the safe with a numpad. The screen shows four colored blanks.
/// A new random code is picked every game and written on the four colored labels hidden in the wall safe.
/// The player types the digits in the blanks' color order. A wrong code shows "WRONG" and clears.
/// The right code unlatches the door, which the player then pulls open by its handle.
/// </summary>
public class NumpadSafe : MonoBehaviour
{
    [Tooltip("Keys 0 to 9, in that order.")]
    public PushButton[] digitKeys;
    public PushButton clearKey;
    public PushButton enterKey;

    [Tooltip("The four blanks on the screen, left to right.")]
    public TMP_Text[] blanks;
    [Tooltip("The hidden colored numbers, in the same color order as the blanks.")]
    public TMP_Text[] codeLabels;
    public TMP_Text statusText;

    public HingedDoor door;
    [Tooltip("Degrees the door must be opened for this stage to count as done.")]
    public float openedAngle = 60f;

    string correctCode = "";
    string typedCode = "";
    bool showingResult;
    bool unlocked;

    void Awake()
    {
        // Pick a random digit for each colored blank and write it on the matching hidden label.
        for (int i = 0; i < blanks.Length; i++)
        {
            int digit = Random.Range(0, 10);
            correctCode += digit.ToString();
            codeLabels[i].text = digit.ToString();
        }
    }

    void Start()
    {
        for (int digit = 0; digit < digitKeys.Length; digit++)
        {
            int keyDigit = digit; // copy, so each key's listener remembers its own digit
            digitKeys[digit].onPressed.AddListener(() => TypeDigit(keyDigit));
        }
        clearKey.onPressed.AddListener(ClearCode);
        enterKey.onPressed.AddListener(CheckCode);

        UpdateScreen();
    }

    void Update()
    {
        if (unlocked && GameManager.Instance.IsCurrent(GameState.EnterCode) && door.Angle >= openedAngle)
            GameManager.Instance.CompleteStage(GameState.EnterCode);
    }

    // The keypad only works while this is the current container, the code is not yet right, and no result is on screen.
    bool CanType => GameManager.Instance.IsCurrent(GameState.EnterCode) && !unlocked && !showingResult;

    void TypeDigit(int digit)
    {
        if (!CanType || typedCode.Length >= blanks.Length)
            return;

        typedCode += digit.ToString();
        UpdateScreen();
    }

    void ClearCode()
    {
        if (!CanType)
            return;

        typedCode = "";
        UpdateScreen();
    }

    void CheckCode()
    {
        if (!CanType)
            return;

        if (typedCode == correctCode)
            AcceptCode();
        else
            StartCoroutine(ShowWrongCode());
    }

    void AcceptCode()
    {
        unlocked = true;
        statusText.text = "OPEN";
        statusText.color = Color.green;
        Sounds.Play(Sounds.Correct, statusText.transform.position);
        door.Unlock();
    }

    IEnumerator ShowWrongCode()
    {
        showingResult = true;
        statusText.text = "WRONG";
        statusText.color = Color.red;
        Sounds.Play(Sounds.Wrong, statusText.transform.position);

        yield return new WaitForSeconds(1.5f);

        typedCode = "";
        statusText.text = "";
        showingResult = false;
        UpdateScreen();
    }

    // Each blank shows its typed digit, or an underscore if nothing has been typed there yet.
    void UpdateScreen()
    {
        for (int i = 0; i < blanks.Length; i++)
            blanks[i].text = i < typedCode.Length ? typedCode[i].ToString() : "_";
    }
}
