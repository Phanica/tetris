using Tetris.Core.Game;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class TetrominoAndCollisionTests
{
    [TestMethod]
    public void EveryTetromino_HasFourCellsInEveryRotation()
    {
        foreach (var type in TetrominoCatalog.All)
        {
            for (var rotation = -4; rotation <= 7; rotation++)
            {
                var cells = TetrominoCatalog.GetCells(type, rotation).ToArray();
                Assert.AreEqual(4, cells.Length, $"{type} rotation {rotation}");
                Assert.AreEqual(4, cells.Distinct().Count(), $"{type} rotation {rotation} contains duplicate cells");
            }
        }
    }

    [TestMethod]
    public void AllSevenPieces_AreDistinctAndRotatable()
    {
        Assert.AreEqual(7, TetrominoCatalog.All.Count);
        CollectionAssert.AreEquivalent(Enum.GetValues<TetrominoType>(), TetrominoCatalog.All.ToArray());

        Assert.AreEqual(new GridPoint(0, 0), TetrominoCatalog.GetCells(TetrominoType.O, 0)[0]);
        CollectionAssert.AreEqual(
            TetrominoCatalog.GetCells(TetrominoType.O, 0).ToArray(),
            TetrominoCatalog.GetCells(TetrominoType.O, 3).ToArray());
    }

    [TestMethod]
    public void Collision_DetectsFloorWallAndBlocks()
    {
        var board = new Board();
        var floor = new ActivePiece(TetrominoType.O, 0, 5, 15);
        var wall = new ActivePiece(TetrominoType.O, 0, 11, 5);
        var free = new ActivePiece(TetrominoType.O, 0, 5, 5);

        Assert.IsTrue(CollisionDetector.Collides(board, floor));
        Assert.IsTrue(CollisionDetector.Collides(board, wall));
        Assert.IsFalse(CollisionDetector.Collides(board, free));

        board.SetCell(6, 5, TetrominoType.J);
        Assert.IsTrue(CollisionDetector.Collides(board, free));
    }

    [TestMethod]
    public void DropDistance_StopsAboveStack()
    {
        var board = new Board();
        board.SetCell(10, 0, TetrominoType.I);

        var distance = CollisionDetector.GetDropDistance(board, new ActivePiece(TetrominoType.O, 0, 0, 0));

        Assert.AreEqual(8, distance);
    }

    [TestMethod]
    public void Rotation_AtWall_UsesKickOffset()
    {
        var board = new Board();
        board.SetCell(2, 10, TetrominoType.S);
        var tPiece = new ActivePiece(TetrominoType.T, 0, 9, 0);

        var succeeded = CollisionDetector.TryRotate(board, tPiece, 1, out var rotated);

        Assert.IsTrue(succeeded);
        Assert.AreEqual(1, rotated.NormalizedRotation);
        Assert.IsFalse(CollisionDetector.Collides(board, rotated));
        Assert.AreNotEqual(tPiece.X, rotated.X, "A wall kick should move the piece away from the obstruction.");
    }

    [TestMethod]
    public void Rotation_WhenEveryKickFails_ReturnsFalseAndKeepsPiece()
    {
        var board = new Board();
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < board.Columns; column++)
            {
                if (row != 0 || column is < 10 or > 11)
                {
                    board.SetCell(row, column, TetrominoType.Z);
                }
            }
        }

        var piece = new ActivePiece(TetrominoType.T, 0, 10, 0);
        var succeeded = CollisionDetector.TryRotate(board, piece, 1, out var rotated);

        Assert.IsFalse(succeeded);
        Assert.AreEqual(piece, rotated);
    }

    [TestMethod]
    public void O_PieceRotation_IsNoOpAndAlwaysSucceeds()
    {
        var board = new Board();
        var piece = new ActivePiece(TetrominoType.O, 0, 5, 0);

        Assert.IsTrue(CollisionDetector.TryRotate(board, piece, 1, out var rotated));
        Assert.AreEqual(piece, rotated);
        Assert.IsFalse(CollisionDetector.TryRotate(board, piece, 0, out _));
    }
}
