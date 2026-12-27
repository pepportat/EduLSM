using System.Numerics;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// The bar behind the action button. It says what the button will do, or why it cannot be used yet.
/// </summary>
public static class ActionBar
{
    public const int Top = TopBar.Height;
    public const int Bottom = Top + Height;

    private const int Height = 60;

    private const int FontSize = 18;

    public static void Draw(int x, int width, string text, Color textColor, Font font)
    {
        DrawRectangle(x, Top, width, Height, Palette.Bar);
        DrawLine(x, Bottom, x + width, Bottom, Palette.Line);
        DrawTextEx(font, text, new Vector2(x + 10, Top + (Height - FontSize) / 2f), FontSize, 1, textColor);
    }
}
