namespace Tetris.Core.Game;

/// <summary>Rows removed by one lock operation, sorted from top to bottom.</summary>
public sealed record LineClearResult(IReadOnlyList<int> ClearedRows)
{
    public static LineClearResult None { get; } = new(Array.Empty<int>());

    public int Count => ClearedRows.Count;

    public bool Any => ClearedRows.Count > 0;
}

/// <summary>
/// The visible 12x16 playfield. Indexers use screen coordinates: row 0 is the
/// top row and column 0 is the leftmost column.
/// </summary>
public sealed class Board
{
    public const int StandardColumns = 12;
    public const int StandardRows = 16;

    private readonly TetrominoType?[,] _cells;

    public Board(int columns = StandardColumns, int rows = StandardRows)
    {
        if (columns is < 4 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(columns), "Board width must be between 4 and 64.");
        }

        if (rows is < 4 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), "Board height must be between 4 and 64.");
        }

        Columns = columns;
        Rows = rows;
        _cells = new TetrominoType?[rows, columns];
    }

    public int Columns { get; }

    public int Rows { get; }

    public bool IsInside(int row, int column) =>
        row >= 0 && row < Rows && column >= 0 && column < Columns;

    public TetrominoType? GetCell(int row, int column)
    {
        if (!IsInside(row, column))
        {
            throw new ArgumentOutOfRangeException(nameof(row), $"Cell ({row}, {column}) is outside the board.");
        }

        return _cells[row, column];
    }

    /// <summary>Sets a cell. Primarily used by the engine and deterministic test scenarios.</summary>
    public void SetCell(int row, int column, TetrominoType? type)
    {
        if (!IsInside(row, column))
        {
            throw new ArgumentOutOfRangeException(nameof(row), $"Cell ({row}, {column}) is outside the board.");
        }

        _cells[row, column] = type;
    }

    public void ClearCell(int row, int column) => SetCell(row, column, null);

    public void Clear()
    {
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                _cells[row, column] = null;
            }
        }
    }

    public bool IsRowFull(int row)
    {
        if (row < 0 || row >= Rows)
        {
            return false;
        }

        for (var column = 0; column < Columns; column++)
        {
            if (_cells[row, column] is null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Removes every full row and shifts all remaining rows down, preserving
    /// order. Returns the zero-based original row indices that were removed.
    /// </summary>
    public LineClearResult ClearFullRows()
    {
        List<int>? clearedRows = null;
        for (var row = 0; row < Rows; row++)
        {
            if (IsRowFull(row))
            {
                (clearedRows ??= []).Add(row);
            }
        }

        if (clearedRows is null)
        {
            return LineClearResult.None;
        }

        var writeRow = Rows - 1;
        for (var readRow = Rows - 1; readRow >= 0; readRow--)
        {
            if (IsRowFull(readRow))
            {
                continue;
            }

            for (var column = 0; column < Columns; column++)
            {
                _cells[writeRow, column] = _cells[readRow, column];
            }

            writeRow--;
        }

        for (var row = writeRow; row >= 0; row--)
        {
            for (var column = 0; column < Columns; column++)
            {
                _cells[row, column] = null;
            }
        }

        return new LineClearResult(clearedRows);
    }

    public int CountOccupiedCells()
    {
        var count = 0;
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                if (_cells[row, column] is not null)
                {
                    count++;
                }
            }
        }

        return count;
    }

    public Board Clone()
    {
        var clone = new Board(Columns, Rows);
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                clone._cells[row, column] = _cells[row, column];
            }
        }

        return clone;
    }
}
