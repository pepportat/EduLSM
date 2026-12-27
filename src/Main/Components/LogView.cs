using System.Numerics;
using Core.Common;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// Draws the write-ahead log as a row of cells, oldest first: +5 is an insert of 5, -5 is a delete
/// </summary>
public class LogView(Font font)
{
    private const int Y = ActionBar.Height + 38;
    private const int Height = 34;
    private const int Padding = 5;
    private const int LabelWidth = 110;
    private const int EarlierWidth = 90;
    private const int CellWidth = 48;
    private const int CellStep = CellWidth + 4;
    private const int FontSize = 18;

    private static readonly Color RowColor = new(15, 23, 42, 255);
    private static readonly Color InsertColor = new(30, 41, 59, 255);
    private static readonly Color DeleteColor = new(190, 18, 60, 255);

    public void Draw(IReadOnlyList<Kvp> records, int x, int width)
    {
        DrawRectangle(x, Y, width, Height, RowColor);
        DrawTextEx(font, $"wal.log: {records.Count}", new Vector2(x + Padding, Y + 8), FontSize, 1, Color.White);

        // Overwriting a key adds a record but not a key, so the log can be much longer than the memtable
        var cellsX = x + LabelWidth;
        var shown = Math.Min(records.Count, FittingCells(width - LabelWidth));

        if (shown < records.Count)
        {
            cellsX += EarlierWidth;
            shown = FittingCells(width - LabelWidth - EarlierWidth);
            DrawTextEx(font, $"+{records.Count - shown} earlier", new Vector2(x + LabelWidth, Y + 8), FontSize, 1, Color.Gray);
        }

        for (var i = 0; i < shown; i++)
        {
            DrawCell(records[records.Count - shown + i], cellsX + i * CellStep);
        }
    }

    private static int FittingCells(int width) => Math.Max(0, width / CellStep);

    private void DrawCell(Kvp record, int x)
    {
        var cell = new Rectangle(x, Y + Padding, CellWidth, Height - 2 * Padding);
        DrawRectangleRec(cell, record.IsTombStoned ? DeleteColor : InsertColor);
        DrawRectangleLinesEx(cell, 1, Color.Gray);

        // Long keys get a smaller font, so they stay inside the cell
        var text = $"{(record.IsTombStoned ? "-" : "+")}{record.Key}";
        var size = MeasureTextEx(font, text, FontSize, 1);
        var scale = Math.Min(1, (CellWidth - 6) / size.X);
        var position = new Vector2(cell.X + (cell.Width - size.X * scale) / 2, cell.Y + (cell.Height - size.Y * scale) / 2);
        DrawTextEx(font, text, position, FontSize * scale, scale, Color.White);

        if (CheckCollisionPointRec(GetMousePosition(), cell))
        {
            DrawTextEx(font, record.Value, new Vector2(cell.X, Y + Height + 4), 20, 2, Color.White);
        }
    }
}
