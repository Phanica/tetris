namespace Tetris.Core.Game;

/// <summary>
/// A falling tetromino. The instance is value-like: moving or rotating returns
/// a new piece and never mutates the original state.
/// </summary>
public readonly record struct ActivePiece(TetrominoType Type, int Rotation, int X, int Y)
{
    public int NormalizedRotation => TetrominoCatalog.NormalizeRotation(Rotation);

    public ReadOnlySpan<GridPoint> Cells => TetrominoCatalog.GetCells(Type, Rotation);

    public ActivePiece Moved(int deltaX, int deltaY) =>
        this with { X = X + deltaX, Y = Y + deltaY };

    public ActivePiece Rotated(int delta) =>
        this with { Rotation = TetrominoCatalog.NormalizeRotation(Rotation + delta) };
}
