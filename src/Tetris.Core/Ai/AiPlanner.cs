using Tetris.Core.Game;

namespace Tetris.Core.Ai;

/// <summary>
/// Weights for the classic Dellacherie-style board heuristic. Negative values
/// penalize undesirable structures; clearing rows is rewarded positively.
/// </summary>
public sealed record AiWeights
{
    public double LandingHeight { get; init; } = -4.500158825082766;

    public double RowsCleared { get; init; } = 8.0;

    public double RowTransitions { get; init; } = -3.2178882868487753;

    public double ColumnTransitions { get; init; } = -9.348695305445199;

    public double Holes { get; init; } = -7.899265427351652;

    public double Wells { get; init; } = -3.3855972247263626;

    public double AggregateHeight { get; init; } = -0.45;

    public double Bumpiness { get; init; } = -0.25;

    public static AiWeights Default { get; } = new();
}

public sealed record BoardMetrics(
    int AggregateHeight,
    int Holes,
    int Bumpiness,
    int RowTransitions,
    int ColumnTransitions,
    int WellDepth);

public sealed record AiPlan(
    IReadOnlyList<GameAction> Actions,
    int TargetRotation,
    int TargetColumn,
    int ProjectedLinesCleared,
    double Score);

/// <summary>
/// Traditional one-piece AI: enumerate reachable rotations and horizontal
/// placements, drop each, score the resulting board with a static heuristic and
/// return the best action sequence.
/// </summary>
public sealed class AiPlanner
{
    private readonly AiWeights _weights;

    public AiPlanner(AiWeights? weights = null)
    {
        _weights = weights ?? AiWeights.Default;
    }

    public AiPlan? FindBestPlan(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.ActivePiece is not { } start || state.Status is GameStatus.GameOver or GameStatus.Ready)
        {
            return null;
        }

        var queue = new Queue<SearchNode>();
        var visited = new HashSet<ActivePiece> { start };
        queue.Enqueue(new SearchNode(start, Array.Empty<GameAction>()));
        AiPlan? best = null;
        var expanded = 0;

        while (queue.Count > 0 && expanded < 512)
        {
            var node = queue.Dequeue();
            expanded++;
            ConsiderPlacement(state, node.Piece, node.Actions, ref best);

            foreach (var (action, candidate) in GetSuccessors(state.Board, node.Piece))
            {
                if (!visited.Add(candidate))
                {
                    continue;
                }

                var actions = new GameAction[node.Actions.Count + 1];
                for (var i = 0; i < node.Actions.Count; i++)
                {
                    actions[i] = node.Actions[i];
                }

                actions[^1] = action;
                queue.Enqueue(new SearchNode(candidate, actions));
            }
        }

        return best;
    }

    public BoardMetrics Measure(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        return BoardHeuristics.Measure(board);
    }

    private void ConsiderPlacement(
        GameState state,
        ActivePiece piece,
        IReadOnlyList<GameAction> prefix,
        ref AiPlan? best)
    {
        var distance = CollisionDetector.GetDropDistance(state.Board, piece);
        var landed = piece.Moved(0, distance);
        var simulatedBoard = state.Board.Clone();
        var cleared = CollisionDetector.StampAndClear(simulatedBoard, landed);
        var metrics = BoardHeuristics.Measure(simulatedBoard);
        var minLocalY = int.MaxValue;
        foreach (var cell in landed.Cells)
        {
            minLocalY = Math.Min(minLocalY, cell.Y);
        }

        var landingHeight = state.Board.Rows - (landed.Y + (minLocalY == int.MaxValue ? 0 : minLocalY));
        var score = Evaluate(metrics, cleared.Count, landingHeight);

        // Avoid a placement that immediately blocks the next spawn if any
        // alternative exists. The penalty keeps this as a soft preference.
        if (state.NextPiece is { } nextType)
        {
            var nextSpawn = GameEngine.CreateSpawnPiece(nextType, state.Board.Columns);
            if (CollisionDetector.Collides(simulatedBoard, nextSpawn))
            {
                score -= 1_000_000;
            }
        }

        var actions = new GameAction[prefix.Count + 1];
        for (var i = 0; i < prefix.Count; i++)
        {
            actions[i] = prefix[i];
        }

        actions[^1] = GameAction.HardDrop;
        var candidate = new AiPlan(actions, landed.NormalizedRotation, landed.X, cleared.Count, score);

        if (best is null ||
            candidate.Score > best.Score + 1e-9 ||
            (Math.Abs(candidate.Score - best.Score) <= 1e-9 && candidate.Actions.Count < best.Actions.Count))
        {
            best = candidate;
        }
    }

    private double Evaluate(BoardMetrics metrics, int clearedRows, int landingHeight) =>
        (_weights.LandingHeight * landingHeight) +
        (_weights.RowsCleared * clearedRows) +
        (_weights.RowTransitions * metrics.RowTransitions) +
        (_weights.ColumnTransitions * metrics.ColumnTransitions) +
        (_weights.Holes * metrics.Holes) +
        (_weights.Wells * metrics.WellDepth) +
        (_weights.AggregateHeight * metrics.AggregateHeight) +
        (_weights.Bumpiness * metrics.Bumpiness);

    private static IEnumerable<(GameAction Action, ActivePiece Piece)> GetSuccessors(
        Board board,
        ActivePiece piece)
    {
        var left = piece.Moved(-1, 0);
        if (!CollisionDetector.Collides(board, left))
        {
            yield return (GameAction.MoveLeft, left);
        }

        var right = piece.Moved(1, 0);
        if (!CollisionDetector.Collides(board, right))
        {
            yield return (GameAction.MoveRight, right);
        }

        if (CollisionDetector.TryRotate(board, piece, 1, out var clockwise))
        {
            yield return (GameAction.RotateClockwise, clockwise);
        }

        if (CollisionDetector.TryRotate(board, piece, -1, out var counterClockwise))
        {
            yield return (GameAction.RotateCounterClockwise, counterClockwise);
        }
    }

    private readonly record struct SearchNode(ActivePiece Piece, IReadOnlyList<GameAction> Actions);
}

internal static class BoardHeuristics
{
    public static BoardMetrics Measure(Board board)
    {
        var heights = new int[board.Columns];
        var holes = 0;

        for (var column = 0; column < board.Columns; column++)
        {
            var sawBlock = false;
            for (var row = 0; row < board.Rows; row++)
            {
                if (board.GetCell(row, column) is not null)
                {
                    if (!sawBlock)
                    {
                        heights[column] = board.Rows - row;
                        sawBlock = true;
                    }
                }
                else if (sawBlock)
                {
                    holes++;
                }
            }
        }

        var aggregateHeight = heights.Sum();
        var bumpiness = 0;
        for (var column = 0; column < heights.Length - 1; column++)
        {
            bumpiness += Math.Abs(heights[column] - heights[column + 1]);
        }

        var rowTransitions = 0;
        for (var row = 0; row < board.Rows; row++)
        {
            var previousFilled = true;
            for (var column = 0; column < board.Columns; column++)
            {
                var filled = board.GetCell(row, column) is not null;
                if (previousFilled != filled)
                {
                    rowTransitions++;
                }

                previousFilled = filled;
            }

            if (!previousFilled)
            {
                rowTransitions++;
            }
        }

        var columnTransitions = 0;
        for (var column = 0; column < board.Columns; column++)
        {
            var previousFilled = false;
            for (var row = 0; row < board.Rows; row++)
            {
                var filled = board.GetCell(row, column) is not null;
                if (previousFilled != filled)
                {
                    columnTransitions++;
                }

                previousFilled = filled;
            }

            if (!previousFilled)
            {
                columnTransitions++;
            }
        }

        var wellDepth = 0;
        for (var column = 0; column < board.Columns; column++)
        {
            var depth = 0;
            for (var row = 0; row < board.Rows; row++)
            {
                if (board.GetCell(row, column) is not null)
                {
                    depth = 0;
                    continue;
                }

                var leftFilled = column == 0 || board.GetCell(row, column - 1) is not null;
                var rightFilled = column == board.Columns - 1 || board.GetCell(row, column + 1) is not null;
                if (leftFilled && rightFilled)
                {
                    depth++;
                    wellDepth += depth;
                }
                else
                {
                    depth = 0;
                }
            }
        }

        return new BoardMetrics(
            aggregateHeight,
            holes,
            bumpiness,
            rowTransitions,
            columnTransitions,
            wellDepth);
    }
}
