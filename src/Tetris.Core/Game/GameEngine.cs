namespace Tetris.Core.Game;

/// <summary>
/// Platform-independent Tetris simulation. The engine accepts time deltas and
/// input commands; it never starts threads, reads the clock, or touches a UI.
/// </summary>
public sealed class GameEngine
{
    private static readonly TimeSpan MaxIgnoredAccumulation = TimeSpan.FromSeconds(1);

    private readonly GameConfig _config;
    private readonly int? _defaultSeed;
    private IPieceGenerator _pieceGenerator;
    private GameState _state;
    private TimeSpan _gravityAccumulator;

    public GameEngine(GameConfig? config = null, int? seed = null)
    {
        _config = config ?? new GameConfig();
        _config.Validate();
        _defaultSeed = seed;
        _pieceGenerator = new SevenBagGenerator(seed);
        _state = CreateReadyState();
    }

    /// <summary>
    /// Creates an engine around an independently built state. This is useful for
    /// tests, replays and tooling; the state is deep-copied before use.
    /// </summary>
    public GameEngine(GameConfig config, GameState initialState, int? seed = null)
        : this(config, seed)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        if (initialState.Board.Columns != config.Columns || initialState.Board.Rows != config.Rows)
        {
            throw new ArgumentException("The initial state's board dimensions do not match the configuration.", nameof(initialState));
        }

        _state = initialState.Clone();
        _gravityAccumulator = TimeSpan.Zero;
    }

    public GameConfig Config => _config;

    public TimeSpan GravityInterval => _config.GetGravityInterval(_state.Level);

    /// <summary>Returns a deep copy so callers (renderers, AI) can never mutate the live state.</summary>
    public GameState Snapshot() => _state.Clone();

    /// <summary>Starts a fresh game. Passing a seed makes the piece sequence reproducible.</summary>
    public void StartNew(int? seed = null)
    {
        var effectiveSeed = seed ?? _defaultSeed;
        _pieceGenerator = new SevenBagGenerator(effectiveSeed);
        _gravityAccumulator = TimeSpan.Zero;
        _state = CreateReadyState();

        var first = _pieceGenerator.Next();
        _state.ActivePiece = CreateSpawnPiece(first);
        _state.NextPiece = _pieceGenerator.Next();
        _state.Status = CollisionDetector.Collides(_state.Board, _state.ActivePiece.Value)
            ? GameStatus.GameOver
            : GameStatus.Running;
        _state.ActivePieceSerial = 1;
        if (_state.Status == GameStatus.GameOver)
        {
            _state.ActivePiece = null;
        }
    }

    public bool Execute(GameAction action) => action switch
    {
        GameAction.MoveLeft => MoveHorizontal(-1),
        GameAction.MoveRight => MoveHorizontal(1),
        GameAction.SoftDrop => SoftDrop(),
        GameAction.HardDrop => HardDrop(),
        GameAction.RotateClockwise => Rotate(1),
        GameAction.RotateCounterClockwise => Rotate(-1),
        GameAction.TogglePause => TogglePause(),
        _ => false,
    };

    public bool MoveHorizontal(int direction)
    {
        if (direction == 0 || _state.Status != GameStatus.Running || _state.ActivePiece is not { } piece)
        {
            return false;
        }

        var step = Math.Sign(direction);
        var moved = piece.Moved(step, 0);
        if (CollisionDetector.Collides(_state.Board, moved))
        {
            return false;
        }

        _state.ActivePiece = moved;
        return true;
    }

    public bool Rotate(int direction)
    {
        if (direction == 0 || _state.Status != GameStatus.Running || _state.ActivePiece is not { } piece)
        {
            return false;
        }

        if (!CollisionDetector.TryRotate(_state.Board, piece, Math.Sign(direction), out var rotated))
        {
            return false;
        }

        _state.ActivePiece = rotated;
        return true;
    }

    /// <summary>
    /// Advances one row. If gravity is blocked, the piece locks immediately
    /// (the simplified lock-delay policy is documented in the README).
    /// </summary>
    public bool SoftDrop()
    {
        if (_state.Status != GameStatus.Running || _state.ActivePiece is not { } piece)
        {
            return false;
        }

        var moved = piece.Moved(0, 1);
        if (CollisionDetector.Collides(_state.Board, moved))
        {
            LockCurrentPiece();
            return false;
        }

        _state.ActivePiece = moved;
        _gravityAccumulator = TimeSpan.Zero;
        return true;
    }

    public bool HardDrop()
    {
        if (_state.Status != GameStatus.Running || _state.ActivePiece is not { } piece)
        {
            return false;
        }

        var distance = CollisionDetector.GetDropDistance(_state.Board, piece);
        _state.ActivePiece = piece.Moved(0, distance);
        LockCurrentPiece();
        return true;
    }

    public bool TogglePause()
    {
        switch (_state.Status)
        {
            case GameStatus.Running:
                _state.Status = GameStatus.Paused;
                _gravityAccumulator = TimeSpan.Zero;
                return true;
            case GameStatus.Paused:
                _state.Status = GameStatus.Running;
                _gravityAccumulator = TimeSpan.Zero;
                return true;
            default:
                return false;
        }
    }

    public int GetGhostDropDistance()
    {
        if (_state.Status is not (GameStatus.Running or GameStatus.Paused) ||
            _state.ActivePiece is not { } piece)
        {
            return 0;
        }

        return CollisionDetector.GetDropDistance(_state.Board, piece);
    }

    /// <summary>
    /// Advances the simulation with a monotonic time delta. Oversized deltas are
    /// capped, and the catch-up loop is bounded to protect against a stalled UI
    /// thread causing a burst of dozens of lock operations.
    /// </summary>
    public void Advance(TimeSpan elapsed)
    {
        if (_state.Status != GameStatus.Running || elapsed <= TimeSpan.Zero)
        {
            return;
        }

        var bounded = elapsed > _config.MaxFrameDelta ? _config.MaxFrameDelta : elapsed;
        _gravityAccumulator += bounded;

        var steps = 0;
        while (_state.Status == GameStatus.Running &&
               _gravityAccumulator >= GravityInterval &&
               steps < _config.MaxGravityStepsPerAdvance)
        {
            _gravityAccumulator -= GravityInterval;
            StepGravity();
            steps++;
        }

        if (_gravityAccumulator > MaxIgnoredAccumulation)
        {
            _gravityAccumulator = MaxIgnoredAccumulation;
        }
    }

    public static ActivePiece CreateSpawnPiece(TetrominoType type, int columns)
    {
        var width = TetrominoCatalog.GetWidth(type, 0);
        var x = Math.Max(0, (columns - width) / 2);
        return new ActivePiece(type, 0, x, 0);
    }

    private ActivePiece CreateSpawnPiece(TetrominoType type) => CreateSpawnPiece(type, _config.Columns);

    private GameState CreateReadyState() => new(
        new Board(_config.Columns, _config.Rows),
        level: _config.StartingLevel,
        status: GameStatus.Ready);

    private void StepGravity()
    {
        if (_state.ActivePiece is not { } piece)
        {
            return;
        }

        var moved = piece.Moved(0, 1);
        if (CollisionDetector.Collides(_state.Board, moved))
        {
            LockCurrentPiece();
            return;
        }

        _state.ActivePiece = moved;
    }

    private void LockCurrentPiece()
    {
        if (_state.ActivePiece is not { } piece)
        {
            return;
        }

        var cleared = CollisionDetector.StampAndClear(_state.Board, piece);
        if (cleared.Any)
        {
            _state.Score += ScoringRules.ScoreForLines(cleared.Count);
            _state.Lines += cleared.Count;
            _state.Level = _config.GetLevelForLines(_state.Lines);
            _state.LastClearCount = cleared.Count;
            _state.LastClearSerial++;
        }

        SpawnNextPiece();
        _gravityAccumulator = TimeSpan.Zero;
    }

    private void SpawnNextPiece()
    {
        var nextType = _state.NextPiece ?? _pieceGenerator.Next();
        var spawned = CreateSpawnPiece(nextType);
        _state.NextPiece = _pieceGenerator.Next();
        _state.ActivePiece = spawned;
        _state.ActivePieceSerial++;

        if (CollisionDetector.Collides(_state.Board, spawned))
        {
            _state.ActivePiece = null;
            _state.Status = GameStatus.GameOver;
        }
    }
}
