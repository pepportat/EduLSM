using System.Numerics;
using Bogus;
using Core.Engine;
using Core.MemTables.RedBlackTree;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Main.Components;
using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.CustomGridHelper;
using static Main.Helpers.StepColorHelper;
using static Main.Helpers.CameraHelpers;
using static Raylib_cs.Raylib;
using static Raylib_cs.Raymath;

namespace Main.Screens;

public class MemTableScreen(UIState uiState, LsmEngine engine, StepRecorder recorder, Font font)
{
    private Camera2D _treeCamera = new()
    {
        Zoom = 1.0f
    };

    private Camera2D _leftPanelCamera = new()
    {
        Zoom = 1.0f
    };
    
    private List<MemTableStep> Steps => recorder.Steps;
    private readonly Faker _faker = new();
    
    public void Draw()
    {
        if (IsMouseButtonDown(MouseButton.Left) && !CheckCollisionPointRec(GetMousePosition(), new Rectangle(0, 0, UIState.LeftPanelWidth, uiState.ScreenHeight)))
        {
           HandleCameraPan(ref _treeCamera);
        }

        float wheel = GetMouseWheelMove();
        if (wheel != 0)
        {
            if (CheckCollisionPointRec(GetMousePosition(), new Rectangle(0, 0, UIState.LeftPanelWidth, uiState.ScreenHeight)))
            {
                _leftPanelCamera.Offset.Y += wheel * 20;
                _leftPanelCamera.Offset.Y = Clamp(_leftPanelCamera.Offset.Y, -uiState.ScreenHeight, 0);
            }
            else
            {
                HandleCameraZoom(ref _treeCamera, wheel);
            }
        }

        HandleMemTableInput();

        BeginMode2D(_treeCamera);
            Rlgl.PushMatrix();
                Rlgl.Translatef(1000, 2600, 0);
                Rlgl.Rotatef(90, 1, 0, 0);
                DrawGridCustom(200, 50, Color.DarkGray);
            Rlgl.PopMatrix();

            DrawTreeArea();
        EndMode2D();

        BeginMode2D(_leftPanelCamera);
            DrawLeftPanel(UIState.LeftPanelWidth, 20, 4);
        EndMode2D();

        DrawFlushButton();

        if (TryGetCurrentStep(out var currentStep))
        {
            DrawTextEx(font, currentStep.Description, new Vector2(UIState.LeftPanelWidth + 10, 10), 20, 2, Color.White);
        }

        DrawTextEx(font,
            "LB - Pan | MW - Zoom | Enter - Insert | R - Remove | S - Search | Up/Down - Step selection",
            new Vector2(UIState.LeftPanelWidth + 10, uiState.ScreenHeight - 28), 18, 2, Color.Gray);
    }

    private void HandleMemTableInput()
    {
        int key = GetKeyPressed();
        char c = (char)key;
        
        // Check if more characters can be added
        if (c is >= '0' and <= '9' && (uiState.Input.Length < UIState.MaxInputChars))
        {
            uiState.Input += c;
        }
        
        if (IsKeyPressed(KeyboardKey.Backspace) && uiState.Input.Length > 0)
        {
            uiState.Input = uiState.Input[..^1];
        }
            
        if (IsKeyPressed(KeyboardKey.S) && uiState.Input.Length > 0)
        {
            Search();
            uiState.CurrentStepIndex = 0;
            uiState.Input = "";
        }
            
        if (IsKeyPressed(KeyboardKey.R) && uiState.Input.Length > 0)
        {
            if (engine.MemTableFull)
            {
                uiState.Input = "";
                return;
            }
            
            Steps.Clear();
            engine.Delete(int.Parse(uiState.Input));
            uiState.CurrentStepIndex = 0;
            uiState.Input = "";
        }

        if (IsKeyPressed(KeyboardKey.Up))
        {
            if (uiState.CurrentStepIndex > 0)
            {
                uiState.CurrentStepIndex--;
            }
        }
            
        if (IsKeyPressed(KeyboardKey.Down))
        {
            if (uiState.CurrentStepIndex < Steps.Count - 1)
            {
                uiState.CurrentStepIndex++;
            }
        }
        
        if (IsKeyPressed(KeyboardKey.Enter) && uiState.Input.Length > 0)
        {
            if (engine.MemTableFull)
            {
                uiState.Input = "";
                return;
            }

            var value = _faker.Random.Word();
            
            Steps.Clear();
            engine.Put(int.Parse(uiState.Input), value[..Math.Min(value.Length, 16)]);
            uiState.CurrentStepIndex = 0;
            uiState.Input = "";
        }
    }

    private void Search()
    {
        Steps.Clear();
        uiState.SearchResults = engine.Get(int.Parse(uiState.Input)).Probes;
    }

    private bool TryGetCurrentStep(out MemTableStep step)
    {
        if (Steps.Count != 0)
        {
            step = Steps[uiState.CurrentStepIndex];
            return true;
        }
        
        step = null!;
        return false;
    }

    private void DrawLeftPanel(int width, int fontSize = 16, int separatorHeight = 2)
    {
        BeginScissorMode(0, 0, width, uiState.ScreenHeight * 2);

            DrawRectangle(0, 0, width, uiState.ScreenHeight * 2, Color.Black);
            DrawRectangleLines(0, 0, width, uiState.ScreenHeight * 2, Color.White);
            DrawTextEx(font, $"Count: {engine.MemTableCount} - Max Count: {engine.MemTableLimit}", new Vector2(10, 10), fontSize, 2, Color.White);
            DrawTextEx(font, $"Input: {uiState.Input}", new Vector2(10, 10 + separatorHeight + fontSize), fontSize, 2, Color.White);

            for (var i = 0; i < Steps.Count; i++)
            {
                var step = Steps[i];

                int y = 10 + (i + 2) * (separatorHeight + fontSize);

                DrawTextEx(font, step.Description, new Vector2(10, y), fontSize, 2,
                    uiState.CurrentStepIndex == i ? Color.White : Color.Gray);
            }

        EndScissorMode();
        
        
        if (TryGetCurrentStep(out var currentStep))
        {
            if (currentStep is { Key: not null })
            {
                var layout = TreeLayout.Place(currentStep.Tree).OffsetLayout(UIState.LeftPanelWidth, uiState.ScreenMiddleX);
                
                if (layout.TryGetValue(currentStep.Key.Value, out var nodeCord))
                {
                    BeginMode2D(_treeCamera);
                        DrawRing(new Vector2((int)nodeCord.Position.X, (int)nodeCord.Position.Y), 28, 34, 0, 360, 24,
                            GetStepNodeColor(currentStep.Kind));
                    EndMode2D();
                }
            }
        }
    }

    private void DrawTreeArea()
    {
        if (TryGetCurrentStep(out var currentStep))
        {
            var layout = TreeLayout.Place(currentStep.Tree);
            
            DrawTreeInternal(layout.OffsetLayout(UIState.LeftPanelWidth, uiState.ScreenMiddleX));
        }
    }

    private void DrawTreeInternal(Dictionary<int, NodeSnapshot> layout)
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
            AddOnHoverForNodes(kv.Value, fontSize: 20);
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

    private void DrawFlushButton()
    {
        var mouseCursor = Button.DrawActionButton(
            uiState.ScreenWidth - 100 - 10,
            "Flush",
            0,
            engine.MemTableFull && engine.PendingCompaction is null,
            font,
            () =>
            {
                engine.Flush();
                Steps.Clear();
            }
        );
        
        uiState.SetCursor(mouseCursor);
    }
    
    private void AddOnHoverForNodes(NodeSnapshot node, int radius = 20, int fontSize = 10)
    {
        int circleX = (int)node.Position.X;
        int circleY = (int)node.Position.Y;

        var mousePos = GetMousePosition();
        var mouseWorldPos = GetScreenToWorld2D(mousePos, _treeCamera); // Convert mouse to world coords                                                                                                                                       
        if (CheckCollisionPointRec(mouseWorldPos, new Rectangle(circleX - radius, circleY - radius, radius * 2, radius * 2)))
        {
            DrawCircleLines(circleX, circleY, radius, Color.White);
            DrawTextEx(font, $"{node.Value}", new(circleX + 15, circleY - 30), fontSize, 2, Color.White);
        }
    }
}