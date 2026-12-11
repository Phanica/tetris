namespace Tetris.Core.Persistence;

public sealed record HighScoreSubmission(
    bool IsNewRecord,
    HighScoreEntry Best,
    HighScoreSaveResult? SaveResult);

/// <summary>
/// Coordinates in-memory best-score tracking with the durable store. A failed
/// disk write never loses the current session's best score and never throws.
/// </summary>
public sealed class HighScoreService
{
    private readonly IHighScoreStore _store;

    public HighScoreService(IHighScoreStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        Reload();
    }

    public HighScoreEntry? Best { get; private set; }

    public HighScoreLoadStatus LoadStatus { get; private set; } = HighScoreLoadStatus.Missing;

    public string? Notice { get; private set; }

    public string StoragePath => _store.StoragePath;

    public void Reload()
    {
        var result = _store.Load();
        Best = result.Entry;
        LoadStatus = result.Status;
        Notice = result.Message;
    }

    public HighScoreSubmission Submit(long score, int lines, int level, DateTimeOffset achievedAt)
    {
        var candidate = new HighScoreEntry(score, lines, level, achievedAt);
        var currentBest = Best;
        if (currentBest is not null && score <= currentBest.Score)
        {
            return new HighScoreSubmission(false, currentBest, null);
        }

        // Update memory first: the player earned it even if the disk is read-only.
        Best = candidate;
        var saveResult = _store.Save(candidate);
        Notice = saveResult.Succeeded
            ? null
            : $"最高分仅在本次会话中保留。{saveResult.Message}";
        return new HighScoreSubmission(true, candidate, saveResult);
    }
}
