using System.IO;
using System.Text;

namespace Tetris.App.Infrastructure;

internal static class AppPaths
{
    public static string ResolveDataDirectory(string? explicitDirectory)
    {
        var configured = explicitDirectory;
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = Environment.GetEnvironmentVariable("TETRIS_DATA_DIR");
        }

        if (!string.IsNullOrWhiteSpace(configured))
        {
            try
            {
                return Path.GetFullPath(configured);
            }
            catch
            {
                // Fall through to a safe per-user directory.
            }
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            local = Path.GetTempPath();
        }

        return Path.Combine(local, "TetrisDSH");
    }
}

/// <summary>Best-effort file log. Logging can never be allowed to break gameplay.</summary>
internal static class AppLog
{
    private static readonly object Gate = new();
    private static string? _path;

    public static void Initialize(string dataDirectory)
    {
        try
        {
            Directory.CreateDirectory(dataDirectory);
            _path = Path.Combine(dataDirectory, "logs", "app.log");
        }
        catch
        {
            _path = null;
        }
    }

    public static void SafeWrite(string message)
    {
        var path = _path;
        if (path is null)
        {
            return;
        }

        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(
                    path,
                    $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}",
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }
        catch
        {
            // Diagnostics are strictly optional.
        }
    }

    public static void SafeWrite(string context, Exception exception) =>
        SafeWrite($"{context}: {exception.GetType().Name}: {exception.Message}{Environment.NewLine}{exception.StackTrace}");
}
