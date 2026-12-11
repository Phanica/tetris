using System.IO;
using System.Windows;
using System.Windows.Threading;
using Tetris.App.Infrastructure;
using Tetris.App.ViewModels;
using Tetris.Core.Game;
using Tetris.Core.Persistence;

namespace Tetris.App;

public partial class App : Application
{
    private bool _handlingUnhandledException;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        try
        {
            var options = CommandLineOptions.Parse(e.Args);
            var isDiagnostic = options.CaptureDirectory is not null || options.SmokeTest;
            var dataDirectory = options.DataDirectory;
            if (isDiagnostic && string.IsNullOrWhiteSpace(dataDirectory))
            {
                dataDirectory = Path.Combine(
                    Path.GetTempPath(),
                    "TetrisDSH.Capture",
                    Guid.NewGuid().ToString("N"));
            }

            dataDirectory = AppPaths.ResolveDataDirectory(dataDirectory);
            AppLog.Initialize(dataDirectory);
            AppLog.SafeWrite($"Starting Tetris. dataDir={dataDirectory}, capture={options.CaptureDirectory ?? "none"}");

            var store = new XmlHighScoreStore(Path.Combine(dataDirectory, "highscore.xml"));
            var highScores = new HighScoreService(store);
            var viewModel = new MainViewModel(new GameConfig(), highScores, options.Seed);
            var window = new MainWindow(viewModel);
            MainWindow = window;

            if (options.CaptureDirectory is not null)
            {
                window.AutoFitWindow = false;
                window.Width = 1360;
                window.Height = 940;
                window.ShowInTaskbar = false;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = 20;
                window.Top = 20;
            }

            window.Show();

            if (options.AiDemo)
            {
                viewModel.SetAiEnabled(true);
            }

            if (options.CaptureDirectory is not null)
            {
                var captureDir = Path.GetFullPath(options.CaptureDirectory);
                _ = RunCaptureAsync(window, captureDir);
            }
            else if (options.SmokeTest)
            {
                _ = RunSmokeAsync(window);
            }
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Startup failed", ex);
            Shutdown(1);
        }
    }

    private static async Task RunCaptureAsync(MainWindow window, string outputDirectory)
    {
        try
        {
            await window.CaptureScreensAsync(outputDirectory);
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Screenshot capture failed", ex);
            try
            {
                window.Close();
            }
            catch
            {
                // Already closing.
            }

            Current.Shutdown(2);
        }
    }

    private static async Task RunSmokeAsync(MainWindow window)
    {
        try
        {
            await window.RunSmokeTestAsync();
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Smoke test failed", ex);
            Current.Shutdown(3);
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.SafeWrite("Unhandled dispatcher exception", e.Exception);
        e.Handled = true;
        if (_handlingUnhandledException)
        {
            return;
        }

        _handlingUnhandledException = true;
        try
        {
            if (MainWindow?.DataContext is MainViewModel viewModel)
            {
                viewModel.ReportUnexpectedError("程序捕获到未预期错误，本局已安全暂停。");
            }
        }
        catch (Exception ex)
        {
            AppLog.SafeWrite("Error reporting failed", ex);
        }
        finally
        {
            _handlingUnhandledException = false;
        }
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            AppLog.SafeWrite("Unhandled domain exception", exception);
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        AppLog.SafeWrite("Unobserved task exception", e.Exception);
        e.SetObserved();
    }
}
