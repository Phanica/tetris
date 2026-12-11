namespace Tetris.Core.Game;

public enum GameStatus
{
    Ready,
    Running,
    Paused,
    GameOver,
}

/// <summary>All keyboard actions understood by the engine.</summary>
public enum GameAction
{
    MoveLeft,
    MoveRight,
    SoftDrop,
    HardDrop,
    RotateClockwise,
    RotateCounterClockwise,
    TogglePause,
}
