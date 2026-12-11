using System.Windows;
using System.Windows.Media;
using Tetris.Core.Game;

namespace Tetris.App.Controls;

/// <summary>
/// Pure visual renderer for a <see cref="GameState"/>. It only reads the state
/// snapshot and therefore can render live play, a clone or a replay identically.
/// </summary>
public sealed class BoardView : FrameworkElement
{
    public static readonly DependencyProperty GameProperty = DependencyProperty.Register(
        nameof(Game),
        typeof(GameState),
        typeof(BoardView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush BoardBackground = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#070D18")));
    private static readonly Brush EmptyCell = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0A1322")));
    private static readonly Pen CellStroke = Freeze(new Pen(
        new SolidColorBrush((Color)ColorConverter.ConvertFromString("#142139")), 0.7));
    private static readonly Pen BoardBorder = Freeze(new Pen(
        new SolidColorBrush((Color)ColorConverter.ConvertFromString("#233553")), 1.2));

    public GameState? Game
    {
        get => (GameState?)GetValue(GameProperty);
        set => SetValue(GameProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var state = Game;
        var columns = state?.Board.Columns ?? Board.StandardColumns;
        var rows = state?.Board.Rows ?? Board.StandardRows;
        var width = ActualWidth;
        var height = ActualHeight;
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 20 || height < 20)
        {
            return;
        }

        var padding = Math.Min(10, Math.Min(width, height) * 0.02);
        var cell = Math.Min((width - (padding * 2)) / columns, (height - (padding * 2)) / rows);
        if (!double.IsFinite(cell) || cell <= 0)
        {
            return;
        }

        var boardWidth = cell * columns;
        var boardHeight = cell * rows;
        var originX = (width - boardWidth) / 2;
        var originY = (height - boardHeight) / 2;
        var boardRect = new Rect(originX, originY, boardWidth, boardHeight);
        drawingContext.DrawRoundedRectangle(
            BoardBackground,
            BoardBorder,
            new Rect(boardRect.X - 4, boardRect.Y - 4, boardRect.Width + 8, boardRect.Height + 8),
            9,
            9);

        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var rect = CellRect(originX, originY, cell, row, column);
                drawingContext.DrawRoundedRectangle(EmptyCell, CellStroke, rect, 2.5, 2.5);
            }
        }

        if (state is null)
        {
            return;
        }

        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (state.Board.GetCell(row, column) is { } type)
                {
                    BlockPainter.Draw(drawingContext, CellRect(originX, originY, cell, row, column), type);
                }
            }
        }

        if (state.ActivePiece is { } active)
        {
            if (state.Status is GameStatus.Running or GameStatus.Paused)
            {
                var distance = CollisionDetector.GetDropDistance(state.Board, active);
                if (distance > 0)
                {
                    var ghost = active.Moved(0, distance);
                    foreach (var local in ghost.Cells)
                    {
                        BlockPainter.Draw(
                            drawingContext,
                            CellRect(originX, originY, cell, ghost.Y + local.Y, ghost.X + local.X),
                            ghost.Type,
                            ghost: true);
                    }
                }
            }

            foreach (var local in active.Cells)
            {
                var row = active.Y + local.Y;
                var column = active.X + local.X;
                if (state.Board.IsInside(row, column))
                {
                    BlockPainter.Draw(
                        drawingContext,
                        CellRect(originX, originY, cell, row, column),
                        active.Type,
                        active: true);
                }
            }
        }
    }

    private static Rect CellRect(double originX, double originY, double cell, int row, int column) =>
        new(originX + (column * cell), originY + (row * cell), cell, cell);

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
