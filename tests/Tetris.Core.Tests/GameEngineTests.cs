using Tetris.Core.Game;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class GameEngineTests
{
    private static GameEngine CreateEngine(
        Board board,
        ActivePiece active,
        TetrominoType? next = TetrominoType.O,
        int lines = 0,
        long score = 0,
        int level = 1)
    {
        var state = new GameState(
            board,
            active,
            next,
            score,
            lines,
            level,
            GameStatus.Running,
            activePieceSerial: 1);
        return new GameEngine(new GameConfig(), state, seed: 7);
    }

    private static Board BoardWithGapInRows(params int[] rows)
    {
        var board = new Board();
        foreach (var row in rows)
        {
            for (var column = 0; column < board.Columns; column++)
            {
                if (column is not (5 or 6))
                {
                    board.SetCell(row, column, TetrominoType.J);
                }
            }
        }

        return board;
    }

    [TestMethod]
    public void StartNew_EntersRunningStateWithActiveAndPreview()
    {
        var engine = new GameEngine(seed: 1234);

        engine.StartNew();
        var state = engine.Snapshot();

        Assert.AreEqual(GameStatus.Running, state.Status);
        Assert.IsNotNull(state.ActivePiece);
        Assert.IsNotNull(state.NextPiece);
        Assert.AreEqual(1, state.Level);
        Assert.AreEqual(0, state.Score);
        Assert.AreEqual(12, state.Board.Columns);
        Assert.AreEqual(16, state.Board.Rows);
    }

    [TestMethod]
    public void StartNew_WithSameSeed_IsDeterministic()
    {
        var first = new GameEngine(seed: 99);
        var second = new GameEngine(seed: 99);

        first.StartNew();
        second.StartNew();

        Assert.AreEqual(first.Snapshot().ActivePiece, second.Snapshot().ActivePiece);
        Assert.AreEqual(first.Snapshot().NextPiece, second.Snapshot().NextPiece);
    }

    [TestMethod]
    public void HorizontalMovement_IsBlockedByWallsWithoutStateMutation()
    {
        var engine = new GameEngine(seed: 1);
        engine.StartNew();
        for (var i = 0; i < 30; i++)
        {
            engine.MoveHorizontal(-1);
        }

        var atLeft = engine.Snapshot().ActivePiece!.Value;
        Assert.IsFalse(engine.MoveHorizontal(-1));
        Assert.AreEqual(atLeft, engine.Snapshot().ActivePiece);
        Assert.IsTrue(atLeft.X >= 0);
    }

    [TestMethod]
    public void Rotation_ChangesOrientationOrIsBlockedSafely()
    {
        var engine = new GameEngine(seed: 1);
        engine.StartNew();
        var before = engine.Snapshot().ActivePiece!.Value;

        var rotated = engine.Rotate(1);
        var after = engine.Snapshot().ActivePiece!.Value;

        Assert.AreEqual(before.Type, after.Type);
        Assert.IsFalse(CollisionDetector.Collides(engine.Snapshot().Board, after));
        if (before.Type != TetrominoType.O)
        {
            Assert.IsTrue(rotated);
            Assert.AreNotEqual(before.NormalizedRotation, after.NormalizedRotation);
        }
    }

    [TestMethod]
    public void Pause_FreezesGravityAndInputUntilResumed()
    {
        var engine = new GameEngine(seed: 3);
        engine.StartNew();
        var start = engine.Snapshot();
        Assert.IsTrue(engine.TogglePause());
        Assert.AreEqual(GameStatus.Paused, engine.Snapshot().Status);

        for (var i = 0; i < 40; i++)
        {
            engine.Advance(TimeSpan.FromMilliseconds(100));
        }

        engine.Execute(GameAction.MoveLeft);
        var paused = engine.Snapshot();
        Assert.AreEqual(start.ActivePiece, paused.ActivePiece);
        Assert.AreEqual(start.Score, paused.Score);

        Assert.IsTrue(engine.TogglePause());
        Assert.AreEqual(GameStatus.Running, engine.Snapshot().Status);
    }

    [TestMethod]
    public void Gravity_DropsPieceAfterConfiguredInterval()
    {
        var engine = new GameEngine(seed: 4);
        engine.StartNew();
        var startY = engine.Snapshot().ActivePiece!.Value.Y;

        for (var i = 0; i < 8; i++)
        {
            engine.Advance(TimeSpan.FromMilliseconds(100));
        }

        Assert.AreEqual(startY + 1, engine.Snapshot().ActivePiece!.Value.Y);
    }

    [TestMethod]
    public void Advance_WithHugeDelta_IsBoundedAndDoesNotHang()
    {
        var engine = new GameEngine(seed: 4);
        engine.StartNew();

        engine.Advance(TimeSpan.FromDays(1));

        Assert.AreEqual(GameStatus.Running, engine.Snapshot().Status);
        Assert.IsNotNull(engine.Snapshot().ActivePiece);
    }

    [TestMethod]
    public void HardDrop_LocksPieceAtFloorAndSpawnsNext()
    {
        var board = new Board();
        var engine = CreateEngine(board, new ActivePiece(TetrominoType.O, 0, 5, 0), TetrominoType.T);
        var nextBefore = engine.Snapshot().ActivePiece;

        Assert.IsTrue(engine.HardDrop());
        var state = engine.Snapshot();

        Assert.AreEqual(TetrominoType.O, state.Board.GetCell(15, 5));
        Assert.AreEqual(TetrominoType.O, state.Board.GetCell(15, 6));
        Assert.AreEqual(TetrominoType.T, state.ActivePiece!.Value.Type);
        Assert.AreEqual(GameStatus.Running, state.Status);
        Assert.AreNotEqual(nextBefore, state.ActivePiece);
    }

    [TestMethod]
    public void ClearingOneLine_AwardsExactlyHundredPoints()
    {
        var board = BoardWithGapInRows(15);
        var engine = CreateEngine(board, new ActivePiece(TetrominoType.O, 0, 5, 0));

        engine.HardDrop();
        var state = engine.Snapshot();

        Assert.AreEqual(1, state.Lines);
        Assert.AreEqual(100, state.Score);
        Assert.AreEqual(1, state.LastClearCount);
        Assert.AreEqual(1, state.LastClearSerial);
        Assert.AreEqual(2, state.Board.CountOccupiedCells(), "The O remainder should shift down.");
    }

    [TestMethod]
    public void ClearingTwoLinesAtOnce_AwardsTwoHundredPoints()
    {
        var board = BoardWithGapInRows(14, 15);
        var engine = CreateEngine(board, new ActivePiece(TetrominoType.O, 0, 5, 0));

        engine.HardDrop();
        var state = engine.Snapshot();

        Assert.AreEqual(2, state.Lines);
        Assert.AreEqual(200, state.Score);
        Assert.AreEqual(2, state.LastClearCount);
        Assert.AreEqual(0, state.Board.CountOccupiedCells());
    }

    [TestMethod]
    public void ReachingTenLines_IncreasesLevelAndSpeedsUpGravity()
    {
        var board = BoardWithGapInRows(15);
        var engine = CreateEngine(
            board,
            new ActivePiece(TetrominoType.O, 0, 5, 0),
            lines: 9,
            score: 900);
        var oldInterval = engine.GravityInterval;

        engine.HardDrop();
        var state = engine.Snapshot();

        Assert.AreEqual(10, state.Lines);
        Assert.AreEqual(2, state.Level);
        Assert.IsTrue(engine.GravityInterval < oldInterval);
        Assert.AreEqual(1000, state.Score);
    }

    [TestMethod]
    public void SpawnCollision_EndsGameAndFurtherInputIsIgnored()
    {
        var board = new Board();
        foreach (var row in new[] { 0, 1 })
        {
            board.SetCell(row, 5, TetrominoType.S);
            board.SetCell(row, 6, TetrominoType.S);
        }

        var engine = CreateEngine(
            board,
            new ActivePiece(TetrominoType.T, 0, 0, 5),
            next: TetrominoType.O);

        engine.HardDrop();
        var state = engine.Snapshot();

        Assert.AreEqual(GameStatus.GameOver, state.Status);
        Assert.IsNull(state.ActivePiece);
        Assert.IsFalse(engine.MoveHorizontal(-1));
        Assert.IsFalse(engine.HardDrop());
        engine.Advance(TimeSpan.FromSeconds(10));
        Assert.AreEqual(GameStatus.GameOver, engine.Snapshot().Status);
    }

    [TestMethod]
    public void Snapshot_IsAnIndependentCopy()
    {
        var engine = new GameEngine(seed: 5);
        engine.StartNew();
        var snapshot = engine.Snapshot();
        snapshot.Board.SetCell(15, 0, TetrominoType.I);

        var fresh = engine.Snapshot();
        Assert.IsNull(fresh.Board.GetCell(15, 0));
        Assert.AreEqual(0, fresh.Score);
    }

    [TestMethod]
    public void ScoringRules_AreFixedAtOneHundredPerLine()
    {
        Assert.AreEqual(0, ScoringRules.ScoreForLines(0));
        Assert.AreEqual(100, ScoringRules.ScoreForLines(1));
        Assert.AreEqual(200, ScoringRules.ScoreForLines(2));
        Assert.AreEqual(400, ScoringRules.ScoreForLines(4));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => ScoringRules.ScoreForLines(-1));
    }

    [TestMethod]
    public void InvalidActionValue_IsIgnored()
    {
        var engine = new GameEngine(seed: 6);
        engine.StartNew();

        Assert.IsFalse(engine.Execute((GameAction)999));
    }
}
