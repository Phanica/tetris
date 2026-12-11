using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Tetris.App.Infrastructure;
using Tetris.App.ViewModels;
using Tetris.Core.Game;

namespace Tetris.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _gameTimer;
    private long _lastTimestamp;
    private bool _closed;
    private bool _appliedInitialFit;

    public MainWindow(MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;

        _gameTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16),
        };
        _gameTimer.Tick += GameTimer_Tick;
    }

    public MainViewModel ViewModel => _viewModel;

    /// <summary>Disabled by the screenshot harness so the capture surface has a known size.</summary>
    public bool AutoFitWindow { get; set; } = true;

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        FitWindowToWorkAreaOnce();
        _lastTimestamp = Stopwatch.GetTimestamp();
        _gameTimer.Start();
        Focus();
        Keyboard.Focus(this);
    }

    private void FitWindowToWorkAreaOnce()
    {
        if (_appliedInitialFit || !AutoFitWindow)
        {
            return;
        }

        _appliedInitialFit = true;
        try
        {
            var workArea = SystemParameters.WorkArea;
            if (workArea.Width <= 0 || workArea.Height <= 0)
            {
                return;
            }

            var margin = 24;
            Width = Math.Min(Width, Math.Max(MinWidth, workArea.Width - margin));
            Height = Math.Min(Height, Math.Max(MinHeight, workArea.Height - margin));
            Left = workArea.Left + ((workArea.Width - Width) / 2);
            Top = workArea.Top + ((workArea.Height - Height) / 2);
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Window fit failed", ex);
        }
    }

    private void GameTimer_Tick(object? sender, EventArgs e)
    {
        if (_closed)
        {
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lastTimestamp, now);
        _lastTimestamp = now;
        if (elapsed > TimeSpan.FromMilliseconds(250))
        {
            elapsed = TimeSpan.FromMilliseconds(250);
        }

        _viewModel.Tick(elapsed);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var handled = true;

        switch (key)
        {
            case Key.F2:
                if (!e.IsRepeat)
                {
                    _viewModel.ToggleAi();
                }

                break;
            case Key.P:
            case Key.Escape:
                if (!e.IsRepeat)
                {
                    _viewModel.TogglePause();
                }

                break;
            case Key.Enter:
                if (!e.IsRepeat)
                {
                    _viewModel.PrimaryAction();
                }

                break;
            case Key.Space:
                if (!e.IsRepeat)
                {
                    if (_viewModel.IsOverlayVisible)
                    {
                        _viewModel.PrimaryAction();
                    }
                    else
                    {
                        _viewModel.HandleGameAction(GameAction.HardDrop);
                    }
                }

                break;
            case Key.Left:
            case Key.A:
                _viewModel.HandleGameAction(GameAction.MoveLeft);
                break;
            case Key.Right:
            case Key.D:
                _viewModel.HandleGameAction(GameAction.MoveRight);
                break;
            case Key.Down:
            case Key.S:
                _viewModel.HandleGameAction(GameAction.SoftDrop);
                break;
            case Key.Up:
            case Key.W:
            case Key.X:
                if (!e.IsRepeat)
                {
                    _viewModel.HandleGameAction(GameAction.RotateClockwise);
                }

                break;
            case Key.Z:
                if (!e.IsRepeat)
                {
                    _viewModel.HandleGameAction(GameAction.RotateCounterClockwise);
                }

                break;
            default:
                handled = false;
                break;
        }

        if (handled)
        {
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _gameTimer.Stop();
        _gameTimer.Tick -= GameTimer_Tick;
        _viewModel.Shutdown();
    }

    /// <summary>Diagnostics helper used by --capture. Captures the actual WPF visual tree.</summary>
    public async Task CaptureScreensAsync(string outputDirectory)
    {
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(250);
        _gameTimer.Stop();

        Directory.CreateDirectory(outputDirectory);
        SavePng(Path.Combine(outputDirectory, "01-start.png"));

        _viewModel.SetAiEnabled(true);
        _viewModel.SimulateForScreenshot(1450);
        await Dispatcher.Yield(DispatcherPriority.Render);
        await Task.Delay(180);
        SavePng(Path.Combine(outputDirectory, "02-ai-gameplay.png"));

        _viewModel.TogglePause();
        await Dispatcher.Yield(DispatcherPriority.Render);
        await Task.Delay(120);
        SavePng(Path.Combine(outputDirectory, "03-paused.png"));

        AppLog.SafeWrite($"Captured screenshots to {outputDirectory}");
        Close();
    }

    public async Task RunSmokeTestAsync()
    {
        _viewModel.SetAiEnabled(true);
        await Task.Delay(900);
        Close();
    }

    private void SavePng(string filePath)
    {
        CaptureRoot.UpdateLayout();
        var width = (int)Math.Ceiling(CaptureRoot.ActualWidth);
        var height = (int)Math.Ceiling(CaptureRoot.ActualHeight);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("The window has no measurable client area.");
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(CaptureRoot);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(stream);
    }
}
