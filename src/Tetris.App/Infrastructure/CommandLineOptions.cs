namespace Tetris.App.Infrastructure;

internal sealed record CommandLineOptions(
    string? DataDirectory,
    int? Seed,
    bool AiDemo,
    string? CaptureDirectory,
    bool SmokeTest)
{
    public static CommandLineOptions Parse(string[] args)
    {
        string? dataDir = null;
        int? seed = null;
        var aiDemo = false;
        string? captureDir = null;
        var smokeTest = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--data-dir" when i + 1 < args.Length:
                    dataDir = args[++i];
                    break;
                case "--seed" when i + 1 < args.Length:
                    if (int.TryParse(args[++i], out var parsedSeed))
                    {
                        seed = parsedSeed;
                    }

                    break;
                case "--ai-demo":
                    aiDemo = true;
                    break;
                case "--capture" when i + 1 < args.Length:
                    captureDir = args[++i];
                    break;
                case "--smoke-test":
                    smokeTest = true;
                    break;
            }
        }

        return new CommandLineOptions(dataDir, seed, aiDemo, captureDir, smokeTest);
    }
}
