namespace Tetris.Core.Game;

public interface IPieceGenerator
{
    TetrominoType Next();
}

/// <summary>
/// A deterministic seven-bag source: every permutation of the seven pieces is
/// emitted once before a new shuffle starts. A seed makes a game reproducible.
/// </summary>
public sealed class SevenBagGenerator : IPieceGenerator
{
    private readonly Random _random;
    private readonly TetrominoType[] _bag = new TetrominoType[7];
    private int _cursor = 7;

    public SevenBagGenerator(int? seed = null)
    {
        _random = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    public TetrominoType Next()
    {
        if (_cursor >= _bag.Length)
        {
            Refill();
        }

        return _bag[_cursor++];
    }

    private void Refill()
    {
        var cursor = 0;
        foreach (var type in TetrominoCatalog.All)
        {
            _bag[cursor++] = type;
        }

        for (var i = _bag.Length - 1; i > 0; i--)
        {
            var j = _random.Next(i + 1);
            (_bag[i], _bag[j]) = (_bag[j], _bag[i]);
        }

        _cursor = 0;
    }
}
