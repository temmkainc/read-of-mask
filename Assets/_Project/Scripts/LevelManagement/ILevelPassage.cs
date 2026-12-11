using System;

/// <summary>
/// A way from one level to the next (a dream gate, a door). While the player is on their way
/// through, LevelManager waits for OnPassed before destroying what the level left behind, so
/// nothing vanishes in front of them.
/// </summary>
public interface ILevelPassage
{
    /// <summary>True from the moment the way opens for the player until they're through.</summary>
    bool IsTransitioning { get; }

    /// <summary>The player is through, and the way behind them is closed or out of sight.</summary>
    event Action OnPassed;
}
