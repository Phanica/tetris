using Tetris.Core.Game;

namespace Tetris.Core.Ai;

/// <summary>
/// Drives a <see cref="GameEngine"/> with plans from <see cref="AiPlanner"/>.
/// Actions are paced slightly so a spectator can see rotations and horizontal
/// corrections, but a whole placement normally completes in a few frames.
/// </summary>
public sealed class AiController
{
    private static readonly TimeSpan MaximumElapsed = TimeSpan.FromMilliseconds(250);

    private readonly AiPlanner _planner;
    private readonly List<GameAction> _actions = [];
    private int _actionIndex;
    private long _plannedPieceSerial = -1;
    private TimeSpan _accumulator;
    private int _consecutiveFailures;
    private bool _enabled;

    public AiController(AiPlanner? planner = null)
    {
        _planner = planner ?? new AiPlanner();
    }

    public bool Enabled => _enabled;

    public TimeSpan ActionInterval { get; init; } = TimeSpan.FromMilliseconds(25);

    public int MaxActionsPerUpdate { get; init; } = 10;

    public long PlannedPieceSerial => _plannedPieceSerial;

    public int PlannedActionsRemaining => Math.Max(0, _actions.Count - _actionIndex);

    public void SetEnabled(bool enabled)
    {
        if (_enabled == enabled)
        {
            return;
        }

        _enabled = enabled;
        ResetPlanning();
    }

    public void Toggle() => SetEnabled(!_enabled);

    public void ResetPlanning()
    {
        _actions.Clear();
        _actionIndex = 0;
        _plannedPieceSerial = -1;
        _accumulator = TimeSpan.Zero;
        _consecutiveFailures = 0;
    }

    public void Update(GameEngine engine, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(engine);
        if (!_enabled)
        {
            return;
        }

        var state = engine.Snapshot();
        if (state.Status != GameStatus.Running || state.ActivePiece is null)
        {
            ResetPlanning();
            return;
        }

        if (_plannedPieceSerial != state.ActivePieceSerial)
        {
            _consecutiveFailures = 0;
            BeginPlan(state);
            _accumulator = TimeSpan.Zero;
        }

        if (_actions.Count == 0)
        {
            if (!engine.HardDrop())
            {
                ResetPlanning();
            }

            return;
        }

        if (elapsed > TimeSpan.Zero)
        {
            _accumulator += elapsed > MaximumElapsed ? MaximumElapsed : elapsed;
        }

        var executed = 0;
        while (_accumulator >= ActionInterval &&
               executed < Math.Max(1, MaxActionsPerUpdate) &&
               _actionIndex < _actions.Count)
        {
            _accumulator -= ActionInterval;
            executed++;
            var action = _actions[_actionIndex];
            if (engine.Execute(action))
            {
                _actionIndex++;
                if (action == GameAction.HardDrop)
                {
                    // Do not start moving the freshly spawned piece in the same frame.
                    ResetPlanning();
                    return;
                }
            }
            else
            {
                _consecutiveFailures++;
                if (_consecutiveFailures >= 3 || engine.Snapshot().Status != GameStatus.Running)
                {
                    engine.HardDrop();
                    ResetPlanning();
                    return;
                }

                BeginPlan(engine.Snapshot());
                return;
            }
        }
    }

    private void BeginPlan(GameState state)
    {
        _actions.Clear();
        _actionIndex = 0;

        if (state.ActivePiece is null)
        {
            _plannedPieceSerial = -1;
            return;
        }

        var plan = _planner.FindBestPlan(state);
        if (plan is not null)
        {
            _actions.AddRange(plan.Actions);
        }

        _plannedPieceSerial = state.ActivePieceSerial;
    }
}
