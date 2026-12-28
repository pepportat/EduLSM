using System.Numerics;
using Core.MemTables.SkipList.VisualizerHelpers;
using Core.MemTables.VisualizerHelpers;
using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.StepColorHelper;
using static Raylib_cs.Raylib;

namespace Main.Components;

public class SkipListView(Font font)
{
    private const int StartX = UIState.LeftPanelWidth + 30;
    private const int BottomLevelY = 380;
    private const int BoxWidth = 44;
    private const int BoxHeight = 36;
    private const int ColumnWidth = BoxWidth + 18;
    private const int LevelHeight = BoxHeight + 20;
    private const int FontSize = 18;

    public void Draw(SkipListSnapshot list, MemTableStep step, Camera2D camera)
    {
        // The head is column 0, then the nodes in key order, then the end
        var columns = list.Nodes.Select((n, i) => (n.Key, Column: i + 1)).ToDictionary(x => x.Key, x => x.Column);
        var endColumn = list.Nodes.Count + 1;

        for (var level = 0; level < list.Levels.Count; level++)
        {
            DrawBox(0, level, $"L{level}", Palette.Node, Palette.Border);
            DrawBox(endColumn, level, "end", Palette.Card, Palette.Border);
        }

        foreach (var node in list.Nodes)
        {
            for (var level = 0; level < node.Height; level++)
            {
                // A new node is linked one level at a time. Until then the box stays empty.
                var linked = list.Levels[level].Contains(node.Key);
                var border = node.IsTombstone ? Palette.Deleted : Palette.QuietText;
                DrawBox(columns[node.Key], level, linked ? $"{node.Key}" : "", linked ? Palette.Node : Color.Blank, linked ? border : Palette.Line);
            }

            if (node.IsTombstone)
            {
                var bottom = Box(columns[node.Key], 0);
                DrawTextEx(font, "deleted", new Vector2(bottom.X, bottom.Y + BoxHeight + 4), 14, 1, Palette.Deleted);
            }
        }

        for (var level = 0; level < list.Levels.Count; level++)
        {
            var from = 0;
            foreach (var to in list.Levels[level].Select(key => columns[key]).Append(endColumn))
            {
                DrawLink(from, to, level);
                from = to;
            }
        }

        if (GetHighlight(list, step) is { } highlight)
        {
            DrawRectangleLinesEx(highlight, 3, GetStepNodeColor(step.Kind));
        }

        foreach (var node in list.Nodes)
        {
            DrawValueOnHover(node, columns[node.Key], camera);
        }
    }

    private static Rectangle Box(int column, int level) =>
        new(StartX + column * ColumnWidth, BottomLevelY - level * LevelHeight, BoxWidth, BoxHeight);

    private static Rectangle Tower(int column, int height)
    {
        var top = Box(column, height - 1);
        return top with { Height = (height - 1) * LevelHeight + BoxHeight };
    }

    private void DrawBox(int column, int level, string text, Color fill, Color border)
    {
        var box = Box(column, level);
        DrawRectangleRec(box, fill);
        DrawRectangleLinesEx(box, 1, border);

        // Long keys get a smaller font, so they stay inside the box
        var size = MeasureTextEx(font, text, FontSize, 1);
        var scale = Math.Min(1, (BoxWidth - 6) / Math.Max(size.X, 1));
        var position = new Vector2(box.X + (BoxWidth - size.X * scale) / 2, box.Y + (BoxHeight - size.Y * scale) / 2);
        DrawTextEx(font, text, position, FontSize * scale, scale, Palette.Text);
    }

    private static void DrawLink(int fromColumn, int toColumn, int level)
    {
        var from = Box(fromColumn, level);
        var to = Box(toColumn, level);
        var y = from.Y + BoxHeight / 2f;

        DrawLineEx(new Vector2(from.X + BoxWidth, y), new Vector2(to.X, y), 1.5f, Palette.QuietText);
        DrawLineEx(new Vector2(to.X - 6, y - 4), new Vector2(to.X, y), 1.5f, Palette.QuietText);
        DrawLineEx(new Vector2(to.X - 6, y + 4), new Vector2(to.X, y), 1.5f, Palette.QuietText);
    }

    /// <summary>
    /// Moves the camera sideways just enough to show the box that the step marks, and the one after it
    /// </summary>
    public static void Follow(SkipListSnapshot list, MemTableStep step, ref Camera2D camera, int screenWidth)
    {
        if (GetHighlight(list, step) is not { } highlight)
        {
            return;
        }

        var left = GetScreenToWorld2D(new Vector2(UIState.LeftPanelWidth, 0), camera).X;
        var right = GetScreenToWorld2D(new Vector2(screenWidth, 0), camera).X;

        var tooFarRight = highlight.X + highlight.Width + ColumnWidth + 10 - right;
        var tooFarLeft = left + 20 - highlight.X;

        if (tooFarLeft > 0) camera.Target.X -= tooFarLeft;
        else if (tooFarRight > 0) camera.Target.X += tooFarRight;
    }

    /// <returns>One box when the step is on a level, the whole node when it is not, or null when it marks nothing</returns>
    private static Rectangle? GetHighlight(SkipListSnapshot list, MemTableStep step)
    {
        if (step.Key is null && step.Level is null)
        {
            return null;
        }

        var column = step.Key is null ? 0 : list.Nodes.TakeWhile(n => n.Key != step.Key).Count() + 1;
        var area = step.Level is not null
            ? Box(column, step.Level.Value)
            : Tower(column, list.Nodes.First(n => n.Key == step.Key).Height);

        return new Rectangle(area.X - 5, area.Y - 5, area.Width + 10, area.Height + 10);
    }

    private void DrawValueOnHover(SkipListTower node, int column, Camera2D camera)
    {
        var tower = Tower(column, node.Height);

        if (CheckCollisionPointRec(GetScreenToWorld2D(GetMousePosition(), camera), tower))
        {
            Tooltip.Draw(node.IsTombstone ? "Deleted" : node.Value, tower.X, BottomLevelY + BoxHeight + 10, font);
        }
    }
}
