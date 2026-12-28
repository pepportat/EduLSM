using System.Numerics;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

public static class Button
{
    private const int ActionWidth = 100;
    private const int ActionHeight = 40;

    /// <summary>
    /// The one important button of a screen, at the right end of the action bar
    /// </summary>
    public static void DrawActionButton(UIState uiState, string label, bool enabled, Font font, Action onClick)
    {
        var area = new Rectangle(uiState.ScreenWidth - ActionWidth - 10, ActionBar.Top + 10, ActionWidth, ActionHeight);
        Draw(uiState, area, label, 20, Palette.Action, enabled, font, onClick);
    }

    public static void Draw(UIState uiState, Rectangle area, string label, int fontSize, bool enabled, Font font, Action onClick) =>
        Draw(uiState, area, label, fontSize, Palette.Node, enabled, font, onClick);

    public static void Draw(UIState uiState, Rectangle area, string label, int fontSize, Color fill, bool enabled, Font font, Action onClick)
    {
        var hovered = CheckCollisionPointRec(GetMousePosition(), area);
        var size = MeasureTextEx(font, label, fontSize, 1);

        // A disabled button has no fill, so only the buttons that work look raised
        if (enabled) DrawRectangleRec(area, fill);
        DrawRectangleLinesEx(area, 1, !enabled ? Palette.Line : hovered ? Palette.Text : Palette.Border);
        DrawTextEx(font, label, new Vector2(area.X + (area.Width - size.X) / 2, area.Y + (area.Height - size.Y) / 2), fontSize, 1,
            enabled ? Palette.Text : Palette.QuietText);

        if (!hovered) return;

        uiState.SetCursor(enabled ? MouseCursor.PointingHand : MouseCursor.NotAllowed);

        if (enabled && IsMouseButtonPressed(MouseButton.Left))
        {
            onClick();
        }
    }
}
