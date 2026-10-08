using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// The player: a body (CharacterController) that follows the headset around the play space,
/// and the shared moves that both travel systems use: teleport, turn, and finding a safe place to stand.
///
/// Hierarchy:  Player (this, moved and turned by locomotion)
///               └ Camera Offset (raised in seated mode)
///                   ├ Main Camera (headset)
///                   ├ Left Hand, Right Hand (controllers)
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerRig : MonoBehaviour
{
    public static PlayerRig Instance { get; private set; }

    /// <summary>Seated mode raises the view so the eyes are this high, like a standing adult.</summary>
    public const float StandingEyeHeight = 1.6f;
    public const float BodyRadius = 0.22f;

    public Transform cameraOffset;
    public Transform head;
    public HandController leftHand;
    public HandController rightHand;

    public CharacterController Body { get; private set; }
    public bool IsTeleporting { get; private set; }

    bool seatedApplied;    // whether seated mode is currently applied to the camera offset

    void Awake()
    {
        Instance = this;
        Body = GetComponent<CharacterController>();
        Body.radius = BodyRadius;
        Body.stepOffset = 0.1f;
        gameObject.layer = Layers.Player; // the body (CharacterController) is on this object
        Settings.Changed += OnSettingsChanged;
    }

    void OnDestroy()
    {
        Settings.Changed -= OnSettingsChanged;
    }

    IEnumerator Start()
    {
        UseFloorTracking();
        TeleportTo(MazeLayout.ToWorld(MazeLayout.Start));

        // Give the headset a moment to start tracking, then put the player on the start spot facing the maze entrance (north).
        yield return new WaitForSeconds(0.3f);
        TeleportTo(MazeLayout.ToWorld(MazeLayout.Start));
        FaceDirection(Vector3.forward);

        yield return new WaitForSeconds(0.7f);
        ApplySeatedMode();
    }

    void Update()
    {
        FitBodyToHead();
    }

    // ---------------------------------------------------------------- where the player is

    /// <summary>The point on the floor under the player's head.</summary>
    public Vector3 FeetPosition => new Vector3(head.position.x, transform.position.y, head.position.z);

    /// <summary>The direction the player is looking, flattened onto the floor.</summary>
    public Vector3 FlatForward
    {
        get
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            // Looking straight up or down: use the head's up vector instead, which still points roughly forward.
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            return forward.normalized;
        }
    }

    // The body capsule stands under the head, as tall as the head is high, so walking around the room moves it too.
    void FitBodyToHead()
    {
        Vector3 local = transform.InverseTransformPoint(head.position);
        float height = Mathf.Clamp(local.y + 0.1f, 1f, 2.2f);
        Body.height = height;
        Body.center = new Vector3(local.x, height / 2f + Body.skinWidth, local.z);
    }

    // ---------------------------------------------------------------- moving the player

    /// <summary>Teleports with the comfort fade if it is turned on.</summary>
    public void Teleport(Vector3 feet)
    {
        if (IsTeleporting)
            return;
        StartCoroutine(TeleportRoutine(feet));
    }

    IEnumerator TeleportRoutine(Vector3 feet)
    {
        IsTeleporting = true;
        bool fade = Settings.TeleportFade;
        if (fade)
            yield return ComfortEffects.Instance.FadeTo(1f, 0.12f);

        TeleportTo(feet);
        Sounds.Play(Sounds.Teleport, head.position, 0.6f);

        if (fade)
            yield return ComfortEffects.Instance.FadeTo(0f, 0.2f);
        IsTeleporting = false;
    }

    /// <summary>Moves the player instantly so their feet are at "feet".</summary>
    public void TeleportTo(Vector3 feet)
    {
        Vector3 offset = feet - FeetPosition;
        transform.position += new Vector3(offset.x, 0f, offset.z);
        Physics.SyncTransforms(); // tell the CharacterController it was moved
    }

    /// <summary>Turns the player around their own head, so the view turns without moving.</summary>
    public void TurnAroundHead(float degrees)
    {
        transform.RotateAround(head.position, Vector3.up, degrees);
        Physics.SyncTransforms();
    }

    public void FaceDirection(Vector3 direction)
    {
        float angle = Vector3.SignedAngle(FlatForward, direction, Vector3.up);
        TurnAroundHead(angle);
    }

    /// <summary>
    /// Finds somewhere to stand at or near "point": it must be inside the maze's open cells and the body
    /// must not overlap a hedge, closed gate, bench or statue. Tries the point itself first, then rings around it.
    /// A spot on the other side of a hedge or closed gate from "point" is never used.
    /// </summary>
    public bool FindStandingSpot(Vector3 point, out Vector3 spot)
    {
        point.y = 0f;
        float[] distances = { 0f, 0.25f, 0.5f, 0.75f };
        foreach (float distance in distances)
        {
            int steps = distance == 0f ? 1 : 12;
            for (int i = 0; i < steps; i++)
            {
                Vector3 candidate = point + Quaternion.Euler(0f, i * 360f / steps, 0f) * Vector3.forward * distance;
                if (CanStandAt(candidate) && !IsBlocked(point + Vector3.up * 0.3f, candidate + Vector3.up * 0.3f))
                {
                    spot = candidate;
                    return true;
                }
            }
        }
        spot = point;
        return false;
    }

    bool CanStandAt(Vector3 feet)
    {
        if (!MazeLayout.IsOpen(feet))
            return false;
        Vector3 bottom = feet + Vector3.up * (BodyRadius + 0.15f);
        Vector3 top = feet + Vector3.up * 1.7f;
        return !Physics.CheckCapsule(bottom, top, BodyRadius, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);
    }

    /// <summary>True if a hedge, closed gate, window or other solid thing lies on the straight line from "from" to "to".</summary>
    public static bool IsBlocked(Vector3 from, Vector3 to)
    {
        return Physics.Linecast(from, to, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);
    }

    // ---------------------------------------------------------------- comfort: seated mode and recentering

    void OnSettingsChanged()
    {
        if (Settings.SeatedMode != seatedApplied)
            ApplySeatedMode();
    }

    /// <summary>
    /// Seated mode raises the whole play space so a seated player's eyes end up at standing height.
    /// The amount is measured from the current head height each time this runs.
    /// </summary>
    void ApplySeatedMode()
    {
        seatedApplied = Settings.SeatedMode;
        float lift = seatedApplied ? Mathf.Clamp(StandingEyeHeight - head.localPosition.y, 0f, 1.2f) : 0f;
        cameraOffset.localPosition = new Vector3(0f, lift, 0f);
    }

    /// <summary>The menu's "Recenter view": re-measures the seated height and brings the HUD back in front of the eyes.</summary>
    public void Recenter()
    {
        ApplySeatedMode();
        Hud.Instance.SnapInFront();
    }

    // Asks the headset to measure heights from the floor (so the camera height is the player's real eye height).
    static void UseFloorTracking()
    {
        var subsystems = new List<XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (XRInputSubsystem subsystem in subsystems)
            subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
    }
}
