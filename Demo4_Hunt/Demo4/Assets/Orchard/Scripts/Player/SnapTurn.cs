using UnityEngine;

/// <summary>
/// Left stick left/right turns the player by a fixed amount in one instant step (set in the menu).
/// Instant steps are more comfortable than smooth turning: the eyes never see the world slide sideways.
/// The stick must return to the middle before it turns again.
/// </summary>
public class SnapTurn : MonoBehaviour
{
    const float PushedPast = 0.75f;
    const float ReleasedBelow = 0.3f;

    PlayerRig rig;
    bool ready = true;

    void Awake()
    {
        rig = GetComponent<PlayerRig>();
    }

    void Update()
    {
        if (SettingsMenu.BlocksInput)
            return;

        float x = Controls.LeftStick.ReadValue<Vector2>().x;

        if (Mathf.Abs(x) < ReleasedBelow)
            ready = true;

        if (ready && Mathf.Abs(x) > PushedPast)
        {
            ready = false;
            rig.TurnAroundHead(Mathf.Sign(x) * Settings.SnapTurnDegrees);
            Sounds.Play(Sounds.Turn, rig.head.position, 0.25f);
        }
    }
}
