using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Container 2: the safe with a numpad. The screen shows four colored blanks.
/// The player finds the four colored numbers hidden in the wall safe and types them in the blanks' color order.
/// A wrong code shows "WRONG" and clears so the player can try again.
/// </summary>
public class NumpadSafe : MonoBehaviour
{
    [Tooltip("Keys 0 to 9, in that order.")]
    public PushButton[] digitKeys;
    public PushButton clearKey;
    public PushButton enterKey;

    [Tooltip("The four blanks on the screen, left to right.")]
    public TMP_Text[] blanks;
    public TMP_Text statusText;

    [Tooltip("Digits matching the blanks' colors, left to right.")]
    public string correctCode = "6184";

    public HingedDoor door;

    string typedCode = "";
    bool showingResult;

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

    // The keypad only works while this is the current container and no result is on screen.
    bool CanType => GameManager.Instance.IsCurrent(GameState.EnterCode) && !showingResult;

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
            OpenSafe();
        else
            StartCoroutine(ShowWrongCode());
    }

    void OpenSafe()
    {
        showingResult = true;
        statusText.text = "OPEN";
        statusText.color = Color.green;
        door.SwingOpen();
        GameManager.Instance.CompleteStage(GameState.EnterCode);
    }

    IEnumerator ShowWrongCode()
    {
        showingResult = true;
        statusText.text = "WRONG";
        statusText.color = Color.red;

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
