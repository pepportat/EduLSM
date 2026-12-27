using System.Numerics;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

public static class Tooltip
{
    private const int FontSize = 16;
    private const int Padding = 6;

    public static void Draw(string text, float x, float y, Font font)
    {
        var size = MeasureTextEx(font, text, FontSize, 1);

        DrawRectangleRec(new Rectangle(x, y, size.X + 2 * Padding, size.Y + 2 * Padding), Palette.Text);
        DrawTextEx(font, text, new Vector2(x + Padding, y + Padding), FontSize, 1, Palette.DarkText);
    }
}
