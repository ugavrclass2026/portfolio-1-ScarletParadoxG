using UnityEngine;

/// <summary>
/// The physics layers the game uses (their names are also set in Project Settings > Tags and Layers).
/// Layers let each system ask only about the colliders it cares about, for example
/// "is there a hedge here?" without also finding apples or the player's own body.
/// </summary>
public static class Layers
{
    public const int Ground = 6;        // the floor the player stands on and the ball lands on
    public const int Solid = 7;         // hedges, closed gates, windows, benches, statues: block the player and the ball
    public const int Ball = 9;          // the teleport ball
    public const int Player = 10;       // the player's body
    public const int Interactable = 11; // apples, items and keyholes (trigger colliders the hands look for)
    public const int Menu = 12;         // settings menu controls (the laser looks for these)

    /// <summary>
    /// Turns off collisions between layers that should never touch:
    /// the ball must not bounce off the player, and nothing should bump into apples or menus.
    /// </summary>
    public static void SetUpCollisions()
    {
        for (int layer = 0; layer < 32; layer++)
        {
            Physics.IgnoreLayerCollision(Interactable, layer, true);
            Physics.IgnoreLayerCollision(Menu, layer, true);
        }
        Physics.IgnoreLayerCollision(Ball, Player, true);
        Physics.IgnoreLayerCollision(Ball, Ball, true);
    }
}
