using System.Numerics;
using Bogus;
using Core.Engine;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Core.MemTables.SkipList.VisualizerHelpers;
using Core.MemTables.VisualizerHelpers;
using Main.Components;
using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.CustomGridHelper;
using static Main.Helpers.CameraHelpers;
using static Raylib_cs.Raylib;
using static Raylib_cs.Raymath;

namespace Main.Screens;

public class MemTableScreen(UIState uiState, LsmEngine engine, StepRecorder recorder, Font font)
{
    private Camera2D _memTableCamera = new()
    {
        Offset = new Vector2(0, 30), // room for the log row
        Zoom = 1.0f
    };

    private Camera2D _leftPanelCamera = new()
    {
        Zoom = 1.0f
    };
    
    private List<MemTableStep> Steps => recorder.Steps;
    private readonly Faker _faker = new();
    private readonly TreeView _treeView = new(font);
    private readonly SkipListView _skipListView = new(font);
    private readonly LogView _logView = new(font);
    
    public void Draw()
    {
        if (IsMouseButtonDown(MouseButton.Left) && !CheckCollisionPointRec(GetMousePosition(), new Rectangle(0, 0, UIState.LeftPanelWidth, uiState.ScreenHeight)))
        {
           HandleCameraPan(ref _memTableCamera);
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
                HandleCameraZoom(ref _memTableCamera, wheel);
            }
        }

        HandleMemTableInput();

        BeginMode2D(_memTableCamera);
            Rlgl.PushMatrix();
                Rlgl.Translatef(1000, 2600, 0);
                Rlgl.Rotatef(90, 1, 0, 0);
                DrawGridCustom(200, 50, Color.DarkGray);
            Rlgl.PopMatrix();

            DrawSnapshot();
        EndMode2D();

        BeginMode2D(_leftPanelCamera);
            DrawLeftPanel(UIState.LeftPanelWidth, 20, 4);
        EndMode2D();

        _logView.Draw(engine.LogRecords, UIState.LeftPanelWidth + 10, uiState.ScreenWidth - UIState.LeftPanelWidth - 130);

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
    }

    private void DrawSnapshot()
    {
        if (!TryGetCurrentStep(out var currentStep))
        {
            return;
        }

        switch (currentStep.Snapshot)
        {
            case TreeSnapshot tree:
                _treeView.Draw(tree, currentStep, uiState.ScreenMiddleX, _memTableCamera);
                break;
            case SkipListSnapshot skipList:
                _skipListView.Draw(skipList, currentStep, _memTableCamera);
                break;
        }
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
}
