using Tetris.Core.Ai;
using Tetris.Core.Game;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class AiPlannerTests
{
    private static GameEngine CreateEngine(Board board, ActivePiece active, TetrominoType next = TetrominoType.T)
    {
        var state = new GameState(
            board,
            active,
            next,
            score: 0,
            lines: 0,
            level: 1,
            status: GameStatus.Running,
            activePieceSerial: 1);
        return new GameEngine(new GameConfig(), state, seed: 11);
    }

    [TestMethod]
    public void Planner_AlwaysReturnsAPlanEndingInHardDrop()
    {
        var engine = new GameEngine(seed: 123);
        engine.StartNew();
        var planner = new AiPlanner();

        var plan = planner.FindBestPlan(engine.Snapshot());

        Assert.IsNotNull(plan);
        Assert.IsTrue(plan.Actions.Count >= 1);
        Assert.AreEqual(GameAction.HardDrop, plan.Actions[^1]);
    }

    [TestMethod]
    public void Planner_IsDeterministicForEqualStates()
    {
        var engine = new GameEngine(seed: 321);
        engine.StartNew();
        var planner = new AiPlanner();

        var first = planner.FindBestPlan(engine.Snapshot());
        var second = planner.FindBestPlan(engine.Snapshot());

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        CollectionAssert.AreEqual(first.Actions.ToArray(), second.Actions.ToArray());
        Assert.AreEqual(first.Score, second.Score, 1e-9);
    }

    [TestMethod]
    public void Planner_ChoosesTheLineClearingPlacement()
    {
        var board = new Board();
        for (var column = 0; column < board.Columns; column++)
        {
            if (column is not (5 or 6))
            {
                board.SetCell(15, column, TetrominoType.J);
            }
        }

        var engine = CreateEngine(board, new ActivePiece(TetrominoType.O, 0, 5, 0));
        var planner = new AiPlanner();

        var plan = planner.FindBestPlan(engine.Snapshot());
        Assert.IsNotNull(plan);
        Assert.IsTrue(plan.ProjectedLinesCleared >= 1);

        foreach (var action in plan.Actions)
        {
            Assert.IsTrue(engine.Execute(action));
        }

        Assert.AreEqual(1, engine.Snapshot().Lines);
        Assert.AreEqual(100, engine.Snapshot().Score);
    }

    [TestMethod]
    public void Planner_ActionsAreReachableFromTheCurrentState()
    {
        var engine = new GameEngine(seed: 77);
        engine.StartNew();
        var planner = new AiPlanner();
        var plan = planner.FindBestPlan(engine.Snapshot());
        Assert.IsNotNull(plan);

        foreach (var action in plan.Actions)
        {
            Assert.IsTrue(engine.Execute(action), $"Action {action} should succeed");
        }

        Assert.AreNotEqual(GameStatus.Ready, engine.Snapshot().Status);
    }

    [TestMethod]
    public void Planner_PlaysManyPiecesWithoutTopOutOrException()
    {
        var engine = new GameEngine(seed: 2026);
        engine.StartNew();
        var planner = new AiPlanner();
        var pieces = 0;

        while (engine.Snapshot().Status == GameStatus.Running && pieces < 120)
        {
            var plan = planner.FindBestPlan(engine.Snapshot());
            Assert.IsNotNull(plan, "A running game with an active piece must yield a plan.");
            foreach (var action in plan.Actions)
            {
                Assert.IsTrue(engine.Execute(action), $"Planned action {action} failed at piece {pieces}");
            }

            pieces++;
        }

        var final = engine.Snapshot();
        Assert.AreEqual(GameStatus.Running, final.Status);
        Assert.IsTrue(final.Lines > 0, "The AI should complete at least one line.");
    }

    [TestMethod]
    public void BoardMetrics_CountsHolesAndHeight()
    {
        var board = new Board();
        board.SetCell(13, 0, TetrominoType.I);
        board.SetCell(15, 0, TetrominoType.I);
        board.SetCell(15, 1, TetrominoType.I);

        var metrics = new AiPlanner().Measure(board);

        Assert.AreEqual(4, metrics.AggregateHeight);
        Assert.AreEqual(1, metrics.Holes);
    }

    [TestMethod]
    public void AiController_CanDriveAGame()
    {
        var engine = new GameEngine(seed: 3);
        engine.StartNew();
        var controller = new AiController(new AiPlanner()) { ActionInterval = TimeSpan.FromMilliseconds(1) };
        controller.SetEnabled(true);

        for (var i = 0; i < 1500 && engine.Snapshot().Status == GameStatus.Running; i++)
        {
            engine.Advance(TimeSpan.FromMilliseconds(16));
            controller.Update(engine, TimeSpan.FromMilliseconds(16));
        }

        Assert.IsTrue(engine.Snapshot().Score > 0 || engine.Snapshot().Lines > 0);
    }

    [TestMethod]
    public void DisabledController_DoesNotChangeGame()
    {
        var engine = new GameEngine(seed: 4);
        engine.StartNew();
        var before = engine.Snapshot().ActivePiece;
        var controller = new AiController();
        controller.SetEnabled(false);

        controller.Update(engine, TimeSpan.FromSeconds(10));

        Assert.AreEqual(before, engine.Snapshot().ActivePiece);
    }
}
