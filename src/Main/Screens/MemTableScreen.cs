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
    private const int LineHeight = 26;

    private static readonly Camera2D StartCamera = new()
    {
        Offset = new Vector2(0, ActionBar.Bottom + 30), // room for the bars and the log row
        Zoom = 1.0f
    };

    private Camera2D _memTableCamera = StartCamera;

    private Camera2D _leftPanelCamera = new()
    {
        Zoom = 1.0f
    };
    
    private List<MemTableStep> Steps => recorder.Steps;
    private readonly Faker _faker = new();
    private readonly TreeView _treeView = new(font);
    private readonly SkipListView _skipListView = new(font);
    private readonly LogView _logView = new(font);
    private readonly KeyInput _keyInput = new(uiState, font);
    private readonly SearchResultView _searchResultView = new(font);
    private readonly StepPlayer _player = new(uiState, recorder, font);

    // The step the left panel last scrolled to
    private int _scrolledTo;

    // Where the list of steps ended when it was last drawn
    private int _stepsBottom;

    // The step the camera last moved to
    private MemTableStep? _followedStep;

    // Why the last insert or delete was refused, or empty
    private string[] _refusal = [];

    // The key in the box was refused. The next digit starts a new key.
    private bool _keyRefused;
    
    public void Draw()
    {
        HandleCamera(ref _memTableCamera, StartCamera, new Rectangle(UIState.LeftPanelWidth, ActionBar.Bottom,
            uiState.ScreenWidth - UIState.LeftPanelWidth, uiState.ScreenHeight - ActionBar.Bottom - UIState.FooterHeight));

        var wheel = GetMouseWheelMove();
        if (wheel != 0 && CheckCollisionPointRec(GetMousePosition(), new Rectangle(0, 0, UIState.LeftPanelWidth, uiState.ScreenHeight)))
        {
            _leftPanelCamera.Offset.Y += wheel * 20;
            var lowest = Math.Min(0, uiState.ScreenHeight - StepPlayer.Height - _stepsBottom);
            _leftPanelCamera.Offset.Y = Clamp(_leftPanelCamera.Offset.Y, lowest, 0);
        }

        HandleMemTableInput();
        _player.Update();
        FollowStep();

        BeginMode2D(_memTableCamera);
            Rlgl.PushMatrix();
                Rlgl.Translatef(1000, 2600, 0);
                Rlgl.Rotatef(90, 1, 0, 0);
                DrawGridCustom(200, 50, Palette.Grid);
            Rlgl.PopMatrix();

            DrawSnapshot();
        EndMode2D();

        BeginMode2D(_leftPanelCamera);
            DrawLeftPanel(UIState.LeftPanelWidth);
        EndMode2D();

        _keyInput.Draw(UIState.LeftPanelWidth, Insert, Delete, Search);
        _player.Draw(UIState.LeftPanelWidth);
        DrawLine(UIState.LeftPanelWidth, TopBar.Height, UIState.LeftPanelWidth, uiState.ScreenHeight, Palette.Line);

        _logView.Draw(engine.LogRecords, UIState.LeftPanelWidth + 10, uiState.ScreenWidth - UIState.LeftPanelWidth - 20);

        DrawFlushButton();

        if (TryGetCurrentStep(out var currentStep))
        {
            DrawTextEx(font, StepText(currentStep), new Vector2(UIState.LeftPanelWidth + 10, ActionBar.Bottom + 10), 20, 2, Palette.Text);
        }
        else if (engine.MemTableCount == 0)
        {
            DrawTextEx(font, "The memtable is empty. Type a key and press Enter to insert it.",
                new Vector2(UIState.LeftPanelWidth + 10, ActionBar.Bottom + 10), 18, 1, Palette.QuietText);
        }

        var footerY = uiState.ScreenHeight - UIState.FooterHeight;
        DrawRectangle(UIState.LeftPanelWidth, footerY, uiState.ScreenWidth - UIState.LeftPanelWidth, UIState.FooterHeight, Palette.Bar);
        DrawLine(UIState.LeftPanelWidth, footerY, uiState.ScreenWidth, footerY, Palette.Line);
        DrawTextEx(font,
            "Drag to pan. Wheel to zoom. Home resets the view. Hover a key for its value. Up and Down change the step.",
            new Vector2(UIState.LeftPanelWidth + 10, footerY + 8), 16, 1, Palette.QuietText);
    }

    private void HandleMemTableInput()
    {
        // Characters, not key codes, so the number pad works too. A frame can have more than one.
        for (var c = GetCharPressed(); c != 0; c = GetCharPressed())
        {
            if (c is < '0' or > '9') continue;

            if (_keyRefused)
            {
                uiState.Input = "";
                _keyRefused = false;
            }

            if (uiState.Input.Length >= UIState.MaxInputChars) continue;
            uiState.Input += (char)c;
            _refusal = [];
        }
        
        if ((IsKeyPressed(KeyboardKey.Backspace) || IsKeyPressedRepeat(KeyboardKey.Backspace)) && uiState.Input.Length > 0)
        {
            uiState.Input = uiState.Input[..^1];
            _refusal = [];
            _keyRefused = false;
        }
            
        if (uiState.Input.Length == 0) return;

        if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.KpEnter)) Insert();
        else if (IsKeyPressed(KeyboardKey.R)) Delete();
        else if (IsKeyPressed(KeyboardKey.S)) Search();
    }

    private void Insert()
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
        _leftPanelCamera.Offset.Y = 0;
        uiState.Input = "";
    }

    private void Delete()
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
        _leftPanelCamera.Offset.Y = 0;
        uiState.Input = "";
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
        _keyRefused = true;
        _leftPanelCamera.Offset.Y = 0;
    }

    private void Search()
    {
        _refusal = [];
        Steps.Clear();
        uiState.LastSearch = engine.Get(int.Parse(uiState.Input));
        _player.Restart();
        _leftPanelCamera.Offset.Y = 0;
        uiState.Input = "";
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

    /// <summary>
    /// The text above the canvas. When the memtable does not have the key, it also says which tier does.
    /// </summary>
    private string StepText(MemTableStep step)
    {
        if (step.Kind != StepKind.SearchMiss || uiState.LastSearch is not { FoundIn: { } table } search)
        {
            return step.Description;
        }

        return $"{step.Description}, but {(search.Value is null ? "deleted" : "found")} in tier {table.Tier} (press Tab)";
    }

    private void DrawLeftPanel(int width)
    {
        BeginScissorMode(0, 0, width, uiState.ScreenHeight * 2);

            DrawRectangle(0, 0, width, uiState.ScreenHeight * 2, Palette.Bar);

            var y = KeyInput.Bottom + 10;

            foreach (var line in _refusal)
            {
                DrawTextEx(font, line, new Vector2(12, y), 18, 1, Palette.Warning);
                y += LineHeight;
            }

            if (uiState.LastSearch is { } search)
            {
                y += 6 + _searchResultView.Draw(search, 12, y + 6);
            }

            for (var i = 0; i < Steps.Count; i++)
            {
                DrawStep(i, y, width);
                y += LineHeight;
            }

            _stepsBottom = y;

        EndScissorMode();
    }

    private void DrawStep(int index, int y, int width)
    {
        var active = _player.Index == index;
        var mouse = GetMousePosition();
        var row = new Rectangle(0, y + _leftPanelCamera.Offset.Y, width, LineHeight);

        if (active)
        {
            DrawRectangle(6, y, width - 12, LineHeight, Palette.Node);
        }

        DrawTextEx(font, Steps[index].Description, new Vector2(12, y + 4), 18, 1, active ? Palette.Text : Palette.QuietText);

        if (CheckCollisionPointRec(mouse, row) && mouse.Y > KeyInput.Bottom && !_player.IsMouseOver())
        {
            uiState.SetCursor(MouseCursor.PointingHand);
            if (IsMouseButtonPressed(MouseButton.Left)) _player.GoTo(index);
        }

        if (active && _scrolledTo != index)
        {
            // The first step scrolls to the top, so the search result shows too
            ScrollTo(index == 0 ? KeyInput.Bottom : y, y + LineHeight);
            _scrolledTo = index;
        }
    }

    /// <summary>
    /// Moves the left panel just enough to show everything from top to bottom between the input and the player
    /// </summary>
    private void ScrollTo(int top, int bottom)
    {
        var offset = Math.Max(_leftPanelCamera.Offset.Y, KeyInput.Bottom - top);
        _leftPanelCamera.Offset.Y = Math.Min(offset, uiState.ScreenHeight - StepPlayer.Height - bottom);
    }

    /// <summary>
    /// Keeps the marked box of a long skip list in view. Only a new step moves the camera, so panning still works.
    /// </summary>
    private void FollowStep()
    {
        if (!TryGetCurrentStep(out var step) || ReferenceEquals(step, _followedStep))
        {
            return;
        }

        _followedStep = step;

        if (step.Snapshot is SkipListSnapshot skipList)
        {
            SkipListView.Follow(skipList, step, ref _memTableCamera, uiState.ScreenWidth);
        }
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
        var blocked = engine is { MemTableFull: true, PendingCompaction: not null };

        ActionBar.Draw(UIState.LeftPanelWidth, uiState.ScreenWidth - UIState.LeftPanelWidth, FlushText(),
            blocked ? Palette.Warning : Palette.Text, font);

        Button.DrawActionButton(
            uiState,
            "Flush",
            engine is { MemTableFull: true, PendingCompaction: null },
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
    }
}
