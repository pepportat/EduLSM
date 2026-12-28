using System.Numerics;
using Core.MemTables.RedBlackTree;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Core.MemTables.VisualizerHelpers;
using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.StepColorHelper;
using static Raylib_cs.Raylib;

namespace Main.Components;

public class TreeView(Font font)
{
    public void Draw(TreeSnapshot tree, MemTableStep step, int screenMiddleX, Camera2D camera)
    {
        var layout = TreeLayout.Place(tree.Nodes).OffsetLayout(UIState.LeftPanelWidth, screenMiddleX);

        DrawTree(layout, camera);

        if (step.Key is not null && layout.TryGetValue(step.Key.Value, out var node))
        {
            DrawRing(new Vector2((int)node.Position.X, (int)node.Position.Y), 22, 28, 0, 360, 32, GetStepNodeColor(step.Kind));
        }
    }

    private void DrawTree(Dictionary<int, NodeSnapshot> layout, Camera2D camera)
    {
        foreach (var kv in layout.Where(node => node.Value.ParentKey is not null))
        {
            DrawEdges(kv.Value, layout);
        }

        foreach (var kv in layout)
        {
            DrawNode(kv.Value, fontSize: 20);
        }

        foreach (var kv in layout)
        {
            AddOnHoverForNodes(kv.Value, camera);
        }
    }

    private void DrawNode(NodeSnapshot node, int radius = 20, int fontSize = 10)
    {
        var nodeColor = node.Color == NodeColor.Black ? Palette.Node : Palette.RedNode;

        int circleX = (int)node.Position.X;
        int circleY = (int)node.Position.Y;

        DrawCircle(circleX, circleY, radius, nodeColor);
        DrawRing(new Vector2(circleX, circleY), radius - 1, radius, 0, 360, 32, node.IsTombstone ? Palette.Deleted : Palette.Border);

        // Long keys get a smaller font, so they stay inside the circle
        var fullWidth = MeasureTextEx(font, $"{node.Key}", fontSize, 2).X;
        var scale = Math.Min(1, (2 * radius - 2) / fullWidth);
        var textWidth = fullWidth * scale;

        DrawTextEx(font, $"{node.Key}", new(circleX - textWidth / 2f, circleY - fontSize * scale / 2f), fontSize * scale, 2 * scale,
            Palette.Text);

        if (node.IsTombstone)
        {
            DrawLineEx(new Vector2(circleX - textWidth / 2f - 2, circleY), new Vector2(circleX + textWidth / 2f + 2, circleY), 2 * scale, Palette.Text);

            var labelWidth = MeasureTextEx(font, "deleted", 14, 1).X;
            DrawTextEx(font, "deleted", new Vector2(circleX - labelWidth / 2f, circleY + radius + 3), 14, 1, Palette.Deleted);
        }
    }

    private void DrawEdges(NodeSnapshot node, Dictionary<int, NodeSnapshot> layout)
    {
        var start = node.Position;
        var end = layout[node.ParentKey!.Value].Position;

        DrawLineEx(
            start,
            end,
            1.5f,
            Palette.Border
        );
    }

    private void AddOnHoverForNodes(NodeSnapshot node, Camera2D camera, int radius = 20)
    {
        int circleX = (int)node.Position.X;
        int circleY = (int)node.Position.Y;

        var mousePos = GetMousePosition();
        var mouseWorldPos = GetScreenToWorld2D(mousePos, camera); // Convert mouse to world coords
        if (CheckCollisionPointRec(mouseWorldPos, new Rectangle(circleX - radius, circleY - radius, radius * 2, radius * 2)))
        {
            DrawCircleLines(circleX, circleY, radius, Palette.Text);
            Tooltip.Draw(node.IsTombstone ? "Deleted" : node.Value, circleX + 18, circleY - 40, font);
        }
    }
}
