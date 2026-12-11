namespace Tetris.Core.Game;

/// <summary>
/// Immutable configuration values used by a game. The assignment's defaults are
/// 12 columns, 16 rows and the 100-points-per-line scoring rule.
/// </summary>
public sealed record GameConfig
{
    public int Columns { get; init; } = Board.StandardColumns;

    public int Rows { get; init; } = Board.StandardRows;

    public int StartingLevel { get; init; } = 1;

    public int LinesPerLevel { get; init; } = 10;

    public int MaxLevel { get; init; } = 99;

    public TimeSpan BaseGravityInterval { get; init; } = TimeSpan.FromMilliseconds(800);

    /// <summary>Gravity is multiplied by this value for every new level.</summary>
    public double GravityMultiplier { get; init; } = 0.82;

    public TimeSpan MinimumGravityInterval { get; init; } = TimeSpan.FromMilliseconds(70);

    /// <summary>Largest wall-clock delta accepted by one Advance call.</summary>
    public TimeSpan MaxFrameDelta { get; init; } = TimeSpan.FromMilliseconds(250);

    public int MaxGravityStepsPerAdvance { get; init; } = 64;

    public void Validate()
    {
        if (Columns is < 4 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(Columns));
        }

        if (Rows is < 4 or > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(Rows));
        }

        if (StartingLevel < 1 || MaxLevel < StartingLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(StartingLevel));
        }

        if (LinesPerLevel < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(LinesPerLevel));
        }

        if (BaseGravityInterval <= TimeSpan.Zero || MinimumGravityInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(BaseGravityInterval));
        }

        if (GravityMultiplier is <= 0 or >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(GravityMultiplier));
        }

        if (MinimumGravityInterval > BaseGravityInterval)
        {
            throw new ArgumentOutOfRangeException(nameof(MinimumGravityInterval));
        }

        if (MaxFrameDelta <= TimeSpan.Zero || MaxGravityStepsPerAdvance < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxFrameDelta));
        }
    }

    public int GetLevelForLines(int totalLines)
    {
        if (totalLines < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalLines));
        }

        var level = StartingLevel + (totalLines / LinesPerLevel);
        return Math.Min(level, MaxLevel);
    }

    public TimeSpan GetGravityInterval(int level)
    {
        var clampedLevel = Math.Clamp(level, 1, MaxLevel);
        var milliseconds = BaseGravityInterval.TotalMilliseconds *
                           Math.Pow(GravityMultiplier, clampedLevel - 1);
        milliseconds = Math.Max(milliseconds, MinimumGravityInterval.TotalMilliseconds);
        return TimeSpan.FromMilliseconds(milliseconds);
    }
}
