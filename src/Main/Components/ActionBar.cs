using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// The bar behind the action button. It says what the button will do, or why it cannot be used yet.
/// </summary>
public static class ActionBar
{
    public const int Height = 60;

    private const int FontSize = 18;

    private static readonly Color BarColor = new(15, 23, 42, 255);

    public static void Draw(int x, int width, string text, Font font)
    {
        DrawRectangle(x, 0, width, Height, BarColor);
        DrawTextEx(font, text, new Vector2(x + 10, (Height - FontSize) / 2f), FontSize, 1, Color.White);
    }
}
