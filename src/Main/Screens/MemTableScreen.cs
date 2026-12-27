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
        Offset = new Vector2(0, ActionBar.Bottom + 30), // room for the bars and the log row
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
    private readonly SearchResultView _searchResultView = new(font);
    private readonly StepPlayer _player = new(uiState, recorder, font);

    // The step the left panel last scrolled to
    private int _scrolledTo;

    // Why the last insert or delete was refused, or empty
    private string[] _refusal = [];
    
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
        _player.Update();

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

        _player.Draw(UIState.LeftPanelWidth);

        _logView.Draw(engine.LogRecords, UIState.LeftPanelWidth + 10, uiState.ScreenWidth - UIState.LeftPanelWidth - 20);

        DrawFlushButton();

        if (TryGetCurrentStep(out var currentStep))
        {
            DrawTextEx(font, currentStep.Description, new Vector2(UIState.LeftPanelWidth + 10, ActionBar.Bottom + 10), 20, 2, Color.White);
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
            _refusal = [];
        }
        
        if (IsKeyPressed(KeyboardKey.Backspace) && uiState.Input.Length > 0)
        {
            uiState.Input = uiState.Input[..^1];
            _refusal = [];
        }
            
        if (IsKeyPressed(KeyboardKey.S) && uiState.Input.Length > 0)
        {
            Search();
            _player.Restart();
            uiState.Input = "";
        }
            
        if (IsKeyPressed(KeyboardKey.R) && uiState.Input.Length > 0)
        {
            if (engine.MemTableFull)
            {
                Refuse("deleted");
                return;
            }
            
            Steps.Clear();
            engine.Delete(int.Parse(uiState.Input));
            uiState.LastSearch = null;
            _player.Restart();
            uiState.Input = "";
        }

        if (IsKeyPressed(KeyboardKey.Enter) && uiState.Input.Length > 0)
        {
            if (engine.MemTableFull)
            {
                Refuse("inserted");
                return;
            }

            var value = _faker.Random.Word();
            
            Steps.Clear();
            engine.Put(int.Parse(uiState.Input), value[..Math.Min(value.Length, 16)]);
            uiState.LastSearch = null;
            _player.Restart();
            uiState.Input = "";
        }
    }

    /// <summary>
    /// Says why nothing happened. The typed key stays, so it can be tried again after the flush.
    /// </summary>
    private void Refuse(string action)
    {
        var fix = engine.PendingCompaction is { } plan ? $"Compact tier {plan.Inputs[0].Tier}, then flush." : "Flush it first.";

        _refusal =
        [
            $"{uiState.Input} was not {action}.",
            $"The memtable is full. {fix}",
            "Your key is kept."
        ];
    }

    private void Search()
    {
        _refusal = [];
        Steps.Clear();
        uiState.LastSearch = engine.Get(int.Parse(uiState.Input));
    }

    private bool TryGetCurrentStep(out MemTableStep step)
    {
        if (Steps.Count != 0)
        {
            step = Steps[_player.Index];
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
            DrawTextEx(font, $"Count: {engine.MemTableCount} - Max Count: {engine.MemTableLimit}", new Vector2(10, TopBar.Height + 10), fontSize, 2, Color.White);
            DrawTextEx(font, $"Input: {uiState.Input}", new Vector2(10, TopBar.Height + 10 + separatorHeight + fontSize), fontSize, 2, Color.White);

            var y = TopBar.Height + 10 + 2 * (separatorHeight + fontSize);

            foreach (var line in _refusal)
            {
                DrawTextEx(font, line, new Vector2(10, y), 18, 1, Color.Gold);
                y += separatorHeight + fontSize;
            }

            if (uiState.LastSearch is { } search)
            {
                y += 6 + _searchResultView.Draw(search, 10, y + 6);
            }

            for (var i = 0; i < Steps.Count; i++)
            {
                var step = Steps[i];

                DrawTextEx(font, step.Description, new Vector2(10, y), fontSize, 2,
                    _player.Index == i ? Color.White : Color.Gray);

                var row = new Rectangle(0, y + _leftPanelCamera.Offset.Y, width, separatorHeight + fontSize);
                
                if (CheckCollisionPointRec(GetMousePosition(), row) && GetMousePosition().Y > TopBar.Height && !_player.IsMouseOver())
                {
                    uiState.SetCursor(MouseCursor.PointingHand);
                    if (IsMouseButtonPressed(MouseButton.Left)) _player.GoTo(i);
                }

                if (_player.Index == i && _scrolledTo != i)
                {
                    // The first step scrolls to the top, so the input shows too
                    ScrollTo(i == 0 ? TopBar.Height : y, y + separatorHeight + fontSize);
                    _scrolledTo = i;
                }

                y += separatorHeight + fontSize;
            }

        EndScissorMode();
    }

    /// <summary>
    /// Moves the left panel just enough to show everything from top to bottom between the top bar and the player
    /// </summary>
    private void ScrollTo(int top, int bottom)
    {
        var offset = Math.Max(_leftPanelCamera.Offset.Y, TopBar.Height - top);
        _leftPanelCamera.Offset.Y = Math.Min(offset, uiState.ScreenHeight - StepPlayer.Height - bottom);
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

    private string FlushText()
    {
        if (!engine.MemTableFull)
        {
            return $"{engine.MemTableCount} of {engine.MemTableLimit} keys. Flush opens at {engine.MemTableLimit}.";
        }

        return engine.PendingCompaction is { } plan
            ? $"Flush is blocked. Compact tier {plan.Inputs[0].Tier} first (press Tab)."
            : "The memtable is full. Flush writes it to tier 1.";
    }

    private void DrawFlushButton()
    {
        ActionBar.Draw(UIState.LeftPanelWidth, uiState.ScreenWidth - UIState.LeftPanelWidth, FlushText(), font);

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
                _player.Restart();
                _leftPanelCamera.Offset.Y = 0;
                _refusal = [];
                uiState.LastSearch = null;
            }
        );
        
        uiState.SetCursor(mouseCursor);
    }
}
