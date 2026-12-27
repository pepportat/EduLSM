using Raylib_cs;

namespace Main.Helpers;

/// <summary>
/// The colors of the app. Each one has a single meaning on every screen.
/// </summary>
public static class Palette
{
    public static readonly Color Background = new(3, 7, 18, 255);
    public static readonly Color Grid = new(16, 23, 40, 255);
    public static readonly Color Bar = new(11, 17, 32, 255);
    public static readonly Color Card = new(15, 23, 42, 255);
    public static readonly Color Node = new(30, 41, 59, 255);
    public static readonly Color Line = new(51, 65, 85, 255);
    public static readonly Color Border = new(100, 116, 139, 255);

    public static readonly Color Text = new(241, 245, 249, 255);
    public static readonly Color QuietText = new(148, 163, 184, 255);
    public static readonly Color DarkText = Bar; // on a light background

    public static readonly Color Action = new(37, 99, 235, 255);
    public static readonly Color Found = new(52, 211, 153, 255);
    public static readonly Color Deleted = new(248, 113, 113, 255);
    public static readonly Color Warning = new(251, 191, 36, 255); // full, blocked, not found, or a bit that is off

    public static readonly Color RedNode = new(220, 38, 38, 255);
    public static readonly Color DeleteRecord = new(190, 18, 60, 255);
    public static readonly Color Bit = new(99, 102, 241, 255);
    public static readonly Color CheckedBit = new(45, 212, 191, 255);
}
