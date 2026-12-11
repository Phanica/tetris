namespace Tetris.Core.Game;

/// <summary>Scoring is deliberately simple and fixed by the assignment: 100 per cleared line.</summary>
public static class ScoringRules
{
    public const long PointsPerLine = 100;

    public static long ScoreForLines(int clearedLines)
    {
        if (clearedLines < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(clearedLines));
        }

        return checked(clearedLines * PointsPerLine);
    }
}
