using System.Numerics;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// The key that is being typed and what can be done with it, at the top of the left panel
/// </summary>
public class KeyInput(UIState uiState, Font font)
{
    public const int Bottom = Top + 2 * RowHeight + 3 * Padding;

    private const int Top = TopBar.Height;
    private const int RowHeight = 40;
    private const int Padding = 12;
    private const int Gap = 8;
    private const int LabelWidth = 46;

    public void Draw(int width, Action insert, Action delete, Action search)
    {
        DrawRectangle(0, Top, width, Bottom - Top, Palette.Bar);
        DrawLine(0, Bottom, width, Bottom, Palette.Line);

        var box = new Rectangle(Padding + LabelWidth, Top + Padding, width - 2 * Padding - LabelWidth, RowHeight);
        var empty = uiState.Input.Length == 0;

        DrawTextEx(font, "Key", new Vector2(Padding, box.Y + 11), 18, 1, Palette.QuietText);
        DrawRectangleRec(box, Palette.Background);
        DrawRectangleLinesEx(box, 1, Palette.Border);
        DrawTextEx(font, empty ? "Type a number" : uiState.Input, new Vector2(box.X + 10, box.Y + 10), 20, 1,
            empty ? Palette.QuietText : Palette.Text);

        var y = box.Y + RowHeight + Padding;
        var buttonWidth = (width - 2 * Padding - 2 * Gap) / 3;

        DrawButton(0, "Insert (Enter)", insert);
        DrawButton(1, "Delete (R)", delete);
        DrawButton(2, "Search (S)", search);

        void DrawButton(int column, string label, Action onClick) =>
            Button.Draw(uiState, new Rectangle(Padding + column * (buttonWidth + Gap), y, buttonWidth, RowHeight), label, 16, !empty, font, onClick);
    }
}
