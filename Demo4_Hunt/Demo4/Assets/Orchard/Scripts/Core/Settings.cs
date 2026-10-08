using System;
using UnityEngine;

public enum TravelMode { Ball, Drive }

/// <summary>
/// The player's comfort and travel settings. Each one is saved with PlayerPrefs the moment it changes,
/// so it survives a reset (scene reload) and also closing and reopening the app.
/// </summary>
public static class Settings
{
    // Allowed ranges for the two sliders.
    public const float MinSnapTurn = 15f, MaxSnapTurn = 90f, SnapTurnStep = 15f;
    public const float MinDriveSpeed = 1f, MaxDriveSpeed = 3f, DriveSpeedStep = 0.25f;

    /// <summary>Raised after any setting changes, so the HUD, rig and menu can update.</summary>
    public static event Action Changed;

    public static TravelMode Travel
    {
        get => (TravelMode)PlayerPrefs.GetInt("travel", (int)TravelMode.Ball);
        set => Save("travel", (int)value);
    }

    /// <summary>Degrees turned by one flick of the left stick.</summary>
    public static float SnapTurnDegrees
    {
        get => PlayerPrefs.GetFloat("snapTurn", 45f);
        set => Save("snapTurn", Mathf.Clamp(value, MinSnapTurn, MaxSnapTurn));
    }

    /// <summary>Walking speed in drive mode, meters per second.</summary>
    public static float DriveSpeed
    {
        get => PlayerPrefs.GetFloat("driveSpeed", 2f);
        set => Save("driveSpeed", Mathf.Clamp(value, MinDriveSpeed, MaxDriveSpeed));
    }

    public static bool TeleportFade
    {
        get => PlayerPrefs.GetInt("teleportFade", 1) == 1;
        set => Save("teleportFade", value ? 1 : 0);
    }

    public static bool DriveVignette
    {
        get => PlayerPrefs.GetInt("driveVignette", 1) == 1;
        set => Save("driveVignette", value ? 1 : 0);
    }

    public static bool SeatedMode
    {
        get => PlayerPrefs.GetInt("seated", 0) == 1;
        set => Save("seated", value ? 1 : 0);
    }

    /// <summary>Fastest finish so far in seconds, or 0 if the maze has never been finished.</summary>
    public static float BestTime
    {
        get => PlayerPrefs.GetFloat("bestTime", 0f);
        set => Save("bestTime", value);
    }

    static void Save(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    static void Save(string key, float value)
    {
        PlayerPrefs.SetFloat(key, value);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
