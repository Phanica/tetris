using System.Text;
using Tetris.Core.Persistence;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class XmlHighScoreStoreTests
{
    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "Tetris.Core.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string FilePath => System.IO.Path.Combine(Path, "highscore.xml");

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
                // Test cleanup must not hide the original assertion.
            }
        }
    }

    private static DateTimeOffset Timestamp => new(2026, 12, 11, 5, 30, 0, TimeSpan.Zero);

    [TestMethod]
    public void Save_ThenLoad_RoundTripsAllFieldsAsXml()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);
        var entry = new HighScoreEntry(12345, 42, 5, Timestamp);

        var save = store.Save(entry);
        var load = store.Load();

        Assert.IsTrue(save.Succeeded);
        Assert.AreEqual(HighScoreLoadStatus.Loaded, load.Status);
        Assert.AreEqual(entry with { AchievedAtUtc = Timestamp }, load.Entry);

        var xml = File.ReadAllText(directory.FilePath);
        StringAssert.Contains(xml, "<tetrisHighScore");
        StringAssert.Contains(xml, "<Score>12345</Score>");
        StringAssert.Contains(xml, "<Lines>42</Lines>");
        StringAssert.Contains(xml, "<Level>5</Level>");
        StringAssert.Contains(xml, "version=\"1\"");
    }

    [TestMethod]
    public void Load_MissingFile_ReturnsMissingWithoutCreatingFile()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);

        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.Missing, result.Status);
        Assert.IsNull(result.Entry);
        Assert.IsFalse(File.Exists(directory.FilePath));
    }

    [TestMethod]
    public void Load_CorruptFile_QuarantinesAndReturnsEmptyBest()
    {
        using var directory = new TemporaryDirectory();
        File.WriteAllText(directory.FilePath, "<tetrisHighScore><Score>broken");
        var store = new XmlHighScoreStore(directory.FilePath);

        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.Corrupt, result.Status);
        Assert.IsNull(result.Entry);
        Assert.IsNotNull(result.QuarantinePath);
        Assert.IsTrue(File.Exists(result.QuarantinePath));
        Assert.IsFalse(File.Exists(directory.FilePath));
        Assert.AreEqual(HighScoreLoadStatus.Missing, store.Load().Status);
    }

    [TestMethod]
    public void Save_KeepsBackup_AndCorruptPrimaryRecoversBackup()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);
        Assert.IsTrue(store.Save(new HighScoreEntry(100, 1, 1, Timestamp)).Succeeded);
        Assert.IsTrue(store.Save(new HighScoreEntry(200, 2, 1, Timestamp)).Succeeded);
        Assert.IsTrue(File.Exists(store.BackupPath));

        File.WriteAllText(directory.FilePath, "not xml");
        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.RecoveredFromBackup, result.Status);
        Assert.AreEqual(100, result.Entry!.Score);
        Assert.IsTrue(result.HasWarning);
        Assert.IsFalse(File.Exists(directory.FilePath), "The corrupt primary should be quarantined.");
    }

    [TestMethod]
    public void Load_WhenPrimaryIsLocked_DoesNotCrashAndReportsUnreadable()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);
        Assert.IsTrue(store.Save(new HighScoreEntry(321, 3, 1, Timestamp)).Succeeded);

        using (new FileStream(directory.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var result = store.Load();
            Assert.AreEqual(HighScoreLoadStatus.Unreadable, result.Status);
            Assert.IsNull(result.Entry);
        }
    }

    [TestMethod]
    public void Save_WhenTargetIsLocked_ReturnsFailureInsteadOfThrowing()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);
        Assert.IsTrue(store.Save(new HighScoreEntry(100, 1, 1, Timestamp)).Succeeded);

        HighScoreSaveResult result;
        using (new FileStream(directory.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = store.Save(new HighScoreEntry(999, 9, 1, Timestamp));
        }

        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual(HighScoreSaveStatus.IoError, result.Status);
        Assert.AreEqual(100, store.Load().Entry!.Score, "The original valid score must survive a failed save.");
        Assert.IsFalse(Directory.EnumerateFiles(directory.Path, ".highscore-*.tmp").Any());
    }

    [TestMethod]
    public void Save_WhenExistingFileIsReadOnly_ReportsFailureAndPreservesIt()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);
        Assert.IsTrue(store.Save(new HighScoreEntry(100, 1, 1, Timestamp)).Succeeded);

        var original = File.ReadAllBytes(directory.FilePath);
        File.SetAttributes(directory.FilePath, FileAttributes.ReadOnly);
        HighScoreSaveResult result;
        try
        {
            result = store.Save(new HighScoreEntry(900, 9, 1, Timestamp));
        }
        finally
        {
            File.SetAttributes(directory.FilePath, FileAttributes.Normal);
        }

        Assert.IsFalse(result.Succeeded);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(directory.FilePath));
        Assert.AreEqual(100, store.Load().Entry!.Score);
    }

    [TestMethod]
    public void UnwritablePath_ReturnsFailureWithoutCrash()
    {
        using var directory = new TemporaryDirectory();
        var blocker = System.IO.Path.Combine(directory.Path, "not-a-directory");
        File.WriteAllText(blocker, "x");
        var store = new XmlHighScoreStore(System.IO.Path.Combine(blocker, "highscore.xml"));

        var load = store.Load();
        var save = store.Save(new HighScoreEntry(1, 0, 1, Timestamp));

        Assert.AreEqual(HighScoreLoadStatus.Missing, load.Status);
        Assert.IsFalse(save.Succeeded);
        Assert.IsTrue(save.Status is HighScoreSaveStatus.IoError or HighScoreSaveStatus.AccessDenied);
    }

    [TestMethod]
    public void Load_InvalidValue_IsTreatedAsCorrupt()
    {
        using var directory = new TemporaryDirectory();
        File.WriteAllText(
            directory.FilePath,
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><tetrisHighScore version=\"1\"><Score>-5</Score><Lines>1</Lines><Level>1</Level><AchievedAtUtc>2026-01-01T00:00:00.0000000+00:00</AchievedAtUtc></tetrisHighScore>");
        var store = new XmlHighScoreStore(directory.FilePath);

        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.Corrupt, result.Status);
        Assert.IsNull(result.Entry);
    }

    [TestMethod]
    public void Load_TooLargeFile_IsTreatedAsCorrupt()
    {
        using var directory = new TemporaryDirectory();
        File.WriteAllText(directory.FilePath, new string('x', 1024 * 1024 + 1));
        var store = new XmlHighScoreStore(directory.FilePath);

        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.Corrupt, result.Status);
    }

    [TestMethod]
    public void Load_OrphanBackup_IsUsed()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);
        Assert.IsTrue(store.Save(new HighScoreEntry(777, 7, 1, Timestamp)).Succeeded);
        File.Move(directory.FilePath, store.BackupPath);

        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.RecoveredFromBackup, result.Status);
        Assert.AreEqual(777, result.Entry!.Score);
    }

    [TestMethod]
    public void XmlSerializer_IsNotVulnerableToDtdExpansion()
    {
        using var directory = new TemporaryDirectory();
        File.WriteAllText(
            directory.FilePath,
            "<?xml version=\"1.0\"?><!DOCTYPE foo [<!ENTITY xxe SYSTEM \"file:///c:/windows/win.ini\">]><tetrisHighScore version=\"1\"><Score>1</Score><Lines>0</Lines><Level>1</Level><AchievedAtUtc>2026-01-01T00:00:00Z</AchievedAtUtc></tetrisHighScore>",
            Encoding.UTF8);
        var store = new XmlHighScoreStore(directory.FilePath);

        var result = store.Load();

        Assert.AreEqual(HighScoreLoadStatus.Corrupt, result.Status);
    }

    [TestMethod]
    public void InvalidSaveEntry_DoesNotTouchDisk()
    {
        using var directory = new TemporaryDirectory();
        var store = new XmlHighScoreStore(directory.FilePath);

        var result = store.Save(new HighScoreEntry(-1, 0, 1, Timestamp));

        Assert.AreEqual(HighScoreSaveStatus.InvalidEntry, result.Status);
        Assert.IsFalse(File.Exists(directory.FilePath));
    }
}
