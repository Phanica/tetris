using Tetris.Core.Game;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class BoardTests
{
    [TestMethod]
    public void DefaultBoard_Is12By16AndEmpty()
    {
        var board = new Board();

        Assert.AreEqual(12, board.Columns);
        Assert.AreEqual(16, board.Rows);
        Assert.AreEqual(0, board.CountOccupiedCells());
        Assert.AreEqual(Board.StandardColumns, board.Columns);
        Assert.AreEqual(Board.StandardRows, board.Rows);
    }

    [TestMethod]
    public void SetCell_StoresAndReportsOccupancy()
    {
        var board = new Board();
        board.SetCell(3, 4, TetrominoType.T);

        Assert.AreEqual(TetrominoType.T, board.GetCell(3, 4));
        Assert.AreEqual(1, board.CountOccupiedCells());

        board.ClearCell(3, 4);
        Assert.IsNull(board.GetCell(3, 4));
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, -1)]
    [DataRow(16, 0)]
    [DataRow(0, 12)]
    public void CellAccess_OutsideBoard_Throws(int row, int column)
    {
        var board = new Board();
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => board.GetCell(row, column));
    }

    [TestMethod]
    public void ClearFullRows_RemovesBottomRowAndMovesRowsDown()
    {
        var board = new Board();
        for (var column = 0; column < board.Columns; column++)
        {
            board.SetCell(15, column, TetrominoType.J);
        }

        board.SetCell(14, 0, TetrominoType.L);
        board.SetCell(13, 2, TetrominoType.O);

        var result = board.ClearFullRows();

        Assert.AreEqual(1, result.Count);
        CollectionAssert.AreEqual(new[] { 15 }, result.ClearedRows.ToArray());
        Assert.AreEqual(TetrominoType.L, board.GetCell(15, 0));
        Assert.AreEqual(TetrominoType.O, board.GetCell(14, 2));
        Assert.IsNull(board.GetCell(13, 2), "The old copy of the shifted row must be cleared.");
        Assert.AreEqual(2, board.CountOccupiedCells());
    }

    [TestMethod]
    public void ClearFullRows_RemovesMultipleRowsInOnePass()
    {
        var board = new Board();
        foreach (var row in new[] { 12, 14, 15 })
        {
            for (var column = 0; column < board.Columns; column++)
            {
                board.SetCell(row, column, TetrominoType.S);
            }
        }

        board.SetCell(13, 3, TetrominoType.Z);
        board.SetCell(11, 7, TetrominoType.I);

        var result = board.ClearFullRows();

        Assert.AreEqual(3, result.Count);
        Assert.AreEqual(2, board.CountOccupiedCells());
        Assert.AreEqual(TetrominoType.Z, board.GetCell(15, 3));
        Assert.AreEqual(TetrominoType.I, board.GetCell(14, 7));
    }

    [TestMethod]
    public void ClearFullRows_WithNoFullRows_IsStable()
    {
        var board = new Board();
        board.SetCell(15, 0, TetrominoType.L);

        var result = board.ClearFullRows();

        Assert.IsFalse(result.Any);
        Assert.AreEqual(TetrominoType.L, board.GetCell(15, 0));
    }

    [TestMethod]
    public void Clone_IsDeepAndIndependent()
    {
        var board = new Board();
        board.SetCell(5, 6, TetrominoType.T);

        var clone = board.Clone();
        clone.SetCell(7, 8, TetrominoType.O);
        board.SetCell(6, 6, TetrominoType.I);

        Assert.AreEqual(TetrominoType.T, clone.GetCell(5, 6));
        Assert.IsNull(clone.GetCell(6, 6));
        Assert.IsNull(board.GetCell(7, 8));
    }
}
