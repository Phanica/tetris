using Tetris.Core.Game;

namespace Tetris.Core.Tests;

[TestClass]
public sealed class GameConfigTests
{
    [TestMethod]
    public void Defaults_MatchTheAssignment()
    {
        var config = new GameConfig();
        config.Validate();

        Assert.AreEqual(12, config.Columns);
        Assert.AreEqual(16, config.Rows);
        Assert.AreEqual(1, config.StartingLevel);
        Assert.AreEqual(10, config.LinesPerLevel);
    }

    [TestMethod]
    public void Level_IncreasesEveryTenLinesAndIsCapped()
    {
        var config = new GameConfig();

        Assert.AreEqual(1, config.GetLevelForLines(0));
        Assert.AreEqual(1, config.GetLevelForLines(9));
        Assert.AreEqual(2, config.GetLevelForLines(10));
        Assert.AreEqual(3, config.GetLevelForLines(20));
        Assert.AreEqual(config.MaxLevel, config.GetLevelForLines(int.MaxValue));
    }

    [TestMethod]
    public void Gravity_DecreasesButNeverGoesBelowTheFloor()
    {
        var config = new GameConfig();

        var levelOne = config.GetGravityInterval(1);
        var levelTen = config.GetGravityInterval(10);
        var levelMax = config.GetGravityInterval(config.MaxLevel);

        Assert.IsTrue(levelTen < levelOne);
        Assert.IsTrue(levelMax >= config.MinimumGravityInterval);
        Assert.AreEqual(config.MinimumGravityInterval, levelMax);
    }

    [TestMethod]
    public void Validation_RejectsInvalidValues()
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new GameConfig { Columns = 3 }.Validate());
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new GameConfig { Rows = 0 }.Validate());
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new GameConfig { LinesPerLevel = 0 }.Validate());
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new GameConfig { GravityMultiplier = 1.2 }.Validate());
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => new GameConfig { BaseGravityInterval = TimeSpan.FromMilliseconds(50), MinimumGravityInterval = TimeSpan.FromMilliseconds(90) }.Validate());
    }
}
