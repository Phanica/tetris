using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Tetris.App.Infrastructure;
using Tetris.Core.Ai;
using Tetris.Core.Game;
using Tetris.Core.Persistence;

namespace Tetris.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly GameEngine _engine;
    private readonly HighScoreService _highScores;
    private readonly AiController _ai;
    private GameState _game;
    private long _lastSeenClearSerial;
    private bool _resultPersisted;
    private TimeSpan _aiRestartCountdown;
    private TimeSpan _toastCountdown;
    private string _toastText = string.Empty;
    private string? _runtimeError;

    public MainViewModel(GameConfig config, HighScoreService highScores, int? seed = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(highScores);
        _highScores = highScores;
        _engine = new GameEngine(config, seed);
        _ai = new AiController();
        _game = _engine.Snapshot();
        _lastSeenClearSerial = _game.LastClearSerial;

        PrimaryActionCommand = new RelayCommand(PrimaryAction);
        TogglePauseCommand = new RelayCommand(TogglePause);
        ToggleAiCommand = new RelayCommand(ToggleAi);
        RestartCommand = new RelayCommand(StartNew);
        _runtimeError = _highScores.Notice;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ICommand PrimaryActionCommand { get; }

    public ICommand TogglePauseCommand { get; }

    public ICommand ToggleAiCommand { get; }

    public ICommand RestartCommand { get; }

    public GameState Game => _game;

    public string ScoreHex => $"0x{_game.Score:X8}";

    public string HighScoreHex => $"0x{Math.Max(_highScores.Best?.Score ?? 0, _game.Score):X8}";

    public int Level => _game.Level;

    public string LevelText => _game.Level.ToString("00");

    public int Lines => _game.Lines;

    public string LinesText => _game.Lines.ToString("000");

    public TetrominoType? NextPiece => _game.NextPiece;

    public bool IsAiEnabled => _ai.Enabled;

    public string AiButtonText => _ai.Enabled ? "退出 AI 演示  F2" : "AI 演示  F2";

    public string AiBadgeText => _ai.Enabled ? "AI 自动演示" : "标准模式";

    public bool IsPaused => _game.Status == GameStatus.Paused;

    public string PauseButtonText => _game.Status == GameStatus.Paused ? "继续游戏  P" : "暂停游戏  P";

    public string StatusText => _game.Status switch
    {
        GameStatus.Ready => "等待开始",
        GameStatus.Running => "运行中",
        GameStatus.Paused => "已暂停",
        GameStatus.GameOver => "游戏结束",
        _ => "未知",
    };

    public bool IsOverlayVisible => _game.Status != GameStatus.Running;

    public string OverlayTitle => _game.Status switch
    {
        GameStatus.Ready => "俄罗斯方块",
        GameStatus.Paused => "游戏暂停",
        GameStatus.GameOver => "游戏结束",
        _ => string.Empty,
    };

    public string OverlayMessage => _game.Status switch
    {
        GameStatus.Ready => "12 列 × 16 行",
        GameStatus.Paused => "时间已经冻结",
        GameStatus.GameOver => $"本局得分  {ScoreHex}",
        _ => string.Empty,
    };

    public string OverlayHint
    {
        get
        {
            if (_game.Status == GameStatus.GameOver && _ai.Enabled)
            {
                return "AI 演示即将自动开始新一局";
            }

            return _game.Status switch
            {
                GameStatus.Ready => "按 Enter 或点击按钮开始",
                GameStatus.Paused => "按 P / Esc 继续",
                GameStatus.GameOver => "按 Enter 再来一局",
                _ => string.Empty,
            };
        }
    }

    public string PrimaryActionText => _game.Status switch
    {
        GameStatus.Ready => "开始游戏",
        GameStatus.Paused => "继续游戏",
        GameStatus.GameOver => "再来一局",
        _ => "进行中",
    };

    public bool IsToastVisible => _toastCountdown > TimeSpan.Zero;

    public string ToastText => _toastText;

    public string NoticeText => _runtimeError ?? _highScores.Notice ?? string.Empty;

    public bool HasNotice => !string.IsNullOrWhiteSpace(NoticeText);

    public string StorageHint => $"高分存档 · {Path.GetFileName(_highScores.StoragePath)}";

    public string StoragePath => _highScores.StoragePath;

    public void Tick(TimeSpan elapsed)
    {
        try
        {
            TickCore(elapsed);
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Game tick failed", ex);
            _runtimeError = "发生内部错误，本局已暂停。";
            if (_engine.Snapshot().Status == GameStatus.Running)
            {
                _engine.TogglePause();
            }

            NotifyAll();
        }
    }

    public bool HandleGameAction(GameAction action)
    {
        if (_ai.Enabled || _game.Status != GameStatus.Running)
        {
            return false;
        }

        try
        {
            var changed = _engine.Execute(action);
            if (changed)
            {
                Synchronize(TimeSpan.Zero, allowAutoRestart: false);
            }

            return changed;
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Input handling failed", ex);
            _runtimeError = "操作未完成，本局已暂停。";
            if (_engine.Snapshot().Status == GameStatus.Running)
            {
                _engine.TogglePause();
            }

            NotifyAll();
            return false;
        }
    }

    public void PrimaryAction()
    {
        switch (_game.Status)
        {
            case GameStatus.Ready:
            case GameStatus.GameOver:
                StartNew();
                break;
            case GameStatus.Paused:
                TogglePause();
                break;
        }
    }

    public void StartNew()
    {
        try
        {
            _engine.StartNew();
            _resultPersisted = false;
            _aiRestartCountdown = TimeSpan.Zero;
            _toastCountdown = TimeSpan.Zero;
            _ai.ResetPlanning();
            _game = _engine.Snapshot();
            _lastSeenClearSerial = _game.LastClearSerial;
            _runtimeError = null;
            NotifyAll();
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("New game failed", ex);
            _runtimeError = "无法开始新游戏，请重试。";
            NotifyAll();
        }
    }

    public void TogglePause()
    {
        if (_game.Status is not (GameStatus.Running or GameStatus.Paused))
        {
            return;
        }

        _engine.TogglePause();
        _ai.ResetPlanning();
        _toastCountdown = TimeSpan.Zero;
        Synchronize(TimeSpan.Zero, allowAutoRestart: false);
    }

    public void ToggleAi() => SetAiEnabled(!_ai.Enabled);

    public void SetAiEnabled(bool enabled)
    {
        if (_ai.Enabled == enabled)
        {
            return;
        }

        _ai.SetEnabled(enabled);
        if (enabled)
        {
            _aiRestartCountdown = TimeSpan.Zero;
            if (_game.Status is GameStatus.Ready or GameStatus.GameOver)
            {
                StartNew();
            }
        }

        NotifyAll();
    }

    public void ReportUnexpectedError(string message)
    {
        _runtimeError = message;
        try
        {
            if (_engine.Snapshot().Status == GameStatus.Running)
            {
                _engine.TogglePause();
                _game = _engine.Snapshot();
            }
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Failed to pause after unexpected error", ex);
        }

        NotifyAll();
    }

    /// <summary>Persist a score that might otherwise be lost when the window closes.</summary>
    public void Shutdown()
    {
        try
        {
            var state = _engine.Snapshot();
            if (state.Score <= 0 || state.Score <= (_highScores.Best?.Score ?? 0))
            {
                return;
            }

            var submission = _highScores.Submit(
                state.Score,
                state.Lines,
                state.Level,
                DateTimeOffset.UtcNow);
            if (submission.IsNewRecord)
            {
                _resultPersisted = true;
            }
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Shutdown save failed", ex);
        }
    }

    /// <summary>Deterministic fast-forward used only by the screenshot harness.</summary>
    internal void SimulateForScreenshot(int frames)
    {
        if (!_ai.Enabled)
        {
            SetAiEnabled(true);
        }

        for (var i = 0; i < Math.Clamp(frames, 0, 10_000); i++)
        {
            Tick(TimeSpan.FromMilliseconds(16));
        }
    }

    private void TickCore(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        var state = _engine.Snapshot();
        if (state.Status == GameStatus.Running)
        {
            _engine.Advance(elapsed);
            var afterAdvance = _engine.Snapshot();
            if (afterAdvance.Status == GameStatus.Running)
            {
                _ai.Update(_engine, elapsed);
            }
        }

        Synchronize(elapsed, allowAutoRestart: true);
    }

    private void Synchronize(TimeSpan elapsed, bool allowAutoRestart)
    {
        var previousStatus = _game.Status;
        _game = _engine.Snapshot();

        if (_game.LastClearSerial != _lastSeenClearSerial)
        {
            _lastSeenClearSerial = _game.LastClearSerial;
            var points = ScoringRules.ScoreForLines(_game.LastClearCount);
            _toastText = $"消除 {_game.LastClearCount} 行   +{points}";
            _toastCountdown = TimeSpan.FromMilliseconds(1300);
        }
        else if (_toastCountdown > TimeSpan.Zero)
        {
            _toastCountdown -= elapsed;
            if (_toastCountdown < TimeSpan.Zero)
            {
                _toastCountdown = TimeSpan.Zero;
            }
        }

        if (_game.Status == GameStatus.GameOver && previousStatus != GameStatus.GameOver)
        {
            PersistResult();
            _lastSeenClearSerial = _game.LastClearSerial;
            if (_ai.Enabled && allowAutoRestart)
            {
                _aiRestartCountdown = TimeSpan.FromSeconds(1.8);
            }
        }

        if (_game.Status == GameStatus.GameOver && _ai.Enabled && allowAutoRestart && _aiRestartCountdown > TimeSpan.Zero)
        {
            _aiRestartCountdown -= elapsed;
            if (_aiRestartCountdown <= TimeSpan.Zero)
            {
                _aiRestartCountdown = TimeSpan.Zero;
                StartNew();
                return;
            }
        }

        NotifyAll();
    }

    private void PersistResult()
    {
        if (_resultPersisted)
        {
            return;
        }

        _resultPersisted = true;
        if (_game.Score <= 0)
        {
            return;
        }

        try
        {
            _highScores.Submit(_game.Score, _game.Lines, _game.Level, DateTimeOffset.UtcNow);
            _runtimeError = null;
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("High-score submission failed", ex);
            _runtimeError = "高分写入失败，本次成绩仍保留在会话中。";
        }
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(Game));
        OnPropertyChanged(nameof(ScoreHex));
        OnPropertyChanged(nameof(HighScoreHex));
        OnPropertyChanged(nameof(Level));
        OnPropertyChanged(nameof(LevelText));
        OnPropertyChanged(nameof(Lines));
        OnPropertyChanged(nameof(LinesText));
        OnPropertyChanged(nameof(NextPiece));
        OnPropertyChanged(nameof(IsAiEnabled));
        OnPropertyChanged(nameof(AiButtonText));
        OnPropertyChanged(nameof(AiBadgeText));
        OnPropertyChanged(nameof(IsPaused));
        OnPropertyChanged(nameof(PauseButtonText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsOverlayVisible));
        OnPropertyChanged(nameof(OverlayTitle));
        OnPropertyChanged(nameof(OverlayMessage));
        OnPropertyChanged(nameof(OverlayHint));
        OnPropertyChanged(nameof(PrimaryActionText));
        OnPropertyChanged(nameof(IsToastVisible));
        OnPropertyChanged(nameof(ToastText));
        OnPropertyChanged(nameof(NoticeText));
        OnPropertyChanged(nameof(HasNotice));
        OnPropertyChanged(nameof(StorageHint));
        OnPropertyChanged(nameof(StoragePath));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
