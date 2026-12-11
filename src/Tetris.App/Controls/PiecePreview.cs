using System.Windows;
using System.Windows.Media;
using Tetris.Core.Game;

namespace Tetris.App.Controls;

/// <summary>Renders the next-piece preview from a plain enum value.</summary>
public sealed class PiecePreview : FrameworkElement
{
    private static readonly Brush PlaceholderFill = Freeze(
        new SolidColorBrush(Color.FromArgb(16, 142, 163, 194)));
    private static readonly Pen PlaceholderPen = Freeze(new Pen(
        new SolidColorBrush(Color.FromArgb(52, 142, 163, 194)), 1));

    public static readonly DependencyProperty PieceProperty = DependencyProperty.Register(
        nameof(Piece),
        typeof(TetrominoType?),
        typeof(PiecePreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public TetrominoType? Piece
    {
        get => (TetrominoType?)GetValue(PieceProperty);
        set => SetValue(PieceProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (!double.IsFinite(ActualWidth) ||
            !double.IsFinite(ActualHeight) ||
            ActualWidth <= 4 ||
            ActualHeight <= 4)
        {
            return;
        }

        if (Piece is not { } type)
        {
            DrawPlaceholder(drawingContext);
            return;
        }

        var cells = TetrominoCatalog.GetCells(type, 0);
        var minX = int.MaxValue;
        var maxX = int.MinValue;
        var minY = int.MaxValue;
        var maxY = int.MinValue;
        foreach (var cell in cells)
        {
            minX = Math.Min(minX, cell.X);
            maxX = Math.Max(maxX, cell.X);
            minY = Math.Min(minY, cell.Y);
            maxY = Math.Max(maxY, cell.Y);
        }

        var shapeWidth = maxX - minX + 1;
        var shapeHeight = maxY - minY + 1;
        var cellSize = Math.Min(ActualWidth / (shapeWidth + 0.8), ActualHeight / (shapeHeight + 0.8));
        cellSize = Math.Min(cellSize, 34);
        var offsetX = (ActualWidth - (shapeWidth * cellSize)) / 2;
        var offsetY = (ActualHeight - (shapeHeight * cellSize)) / 2;

        foreach (var cell in cells)
        {
            var rect = new Rect(
                offsetX + ((cell.X - minX) * cellSize),
                offsetY + ((cell.Y - minY) * cellSize),
                cellSize,
                cellSize);
            BlockPainter.Draw(drawingContext, rect, type, active: true);
        }
    }

    private void DrawPlaceholder(DrawingContext drawingContext)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        var cell = size * 0.22;
        var gap = size * 0.07;
        var total = (cell * 2) + gap;
        var startX = (ActualWidth - total) / 2;
        var startY = (ActualHeight - total) / 2;
        for (var row = 0; row < 2; row++)
        {
            for (var column = 0; column < 2; column++)
            {
                var rect = new Rect(startX + (column * (cell + gap)), startY + (row * (cell + gap)), cell, cell);
                drawingContext.DrawRoundedRectangle(PlaceholderFill, PlaceholderPen, rect, cell * 0.22, cell * 0.22);
            }
        }
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
