using System.Numerics;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// Knows which step is shown, and plays the steps one after another. Its bar is at the bottom of the left panel.
/// </summary>
public class StepPlayer(UIState uiState, StepRecorder recorder, Font font)
{
    public const int Height = 92;

    private const int Padding = 10;
    private const int Gap = 8;
    private const int ButtonHeight = 40;
    private const int SmallButtonWidth = 50;
    private const int FontSize = 18;

    private static readonly (string Label, float SecondsPerStep)[] Speeds = [("1x", 0.8f), ("2x", 0.4f), ("0.5x", 1.6f)];

    private static readonly Color BarColor = new(15, 23, 42, 255);
    private static readonly Color ButtonColor = new(30, 41, 59, 255);
    private static readonly Color BorderColor = new(100, 116, 139, 255);

    private bool _playing;
    private int _speed;
    private float _secondsOnStep;

    public int Index { get; private set; }

    private int LastIndex => Math.Max(recorder.Steps.Count - 1, 0);

    /// <summary>
    /// Plays from the first step. Call it when there are new steps.
    /// </summary>
    public void Restart()
    {
        Index = 0;
        _secondsOnStep = 0;
        _playing = LastIndex > 0;
    }

    /// <summary>
    /// Shows one step and pauses there
    /// </summary>
    public void GoTo(int index)
    {
        Index = Math.Clamp(index, 0, LastIndex);
        _playing = false;
    }

    public bool IsMouseOver() => GetMousePosition().Y >= uiState.ScreenHeight - Height;

    public void Update()
    {
        if (IsKeyPressed(KeyboardKey.Up)) GoTo(Index - 1);
        if (IsKeyPressed(KeyboardKey.Down)) GoTo(Index + 1);
        if (IsKeyPressed(KeyboardKey.Space)) PlayOrPause();

        if (!_playing) return;

        _secondsOnStep += GetFrameTime();

        if (_secondsOnStep >= Speeds[_speed].SecondsPerStep)
        {
            _secondsOnStep = 0;
            Index++;
            _playing = Index < LastIndex;
        }
    }

    public void Draw(int width)
    {
        var top = uiState.ScreenHeight - Height;

        DrawRectangle(0, top, width, Height, BarColor);
        DrawLine(0, top, width, top, BorderColor);
        DrawProgress(width, top + 14);

        var y = top + Height - ButtonHeight - Padding;
        var speedX = width - Padding - SmallButtonWidth;
        var nextX = speedX - Gap - SmallButtonWidth;
        var playX = Padding + SmallButtonWidth + Gap;

        DrawButton(Padding, y, SmallButtonWidth, "<", Index > 0, () => GoTo(Index - 1));
        DrawButton(playX, y, nextX - Gap - playX, $"{PlayLabel()} (Space)", LastIndex > 0, PlayOrPause);
        DrawButton(nextX, y, SmallButtonWidth, ">", Index < LastIndex, () => GoTo(Index + 1));
        DrawButton(speedX, y, SmallButtonWidth, Speeds[_speed].Label, true, () => _speed = (_speed + 1) % Speeds.Length);
    }

    private string PlayLabel()
    {
        if (_playing) return "Pause";

        return LastIndex > 0 && Index == LastIndex ? "Replay" : "Play";
    }

    private void PlayOrPause()
    {
        if (_playing)
        {
            _playing = false;
        }
        else if (Index == LastIndex)
        {
            Restart();
        }
        else
        {
            _secondsOnStep = 0;
            _playing = true;
        }
    }

    private void DrawProgress(int width, int y)
    {
        var count = recorder.Steps.Count;
        var text = count == 0 ? "No steps" : $"{Index + 1} of {count}";
        var lineWidth = width - 2 * Padding - 80;

        DrawRectangle(Padding, y + 5, lineWidth, 4, ButtonColor);

        if (count > 0)
        {
            DrawRectangle(Padding, y + 5, lineWidth * (Index + 1) / count, 4, Color.White);
        }

        var textWidth = MeasureTextEx(font, text, 16, 1).X;
        DrawTextEx(font, text, new Vector2(width - Padding - textWidth, y), 16, 1, Color.LightGray);
    }

    private void DrawButton(int x, int y, int width, string label, bool enabled, Action onClick)
    {
        var rect = new Rectangle(x, y, width, ButtonHeight);
        var hovered = CheckCollisionPointRec(GetMousePosition(), rect);
        var size = MeasureTextEx(font, label, FontSize, 1);

        DrawRectangleRec(rect, ButtonColor);
        DrawRectangleLinesEx(rect, 1, hovered && enabled ? Color.White : BorderColor);
        DrawTextEx(font, label, new Vector2(x + (width - size.X) / 2, y + (ButtonHeight - size.Y) / 2), FontSize, 1,
            enabled ? Color.White : Color.Gray);

        if (!hovered) return;

        uiState.SetCursor(enabled ? MouseCursor.PointingHand : MouseCursor.NotAllowed);

        if (enabled && IsMouseButtonPressed(MouseButton.Left))
        {
            onClick();
        }
    }
}
