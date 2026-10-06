/// <summary>
/// Every step of the game, in the order the player meets them.
/// The GameManager holds exactly one of these at a time. Each container checks the current
/// state before it reacts, so only the puzzle the player is working on responds.
/// </summary>
public enum GameState
{
    OpenWallSafe,     // 1. Turn the handle on the big safe, then pull its door open
    EnterCode,        // 2. Type the four colored numbers on the numpad
    UnscrewCrate,     // 3. Remove the four screws and pull off the crate lid
    SolveTilePuzzle,  // 4. Cover the 5x5 grid with all eight tiles
    PlaySimon,        // 5. Win four rounds of Simon Says
    PullLevers,       // 6. Pull both gold-safe levers at the same time
    Won               // The prize is revealed and the timer stops
}
