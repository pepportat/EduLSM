using System.Numerics;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

public static class Tooltip
{
    private const int FontSize = 16;
    private const int Padding = 6;

    /// <param name="maxRight">Where it must end. A long text starts further to the left.</param>
    public static void Draw(string text, float x, float y, Font font, float maxRight = float.MaxValue)
    {
        var size = MeasureTextEx(font, text, FontSize, 1);
        var width = size.X + 2 * Padding;
        x = Math.Min(x, maxRight - width);

        DrawRectangleRec(new Rectangle(x, y, width, size.Y + 2 * Padding), Palette.Text);
        DrawTextEx(font, text, new Vector2(x + Padding, y + Padding), FontSize, 1, Palette.DarkText);
    }
}
