using UnityEngine;

/// <summary>
/// Ball mode: hold the right trigger and a glowing ball forms in your right hand; let go to throw it.
/// Where it lands on the ground, you teleport (see TeleportBall).
///
/// The throw speed comes from how fast the hand was moving just before letting go.
/// Hand positions are recorded relative to the player, so a snap turn mid-throw does not fling the ball.
/// If the hand reaches through a hedge, gate or window, no ball is made (and a held one disappears),
/// so a ball can never start on the far side.
/// </summary>
public class BallThrower : MonoBehaviour
{
    const float ThrowBoost = 1.5f;     // throws go a bit further than real ones, so long hallways need fewer throws
    const float MaxSpeed = 16f;        // meters per second
    const float VelocityWindow = 0.08f; // seconds of hand movement used to measure the throw
    const int HistoryLength = 16;

    PlayerRig rig;
    TeleportBall ball;
    bool holding;

    readonly Vector3[] positions = new Vector3[HistoryLength];
    readonly float[] times = new float[HistoryLength];
    int newest = -1;

    void Awake()
    {
        rig = GetComponent<PlayerRig>();
    }

    void Update()
    {
        Transform palm = rig.rightHand.Palm;
        RecordHand(palm);

        bool allowed = Settings.Travel == TravelMode.Ball && !SettingsMenu.BlocksInput;
        if (!allowed)
        {
            if (holding)
                DropHeldBall();
            return;
        }

        // A hand pushed through a hedge, gate or window must not make or carry a ball on the other side.
        bool handPastWall = PlayerRig.IsBlocked(rig.head.position, palm.position);

        if (Controls.RightTrigger.WasPressedThisFrame())
        {
            // Only one ball at a time: a new one replaces any ball still flying.
            if (ball != null)
                ball.Fizzle(null);

            if (handPastWall)
            {
                Hud.Instance.ShowMessage("Pull your hand back from the wall", 1.5f);
            }
            else
            {
                ball = TeleportBall.Form(palm);
                holding = true;
            }
        }

        if (holding && handPastWall)
        {
            DropHeldBall();
            Hud.Instance.ShowMessage("Pull your hand back from the wall", 1.5f);
        }

        if (holding && Controls.RightTrigger.WasReleasedThisFrame())
            Throw();
    }

    void Throw()
    {
        holding = false;
        if (ball == null)
            return;

        Vector3 velocity = Vector3.ClampMagnitude(HandVelocity() * ThrowBoost, MaxSpeed);
        ball.Throw(velocity);
        rig.rightHand.Vibrate(0.4f, 0.05f);
    }

    void DropHeldBall()
    {
        holding = false;
        if (ball != null)
            ball.Fizzle(null);
    }

    // Remembers where the palm was (relative to the player) over the last few frames.
    void RecordHand(Transform palm)
    {
        newest = (newest + 1) % HistoryLength;
        positions[newest] = transform.InverseTransformPoint(palm.position);
        times[newest] = Time.time;
    }

    // Average hand velocity over the last VelocityWindow seconds, turned back into world directions.
    Vector3 HandVelocity()
    {
        int oldest = newest;
        for (int i = 1; i < HistoryLength; i++)
        {
            int index = (newest - i + HistoryLength) % HistoryLength;
            if (times[index] <= 0f || Time.time - times[index] > VelocityWindow)
                break;
            oldest = index;
        }

        float seconds = times[newest] - times[oldest];
        if (seconds <= 0f)
            return Vector3.zero;
        Vector3 localVelocity = (positions[newest] - positions[oldest]) / seconds;
        return transform.TransformDirection(localVelocity);
    }
}
