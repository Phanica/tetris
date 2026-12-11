namespace Tetris.Core.Game;

/// <summary>
/// A complete, UI-independent game state. It can be constructed from scratch,
/// captured as an immutable-by-convention snapshot and deep-cloned. All mutable
/// transitions are performed by <see cref="GameEngine"/>.
/// </summary>
public sealed class GameState
{
    public GameState(
        Board board,
        ActivePiece? activePiece = null,
        TetrominoType? nextPiece = null,
        long score = 0,
        int lines = 0,
        int level = 1,
        GameStatus status = GameStatus.Ready,
        long activePieceSerial = 0,
        int lastClearCount = 0,
        long lastClearSerial = 0)
    {
        ArgumentNullException.ThrowIfNull(board);

        if (score < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(score));
        }

        if (lines < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lines));
        }

        if (level < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (activePiece is { } active && !Enum.IsDefined(active.Type))
        {
            throw new ArgumentOutOfRangeException(nameof(activePiece));
        }

        if (nextPiece.HasValue && !Enum.IsDefined(nextPiece.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(nextPiece));
        }

        if (status is GameStatus.Running or GameStatus.Paused && activePiece is null)
        {
            throw new ArgumentException("A running or paused game must have an active piece.", nameof(activePiece));
        }

        if (activePieceSerial < 0 || lastClearCount < 0 || lastClearSerial < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activePieceSerial));
        }

        Board = board;
        ActivePiece = activePiece;
        NextPiece = nextPiece;
        Score = score;
        Lines = lines;
        Level = level;
        Status = status;
        ActivePieceSerial = activePieceSerial;
        LastClearCount = lastClearCount;
        LastClearSerial = lastClearSerial;
    }

    public Board Board { get; }

    public ActivePiece? ActivePiece { get; internal set; }

    public TetrominoType? NextPiece { get; internal set; }

    public long Score { get; internal set; }

    public int Lines { get; internal set; }

    public int Level { get; internal set; }

    public GameStatus Status { get; internal set; }

    /// <summary>Increments whenever a new piece spawns; useful to detect substitutions.</summary>
    public long ActivePieceSerial { get; internal set; }

    public int LastClearCount { get; internal set; }

    public long LastClearSerial { get; internal set; }

    /// <summary>Deep copy, including the board contents and value-type piece.</summary>
    public GameState Clone() => new(
        Board.Clone(),
        ActivePiece,
        NextPiece,
        Score,
        Lines,
        Level,
        Status,
        ActivePieceSerial,
        LastClearCount,
        LastClearSerial);
}
