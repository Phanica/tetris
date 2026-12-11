namespace Tetris.Core.Game;

/// <summary>A cell offset inside a tetromino's local coordinate system.</summary>
public readonly record struct GridPoint(int X, int Y);

/// <summary>The seven standard tetromino identities.</summary>
public enum TetrominoType
{
    I = 0,
    O = 1,
    T = 2,
    S = 3,
    Z = 4,
    J = 5,
    L = 6,
}

/// <summary>Shape geometry for all tetrominoes and their four orientations.</summary>
public static class TetrominoCatalog
{
    public static IReadOnlyList<TetrominoType> All { get; } = Enum.GetValues<TetrominoType>();

    // Rotation state 0..3, clockwise. Local coordinates are measured from the
    // top-left of a tight bounding box. I uses a 4x4 box and JLSTZ use 3x3,
    // following the conventional SRS spawn geometry.
    private static readonly GridPoint[][][] Shapes =
    [
        // I
        [
            [new(0, 1), new(1, 1), new(2, 1), new(3, 1)],
            [new(2, 0), new(2, 1), new(2, 2), new(2, 3)],
            [new(0, 2), new(1, 2), new(2, 2), new(3, 2)],
            [new(1, 0), new(1, 1), new(1, 2), new(1, 3)],
        ],
        // O (rotation is visually invariant)
        [
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
            [new(0, 0), new(1, 0), new(0, 1), new(1, 1)],
        ],
        // T
        [
            [new(1, 0), new(0, 1), new(1, 1), new(2, 1)],
            [new(1, 0), new(1, 1), new(2, 1), new(1, 2)],
            [new(0, 1), new(1, 1), new(2, 1), new(1, 2)],
            [new(1, 0), new(0, 1), new(1, 1), new(1, 2)],
        ],
        // S
        [
            [new(1, 0), new(2, 0), new(0, 1), new(1, 1)],
            [new(1, 0), new(1, 1), new(2, 1), new(2, 2)],
            [new(1, 1), new(2, 1), new(0, 2), new(1, 2)],
            [new(0, 0), new(0, 1), new(1, 1), new(1, 2)],
        ],
        // Z
        [
            [new(0, 0), new(1, 0), new(1, 1), new(2, 1)],
            [new(2, 0), new(1, 1), new(2, 1), new(1, 2)],
            [new(0, 1), new(1, 1), new(1, 2), new(2, 2)],
            [new(1, 0), new(0, 1), new(1, 1), new(0, 2)],
        ],
        // J
        [
            [new(0, 0), new(0, 1), new(1, 1), new(2, 1)],
            [new(1, 0), new(2, 0), new(1, 1), new(1, 2)],
            [new(0, 1), new(1, 1), new(2, 1), new(2, 2)],
            [new(1, 0), new(1, 1), new(0, 2), new(1, 2)],
        ],
        // L
        [
            [new(2, 0), new(0, 1), new(1, 1), new(2, 1)],
            [new(1, 0), new(1, 1), new(1, 2), new(2, 2)],
            [new(0, 1), new(1, 1), new(2, 1), new(0, 2)],
            [new(0, 0), new(1, 0), new(1, 1), new(1, 2)],
        ],
    ];

    public static ReadOnlySpan<GridPoint> GetCells(TetrominoType type, int rotation)
    {
        var normalized = NormalizeRotation(rotation);
        return Shapes[(int)type][normalized];
    }

    public static int NormalizeRotation(int rotation) => ((rotation % 4) + 4) % 4;

    public static int GetWidth(TetrominoType type, int rotation)
    {
        var cells = GetCells(type, rotation);
        var width = 0;
        foreach (var cell in cells)
        {
            width = Math.Max(width, cell.X + 1);
        }

        return width;
    }

    public static int GetHeight(TetrominoType type, int rotation)
    {
        var cells = GetCells(type, rotation);
        var height = 0;
        foreach (var cell in cells)
        {
            height = Math.Max(height, cell.Y + 1);
        }

        return height;
    }
}
