using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A button pushed in by a fingertip. Each frame it finds how deep any fingertip has pushed into it,
/// moves the cap in by that much (a scripted slider), and fires onPressed once the cap passes the press point.
/// When the finger leaves, the cap springs back out.
/// The button's local +Z axis points into the panel.
/// </summary>
[RequireComponent(typeof(Highlight))]
public class PushButton : MonoBehaviour
{
    [Tooltip("The part of the button that moves when pushed.")]
    public Transform cap;
    [Tooltip("Half the cap's width. A fingertip must be this close to the center (sideways) to push it.")]
    public float halfWidth = 0.021f;
    [Tooltip("Local Z of the cap's front face when not pushed (negative = sticking out of the panel).")]
    public float capFront = -0.012f;
    [Tooltip("How far the cap can be pushed in.")]
    public float travel = 0.008f;
    [Tooltip("Fraction of the travel at which the button counts as pressed.")]
    [Range(0.1f, 1f)] public float pressPoint = 0.7f;
    [Tooltip("Speed (m/s) the cap springs back out.")]
    public float returnSpeed = 0.08f;

    [Tooltip("Runs every time the button is pressed.")]
    public UnityEvent onPressed = new UnityEvent();

    public Highlight Highlight { get; private set; }

    Vector3 capRestPosition;
    float depth;      // how far the cap is pushed in right now

    [Tooltip("No finger may push the button for this long (seconds) before it can be pressed again.")]
    public float rearmDelay = 0.05f;

    // Pressed, and not yet re-armed. It starts true so a finger that is already in the button when the scene
    // loads (right after pressing RESET, which reloads the scene) does not press it again.
    bool isDown = true;
    float releasedTime;   // how long no finger has been pushing the button

    void Awake()
    {
        Highlight = GetComponent<Highlight>();
        capRestPosition = cap.localPosition;
    }

    void Update()
    {
        // Find the fingertip pushing deepest.
        float pushed = 0f;
        HandController pushingHand = null;
        foreach (HandController hand in HandController.All)
        {
            foreach (Vector3 fingertip in hand.Fingertips())
            {
                float d = PushDepth(fingertip);
                if (d > pushed)
                {
                    pushed = d;
                    pushingHand = hand;
                }
            }
        }

        // The cap follows the finger in straight away, and springs back out at returnSpeed.
        depth = pushed >= depth ? pushed : Mathf.MoveTowards(depth, pushed, returnSpeed * Time.deltaTime);
        cap.localPosition = capRestPosition + Vector3.forward * depth;

        if (!isDown && depth >= travel * pressPoint)
        {
            isDown = true;
            onPressed.Invoke();
            Sounds.Play(Sounds.Click, transform.position, 0.7f);
            if (pushingHand != null)
                pushingHand.Vibrate(0.4f, 0.04f);
        }
        else if (isDown)
        {
            // Re-arm only once no finger has been pushing it for rearmDelay. This stops one push from
            // counting twice if the finger wobbles, or if the hand is not tracked for a frame.
            releasedTime = pushed < travel * 0.3f ? releasedTime + Time.deltaTime : 0f;
            if (releasedTime >= rearmDelay)
                isDown = false;
        }
    }

    // How far (0..travel) this fingertip pushes the cap in.
    float PushDepth(Vector3 fingertip)
    {
        Vector3 local = transform.InverseTransformPoint(fingertip);

        bool overCap = Mathf.Abs(local.x) <= halfWidth && Mathf.Abs(local.y) <= halfWidth;
        bool notTooDeep = local.z < travel + 0.03f; // ignore fingers that have gone far into the panel
        if (!overCap || !notTooDeep)
            return 0f;

        // How far the front of the fingertip is past the cap's front face.
        float pastFront = local.z + HandController.FingertipRadius - capFront;
        return Mathf.Clamp(pastFront, 0f, travel);
    }
}
