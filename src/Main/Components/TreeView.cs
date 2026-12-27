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
            DrawRing(new Vector2((int)node.Position.X, (int)node.Position.Y), 28, 34, 0, 360, 24, GetStepNodeColor(step.Kind));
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
            AddOnHoverForNodes(kv.Value, camera, fontSize: 20);
        }
    }

    private void DrawNode(NodeSnapshot node, int radius = 20, int fontSize = 10)
    {
        var nodeColor = node.Color == NodeColor.Black ? new Color(30, 41, 59, 255) : new Color(220, 38, 38, 255);

        int circleX = (int)node.Position.X;
        int circleY = (int)node.Position.Y;

        DrawCircle(circleX, circleY, radius, nodeColor);

        var textWidth = MeasureTextEx(font, $"{node.Key}", fontSize, 2).X;

        DrawTextEx(font, $"{node.Key}", new(circleX - textWidth / 2f, circleY - fontSize / 2f), fontSize, 2,
            Color.White);

        if (node.IsTombstone)
        {
            DrawTextEx(font, "t", new(circleX + 8, circleY - 20), 15, 2, Color.White);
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
            Color.White
        );
    }

    private void AddOnHoverForNodes(NodeSnapshot node, Camera2D camera, int radius = 20, int fontSize = 10)
    {
        int circleX = (int)node.Position.X;
        int circleY = (int)node.Position.Y;

        var mousePos = GetMousePosition();
        var mouseWorldPos = GetScreenToWorld2D(mousePos, camera); // Convert mouse to world coords
        if (CheckCollisionPointRec(mouseWorldPos, new Rectangle(circleX - radius, circleY - radius, radius * 2, radius * 2)))
        {
            DrawCircleLines(circleX, circleY, radius, Color.White);
            DrawTextEx(font, $"{node.Value}", new(circleX + 15, circleY - 30), fontSize, 2, Color.White);
        }
    }
}
