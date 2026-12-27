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

    private static readonly Color NodeColor = new(30, 41, 59, 255);
    private static readonly Color EndColor = new(15, 23, 42, 255);

    public void Draw(SkipListSnapshot list, MemTableStep step, Camera2D camera)
    {
        // The head is column 0, then the nodes in key order, then the end
        var columns = list.Nodes.Select((n, i) => (n.Key, Column: i + 1)).ToDictionary(x => x.Key, x => x.Column);
        var endColumn = list.Nodes.Count + 1;

        for (var level = 0; level < list.Levels.Count; level++)
        {
            DrawBox(0, level, $"L{level}", NodeColor, Color.Gray);
            DrawBox(endColumn, level, "end", EndColor, Color.Gray);
        }

        foreach (var node in list.Nodes)
        {
            for (var level = 0; level < node.Height; level++)
            {
                // A new node is linked one level at a time. Until then the box stays empty.
                var linked = list.Levels[level].Contains(node.Key);
                DrawBox(columns[node.Key], level, linked ? $"{node.Key}" : "", linked ? NodeColor : Color.Blank, linked ? Color.White : Color.DarkGray);
            }

            if (node.IsTombstone)
            {
                var top = Box(columns[node.Key], node.Height - 1);
                DrawTextEx(font, "t", new Vector2(top.X + BoxWidth - 9, top.Y), 15, 2, Color.White);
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

        DrawHighlight(list, step, columns);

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
        DrawTextEx(font, text, position, FontSize * scale, scale, Color.White);
    }

    private static void DrawLink(int fromColumn, int toColumn, int level)
    {
        var from = Box(fromColumn, level);
        var to = Box(toColumn, level);
        var y = from.Y + BoxHeight / 2f;

        DrawLineEx(new Vector2(from.X + BoxWidth, y), new Vector2(to.X, y), 1.5f, Color.White);
        DrawLineEx(new Vector2(to.X - 6, y - 4), new Vector2(to.X, y), 1.5f, Color.White);
        DrawLineEx(new Vector2(to.X - 6, y + 4), new Vector2(to.X, y), 1.5f, Color.White);
    }

    /// <summary>
    /// Marks one box when the step is on a level, and the whole node when it is not
    /// </summary>
    private static void DrawHighlight(SkipListSnapshot list, MemTableStep step, Dictionary<int, int> columns)
    {
        if (step.Key is null && step.Level is null)
        {
            return;
        }

        var column = step.Key is null ? 0 : columns[step.Key.Value];
        var area = step.Level is not null
            ? Box(column, step.Level.Value)
            : Tower(column, list.Nodes.First(n => n.Key == step.Key).Height);

        DrawRectangleLinesEx(new Rectangle(area.X - 5, area.Y - 5, area.Width + 10, area.Height + 10), 4, GetStepNodeColor(step.Kind));
    }

    private void DrawValueOnHover(SkipListTower node, int column, Camera2D camera)
    {
        var tower = Tower(column, node.Height);

        if (CheckCollisionPointRec(GetScreenToWorld2D(GetMousePosition(), camera), tower))
        {
            DrawTextEx(font, node.Value, new Vector2(tower.X, BottomLevelY + BoxHeight + 10), 20, 2, Color.White);
        }
    }
}
