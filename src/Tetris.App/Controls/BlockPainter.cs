using System.Windows;
using System.Windows.Media;
using Tetris.Core.Game;

namespace Tetris.App.Controls;

internal static class BlockPainter
{
    private static readonly Dictionary<TetrominoType, Color> Colors = new()
    {
        [TetrominoType.I] = (Color)ColorConverter.ConvertFromString("#45D8E8"),
        [TetrominoType.O] = (Color)ColorConverter.ConvertFromString("#F2CF63"),
        [TetrominoType.T] = (Color)ColorConverter.ConvertFromString("#B492FF"),
        [TetrominoType.S] = (Color)ColorConverter.ConvertFromString("#54D68D"),
        [TetrominoType.Z] = (Color)ColorConverter.ConvertFromString("#FF6479"),
        [TetrominoType.J] = (Color)ColorConverter.ConvertFromString("#5B93FF"),
        [TetrominoType.L] = (Color)ColorConverter.ConvertFromString("#FFA45B"),
    };

    private static readonly Dictionary<TetrominoType, LinearGradientBrush> Fills = new();
    private static readonly Dictionary<TetrominoType, Brush> GhostFills = new();
    private static readonly Dictionary<TetrominoType, Pen> GhostPens = new();
    private static readonly Dictionary<TetrominoType, Pen> BlockPens = new();
    private static readonly Brush Highlight = Freeze(new SolidColorBrush(Color.FromArgb(62, 255, 255, 255)));
    private static readonly Brush TopGloss = Freeze(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)));
    private static readonly Brush ActiveGlow = Freeze(new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)));

    static BlockPainter()
    {
        foreach (var type in TetrominoCatalog.All)
        {
            var baseColor = Colors[type];
            var lighter = Lighten(baseColor, 0.28);
            var darker = Darken(baseColor, 0.20);
            var brush = new LinearGradientBrush(lighter, darker, new Point(0.15, 0), new Point(0.85, 1));
            brush.Freeze();
            Fills[type] = brush;

            var ghost = new SolidColorBrush(Color.FromArgb(36, baseColor.R, baseColor.G, baseColor.B));
            ghost.Freeze();
            GhostFills[type] = ghost;

            var ghostPen = new Pen(new SolidColorBrush(Color.FromArgb(130, baseColor.R, baseColor.G, baseColor.B)), 1.4)
            {
                DashStyle = new DashStyle([2.2, 2.2], 0),
            };
            ghostPen.Freeze();
            GhostPens[type] = ghostPen;

            var blockPen = new Pen(new SolidColorBrush(Color.FromArgb(100, 0, 0, 0)), 1);
            blockPen.Freeze();
            BlockPens[type] = blockPen;
        }
    }

    public static void Draw(DrawingContext dc, Rect rect, TetrominoType type, bool active = false, bool ghost = false)
    {
        if (rect.Width < 2 || rect.Height < 2 || !double.IsFinite(rect.Width) || !double.IsFinite(rect.Height))
        {
            return;
        }

        var inset = Math.Max(1.1, rect.Width * 0.075);
        var body = new Rect(
            rect.X + inset,
            rect.Y + inset,
            Math.Max(1, rect.Width - (inset * 2)),
            Math.Max(1, rect.Height - (inset * 2)));
        var radius = Math.Max(2.0, body.Width * 0.20);

        if (ghost)
        {
            dc.DrawRoundedRectangle(GhostFills[type], GhostPens[type], body, radius, radius);
            return;
        }

        if (active)
        {
            var glow = new Rect(body.X - 2, body.Y - 2, body.Width + 4, body.Height + 4);
            dc.DrawRoundedRectangle(ActiveGlow, null, glow, radius + 2, radius + 2);
        }

        dc.DrawRoundedRectangle(Fills[type], BlockPens[type], body, radius, radius);

        var glossHeight = Math.Max(1.0, body.Height * 0.28);
        var gloss = new Rect(body.X + inset, body.Y + inset, Math.Max(1, body.Width - (inset * 2)), glossHeight);
        dc.DrawRoundedRectangle(Highlight, null, gloss, radius * 0.7, radius * 0.7);
        var topLine = new Rect(body.X + inset, body.Y + inset, Math.Max(1, body.Width - (inset * 2)), Math.Max(1, body.Height * 0.08));
        dc.DrawRoundedRectangle(TopGloss, null, topLine, radius * 0.5, radius * 0.5);
    }

    private static Color Lighten(Color color, double amount) => Color.FromArgb(
        color.A,
        (byte)Math.Clamp(color.R + ((255 - color.R) * amount), 0, 255),
        (byte)Math.Clamp(color.G + ((255 - color.G) * amount), 0, 255),
        (byte)Math.Clamp(color.B + ((255 - color.B) * amount), 0, 255));

    private static Color Darken(Color color, double amount) => Color.FromArgb(
        color.A,
        (byte)Math.Clamp(color.R * (1 - amount), 0, 255),
        (byte)Math.Clamp(color.G * (1 - amount), 0, 255),
        (byte)Math.Clamp(color.B * (1 - amount), 0, 255));

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
