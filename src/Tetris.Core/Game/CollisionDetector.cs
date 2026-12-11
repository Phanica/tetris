namespace Tetris.Core.Game;

/// <summary>Pure collision, movement and rotation rules.</summary>
public static class CollisionDetector
{
    // SRS-inspired kick offsets. Horizontal attempts come first so the piece
    // stays near its visual anchor; the final upward kicks let it rotate out of
    // a floor or stack contact.
    private static readonly (int X, int Y)[] WallKicks =
    [
        (0, 0),
        (-1, 0),
        (1, 0),
        (-2, 0),
        (2, 0),
        (0, -1),
        (-1, -1),
        (1, -1),
    ];

    public static bool Collides(Board board, ActivePiece piece)
    {
        ArgumentNullException.ThrowIfNull(board);

        foreach (var cell in piece.Cells)
        {
            var row = piece.Y + cell.Y;
            var column = piece.X + cell.X;
            if (!board.IsInside(row, column) || board.GetCell(row, column) is not null)
            {
                return true;
            }
        }

        return false;
    }

    public static bool CanMove(Board board, ActivePiece piece, int deltaX, int deltaY) =>
        !Collides(board, piece.Moved(deltaX, deltaY));

    public static int GetDropDistance(Board board, ActivePiece piece)
    {
        var distance = 0;
        while (!Collides(board, piece.Moved(0, distance + 1)))
        {
            distance++;
        }

        return distance;
    }

    /// <summary>
    /// Rotates a piece and tries a deterministic list of wall kicks. For an O
    /// piece rotation is a no-op and always succeeds.
    /// </summary>
    public static bool TryRotate(Board board, ActivePiece piece, int direction, out ActivePiece rotated)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (direction == 0)
        {
            rotated = piece;
            return true;
        }

        if (piece.Type == TetrominoType.O)
        {
            rotated = piece;
            return true;
        }

        var candidate = piece.Rotated(direction);
        foreach (var kick in WallKicks)
        {
            var kicked = candidate.Moved(kick.X, kick.Y);
            if (!Collides(board, kicked))
            {
                rotated = kicked;
                return true;
            }
        }

        rotated = piece;
        return false;
    }

    /// <summary>Locks a piece's cells into a board clone and clears full rows.</summary>
    public static LineClearResult StampAndClear(Board board, ActivePiece piece)
    {
        ArgumentNullException.ThrowIfNull(board);

        foreach (var cell in piece.Cells)
        {
            var row = piece.Y + cell.Y;
            var column = piece.X + cell.X;
            if (!board.IsInside(row, column))
            {
                throw new InvalidOperationException("A piece cannot be stamped outside the board.");
            }

            board.SetCell(row, column, piece.Type);
        }

        return board.ClearFullRows();
    }
}
