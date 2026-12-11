using System.Globalization;
using System.Xml;
using System.Xml.Serialization;

namespace Tetris.Core.Persistence;

/// <summary>An immutable high-score record.</summary>
public sealed record HighScoreEntry(long Score, int Lines, int Level, DateTimeOffset AchievedAtUtc);

public enum HighScoreLoadStatus
{
    Loaded,
    Missing,
    RecoveredFromBackup,
    Corrupt,
    Unreadable,
}

public enum HighScoreSaveStatus
{
    Saved,
    InvalidEntry,
    AccessDenied,
    IoError,
    SerializationError,
}

public sealed record HighScoreLoadResult(
    HighScoreEntry? Entry,
    HighScoreLoadStatus Status,
    string? Message = null,
    string? QuarantinePath = null)
{
    public bool HasWarning => Status is HighScoreLoadStatus.Corrupt or HighScoreLoadStatus.Unreadable or
        HighScoreLoadStatus.RecoveredFromBackup;
}

public sealed record HighScoreSaveResult(HighScoreSaveStatus Status, string? Message = null)
{
    public bool Succeeded => Status == HighScoreSaveStatus.Saved;
}

public interface IHighScoreStore
{
    string StoragePath { get; }

    HighScoreLoadResult Load();

    HighScoreSaveResult Save(HighScoreEntry entry);
}

/// <summary>
/// XML-backed high-score storage with defensive behavior for the failure modes
/// that commonly break desktop apps: missing, malformed, locked or unwritable
/// files. No method throws to the caller.
/// </summary>
public sealed class XmlHighScoreStore : IHighScoreStore
{
    private const long MaximumFileBytes = 1024 * 1024;
    private const int CurrentSchemaVersion = 1;
    private static readonly XmlSerializer Serializer = new(typeof(HighScoreXmlModel));

    private readonly string _backupPath;

    public XmlHighScoreStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A high-score file path is required.", nameof(filePath));
        }

        StoragePath = Path.GetFullPath(filePath);
        _backupPath = StoragePath + ".bak";
    }

    public string StoragePath { get; }

    public string BackupPath => _backupPath;

    public HighScoreLoadResult Load()
    {
        try
        {
            var primaryExists = File.Exists(StoragePath);
            if (primaryExists)
            {
                var primary = TryRead(StoragePath, out var primaryError);
                if (primary is not null)
                {
                    return new HighScoreLoadResult(primary, HighScoreLoadStatus.Loaded);
                }

                var quarantine = primaryError == ReadError.Corrupt ? TryQuarantine() : null;
                var backup = TryReadBackup();
                if (backup is not null)
                {
                    return new HighScoreLoadResult(
                        backup,
                        HighScoreLoadStatus.RecoveredFromBackup,
                        "主存档无法读取，已自动加载备份。",
                        quarantine);
                }

                return new HighScoreLoadResult(
                    null,
                    primaryError == ReadError.Corrupt ? HighScoreLoadStatus.Corrupt : HighScoreLoadStatus.Unreadable,
                    primaryError == ReadError.Corrupt
                        ? "高分存档已损坏，将从 0 重新记录。"
                        : "高分存档暂时无法读取，本次游戏仍可正常进行。",
                    quarantine);
            }

            var orphanBackup = TryReadBackup();
            if (orphanBackup is not null)
            {
                return new HighScoreLoadResult(
                    orphanBackup,
                    HighScoreLoadStatus.RecoveredFromBackup,
                    "主存档不存在，已从备份恢复历史高分。");
            }

            return new HighScoreLoadResult(null, HighScoreLoadStatus.Missing);
        }
        catch (Exception ex)
        {
            return new HighScoreLoadResult(
                null,
                HighScoreLoadStatus.Unreadable,
                $"读取高分存档时遇到意外错误：{ex.GetType().Name}");
        }
    }

    public HighScoreSaveResult Save(HighScoreEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (entry.Score < 0 || entry.Lines < 0 || entry.Level < 1)
        {
            return new HighScoreSaveResult(HighScoreSaveStatus.InvalidEntry, "高分数据不合法。");
        }

        string? temporaryPath = null;
        try
        {
            var directory = Path.GetDirectoryName(StoragePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            temporaryPath = Path.Combine(
                directory ?? AppContext.BaseDirectory,
                $".highscore-{Guid.NewGuid():N}.tmp");

            using (var stream = new FileStream(
                       temporaryPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       bufferSize: 4096,
                       FileOptions.WriteThrough))
            using (var writer = XmlWriter.Create(stream, new XmlWriterSettings
                   {
                       Encoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                       Indent = true,
                       CloseOutput = false,
                   }))
            {
                Serializer.Serialize(writer, HighScoreXmlModel.FromEntry(entry));
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(StoragePath))
            {
                ReplaceWithBackup(temporaryPath);
            }
            else
            {
                File.Move(temporaryPath, StoragePath);
            }

            temporaryPath = null;
            return new HighScoreSaveResult(HighScoreSaveStatus.Saved);
        }
        catch (UnauthorizedAccessException ex)
        {
            return new HighScoreSaveResult(HighScoreSaveStatus.AccessDenied, $"没有写入高分存档的权限：{ex.Message}");
        }
        catch (IOException ex)
        {
            return new HighScoreSaveResult(HighScoreSaveStatus.IoError, $"高分存档被占用或写入失败：{ex.Message}");
        }
        catch (Exception ex)
        {
            return new HighScoreSaveResult(HighScoreSaveStatus.SerializationError, $"高分序列化失败：{ex.GetType().Name}");
        }
        finally
        {
            if (temporaryPath is not null)
            {
                TryDelete(temporaryPath);
            }
        }
    }

    private void ReplaceWithBackup(string temporaryPath)
    {
        // File.Replace is atomic on NTFS and also creates a last-known-good backup.
        // If a filesystem does not support it, fall back to a normal overwrite.
        try
        {
            File.Replace(temporaryPath, StoragePath, _backupPath, ignoreMetadataErrors: true);
        }
        catch (PlatformNotSupportedException)
        {
            File.Copy(StoragePath, _backupPath, overwrite: true);
            File.Move(temporaryPath, StoragePath, overwrite: true);
        }
    }

    private HighScoreEntry? TryRead(string path, out ReadError error)
    {
        error = ReadError.None;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                error = ReadError.Missing;
                return null;
            }

            if (info.Length <= 0 || info.Length > MaximumFileBytes)
            {
                error = ReadError.Corrupt;
                return null;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreWhitespace = true,
                MaxCharactersInDocument = MaximumFileBytes,
                CheckCharacters = true,
            });

            var model = Serializer.Deserialize(reader) as HighScoreXmlModel;
            var entry = model?.ToEntry();
            if (entry is null)
            {
                error = ReadError.Corrupt;
                return null;
            }

            return entry;
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException or FormatException or
                                       InvalidDataException or OverflowException)
        {
            error = ReadError.Corrupt;
            return null;
        }
        catch (Exception)
        {
            error = ReadError.Unreadable;
            return null;
        }
    }

    private HighScoreEntry? TryReadBackup()
    {
        if (!File.Exists(_backupPath))
        {
            return null;
        }

        return TryRead(_backupPath, out _);
    }

    private string? TryQuarantine()
    {
        try
        {
            if (!File.Exists(StoragePath))
            {
                return null;
            }

            var directory = Path.GetDirectoryName(StoragePath) ?? AppContext.BaseDirectory;
            var prefix = Path.GetFileNameWithoutExtension(StoragePath);
            var quarantinePath = Path.Combine(
                directory,
                $"{prefix}.corrupt-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.xml");

            File.Move(StoragePath, quarantinePath);
            return quarantinePath;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception)
        {
            // Best-effort cleanup. A stray temp file must never crash the app.
        }
    }

    private enum ReadError
    {
        None,
        Missing,
        Corrupt,
        Unreadable,
    }
}

/// <summary>Serializable storage model. Kept separate from the domain record for schema stability.</summary>
[XmlRoot("tetrisHighScore")]
public sealed class HighScoreXmlModel
{
    [XmlAttribute("version")]
    public int Version { get; set; } = 1;

    public long Score { get; set; }

    public int Lines { get; set; }

    public int Level { get; set; }

    public string AchievedAtUtc { get; set; } = string.Empty;

    internal static HighScoreXmlModel FromEntry(HighScoreEntry entry) => new()
    {
        Version = 1,
        Score = entry.Score,
        Lines = entry.Lines,
        Level = entry.Level,
        AchievedAtUtc = entry.AchievedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
    };

    internal HighScoreEntry? ToEntry()
    {
        if (Version != 1 || Score < 0 || Lines < 0 || Level < 1)
        {
            return null;
        }

        if (!DateTimeOffset.TryParse(
                AchievedAtUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var achievedAt))
        {
            return null;
        }

        return new HighScoreEntry(Score, Lines, Level, achievedAt.ToUniversalTime());
    }
}
