using Tetris.Core.Persistence;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class HighScoreServiceTests
{
    private sealed class StubStore : IHighScoreStore
    {
        public StubStore(HighScoreEntry? loaded = null, bool failSave = false)
        {
            Loaded = loaded;
            FailSave = failSave;
        }

        public HighScoreEntry? Loaded { get; }

        public bool FailSave { get; }

        public int SaveCalls { get; private set; }

        public string StoragePath => "memory://highscore";

        public HighScoreLoadResult Load() => Loaded is null
            ? new HighScoreLoadResult(null, HighScoreLoadStatus.Missing)
            : new HighScoreLoadResult(Loaded, HighScoreLoadStatus.Loaded);

        public HighScoreSaveResult Save(HighScoreEntry entry)
        {
            SaveCalls++;
            return FailSave
                ? new HighScoreSaveResult(HighScoreSaveStatus.AccessDenied, "read-only")
                : new HighScoreSaveResult(HighScoreSaveStatus.Saved);
        }
    }

    private static DateTimeOffset Now => new(2026, 12, 11, 6, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void Constructor_LoadsBestFromStore()
    {
        var service = new HighScoreService(new StubStore(new HighScoreEntry(500, 5, 1, Now)));

        Assert.AreEqual(500, service.Best!.Score);
        Assert.AreEqual(HighScoreLoadStatus.Loaded, service.LoadStatus);
    }

    [TestMethod]
    public void Submit_LowerScore_DoesNotWrite()
    {
        var store = new StubStore(new HighScoreEntry(500, 5, 1, Now));
        var service = new HighScoreService(store);

        var result = service.Submit(400, 4, 1, Now);

        Assert.IsFalse(result.IsNewRecord);
        Assert.AreEqual(0, store.SaveCalls);
        Assert.AreEqual(500, service.Best!.Score);
    }

    [TestMethod]
    public void Submit_HigherScore_WritesAndUpdatesBest()
    {
        var store = new StubStore(new HighScoreEntry(500, 5, 1, Now));
        var service = new HighScoreService(store);

        var result = service.Submit(600, 6, 2, Now);

        Assert.IsTrue(result.IsNewRecord);
        Assert.AreEqual(1, store.SaveCalls);
        Assert.AreEqual(600, result.Best.Score);
        Assert.IsNull(service.Notice);
    }

    [TestMethod]
    public void Submit_WriteFailure_KeepsSessionBestAndShowsNotice()
    {
        var service = new HighScoreService(new StubStore(failSave: true));

        var result = service.Submit(900, 9, 1, Now);

        Assert.IsTrue(result.IsNewRecord);
        Assert.IsFalse(result.SaveResult!.Succeeded);
        Assert.AreEqual(900, service.Best!.Score);
        StringAssert.Contains(service.Notice!, "仅在本次会话");
    }
}
