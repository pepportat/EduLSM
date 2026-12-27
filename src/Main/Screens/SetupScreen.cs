using System.Numerics;
using Core.Common;
using Main.Components;
using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.ArgsHelper;
using static Raylib_cs.Raylib;

namespace Main.Screens;

/// <summary>
/// The first screen: picks the memtable, its size and the data folder, and says why a folder could not be opened
/// </summary>
public class SetupScreen(UIState uiState, ProgramOptions options, Font font)
{
    private const int PanelWidth = 640;
    private const int PanelHeight = 520; // without the error
    private const int Padding = 32;
    private const int ContentWidth = PanelWidth - 2 * Padding;
    private const int CardHeight = 100;
    private const int RowHeight = 40;
    private const int ErrorLineHeight = 22;
    private const int FontSize = 18;
    private const int SmallFontSize = 16;

    // What went wrong with the last try, or empty
    private List<string> _error = [];

    /// <returns>The app once it is opened, or null while the user is still choosing</returns>
    public LsmApp? Draw()
    {
        EditPath();

        var errorHeight = _error.Count == 0 ? 0 : _error.Count * ErrorLineHeight + 44;
        var height = PanelHeight + errorHeight;
        var panel = new Rectangle((uiState.ScreenWidth - PanelWidth) / 2, Math.Max(10, (uiState.ScreenHeight - height) / 2), PanelWidth, height);

        DrawRectangleRec(panel, Palette.Bar);
        DrawRectangleLinesEx(panel, 1, Palette.Line);

        var x = (int)panel.X + Padding;
        var y = (int)panel.Y + Padding;

        DrawText("EduLSM", x, y, 28, Palette.Text);
        y += 56;

        DrawText("Memtable", x, y, FontSize, Palette.QuietText);
        y += 28;

        const int cardWidth = (ContentWidth - 12) / 2;
        DrawCard(MemTableKind.RedBlackTree, "Red-black tree", x, y, cardWidth, DrawTreeIcon);
        DrawCard(MemTableKind.SkipList, "Skip list", x + cardWidth + 12, y, cardWidth, DrawSkipListIcon);
        y += CardHeight + 24;

        DrawSizeRow(x, y);
        y += RowHeight + 24;

        DrawPathRow(x, y);
        y += 140;

        if (_error.Count > 0)
        {
            DrawError(x, y, errorHeight - 20);
            y += errorHeight;
        }

        return DrawButtons(x, y);
    }

    /// <summary>
    /// Returns null when the data folder cannot be opened, and shows the reason on this screen
    /// </summary>
    public LsmApp? Open()
    {
        _error = [];

        try
        {
            return new LsmApp(uiState, options, font);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ShowError(e);
            return null;
        }
    }

    private void ShowError(Exception e)
    {
        if (IsInUse(e))
        {
            SetError("This data folder is already in use.",
                "If EduLSM is open in another window, close it and try again, or pick another folder.");
        }
        else if (e is InvalidDataException)
        {
            SetError("The data in this folder cannot be read.", $"{e.Message} Nothing was changed. Pick another folder.");
        }
        else
        {
            SetError("This data folder cannot be opened.", e.Message);
        }
    }

    // The system's code for "another process has this file open": Windows, Linux, macOS
    private static bool IsInUse(Exception e) => e.HResult is unchecked((int)0x80070020) or 11 or 35;

    private void SetError(string title, string details) => _error = [title, .. Wrap(details, ContentWidth - 28)];

    private void EditPath()
    {
        for (var c = GetCharPressed(); c != 0; c = GetCharPressed())
        {
            SetPath(options.DataPath + char.ConvertFromUtf32(c));
        }

        if ((IsKeyPressed(KeyboardKey.Backspace) || IsKeyPressedRepeat(KeyboardKey.Backspace)) && options.DataPath.Length > 0)
        {
            SetPath(options.DataPath[..^1]);
        }

        var control = IsKeyDown(KeyboardKey.LeftControl) || IsKeyDown(KeyboardKey.RightControl) ||
                      IsKeyDown(KeyboardKey.LeftSuper) || IsKeyDown(KeyboardKey.RightSuper);

        if (control && IsKeyPressed(KeyboardKey.V))
        {
            // "Copy as path" in Windows puts quotes around it
            SetPath(GetClipboardText_().Trim().Trim('"'));
        }

        if (IsFileDropped() && GetDroppedFiles() is [var dropped, ..])
        {
            SetPath(Directory.Exists(dropped) ? dropped : Path.GetDirectoryName(dropped) ?? "");
        }
    }

    private void SetPath(string path)
    {
        options.DataPath = path;
        _error = [];
    }

    private void DrawCard(MemTableKind kind, string label, int x, int y, int width, Action<int, int> drawIcon)
    {
        var selected = options.MemTable == kind;
        var area = new Rectangle(x, y, width, CardHeight);

        Button.Draw(uiState, area, "", FontSize, selected ? Palette.Node : Palette.Card, true, font, () => options.MemTable = kind);

        if (selected)
        {
            DrawRectangleLinesEx(area, 2, Palette.Text);
        }

        drawIcon(x + width / 2, y + 16);

        var labelWidth = MeasureTextEx(font, label, FontSize, 1).X;
        DrawText(label, x + (int)(width - labelWidth) / 2, y + 70, FontSize, Palette.Text);
    }

    private static void DrawTreeIcon(int middleX, int y)
    {
        var root = new Vector2(middleX, y + 9);

        foreach (var side in new[] { -24, 24 })
        {
            var child = new Vector2(middleX + side, y + 33);
            DrawLineEx(root, child, 2, Palette.QuietText);
            DrawCircleV(child, 9, Palette.RedNode);
        }

        DrawCircleV(root, 9, Palette.QuietText);
        DrawCircleV(root, 8, Palette.Node);
    }

    private static void DrawSkipListIcon(int middleX, int y)
    {
        DrawLevel(y + 8, [0, 2]);
        DrawLevel(y + 34, [0, 1, 2, 3]);

        void DrawLevel(int levelY, int[] columns)
        {
            DrawLineEx(new Vector2(middleX - 45, levelY), new Vector2(middleX + 45, levelY), 2, Palette.QuietText);

            foreach (var column in columns)
            {
                var box = new Rectangle(middleX - 45 + column * 25, levelY - 7, 16, 14);
                DrawRectangleRec(box, Palette.Node);
                DrawRectangleLinesEx(box, 1, Palette.QuietText);
            }
        }
    }

    private void DrawSizeRow(int x, int y)
    {
        DrawText("Memtable size", x, y, FontSize, Palette.QuietText);
        DrawText($"Flush opens at this many keys, from {MinMemTableCount} to {MaxMemTableCount}.", x, y + 24, SmallFontSize, Palette.QuietText);

        var right = x + ContentWidth;
        var count = $"{options.MaxMemTableCount}";
        var countWidth = MeasureTextEx(font, count, 22, 1).X;

        Button.Draw(uiState, new Rectangle(right - 140, y, RowHeight, RowHeight), "-", 22,
            options.MaxMemTableCount > MinMemTableCount, font, () => options.MaxMemTableCount--);

        DrawText(count, right - 70 - (int)countWidth / 2, y + 9, 22, Palette.Text);

        Button.Draw(uiState, new Rectangle(right - RowHeight, y, RowHeight, RowHeight), "+", 22,
            options.MaxMemTableCount < MaxMemTableCount, font, () => options.MaxMemTableCount++);
    }

    private void DrawPathRow(int x, int y)
    {
        DrawText("Data folder", x, y, FontSize, Palette.QuietText);

        var box = new Rectangle(x, y + 28, ContentWidth, RowHeight);
        DrawRectangleRec(box, Palette.Background);
        DrawRectangleLinesEx(box, 1, _error.Count > 0 ? Palette.Warning : Palette.Border);

        var cursor = GetTime() % 1 < 0.5 ? "|" : " ";
        DrawEndOf(options.DataPath + cursor, x + 10, y + 39, ContentWidth - 20, Palette.Text);

        DrawText("Type or paste a path, or drop a folder on the window.", x, y + 76, SmallFontSize, Palette.QuietText);
        DrawEndOf($"Files are kept in {Path.Combine(options.DataPath, FileConstants.DataDirectoryName)}", x, y + 98, ContentWidth, Palette.QuietText);
    }

    private void DrawError(int x, int y, int height)
    {
        var box = new Rectangle(x, y, ContentWidth, height);
        DrawRectangleRec(box, Palette.Background);
        DrawRectangleLinesEx(box, 1, Palette.Warning);

        for (var i = 0; i < _error.Count; i++)
        {
            DrawText(_error[i], x + 14, y + 13 + i * ErrorLineHeight, SmallFontSize, i == 0 ? Palette.Warning : Palette.Text);
        }
    }

    private LsmApp? DrawButtons(int x, int y)
    {
        LsmApp? app = null;

        Button.Draw(uiState, new Rectangle(x, y, 140, RowHeight), "Use defaults", SmallFontSize, true, font, UseDefaults);
        Button.Draw(uiState, new Rectangle(x + ContentWidth - 160, y, 160, RowHeight), _error.Count > 0 ? "Try again (Enter)" : "Open (Enter)",
            SmallFontSize, Palette.Action, true, font, OpenTypedPath);

        if (app is null && (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.KpEnter)))
        {
            OpenTypedPath();
        }

        return app;

        void OpenTypedPath()
        {
            // A path like "data" would depend on where the app was started from
            if (Path.IsPathFullyQualified(options.DataPath))
            {
                app = Open();
            }
            else
            {
                SetError("Type a full path first.", $"For example {ParseArgs([])!.DataPath}");
            }
        }
    }

    private void UseDefaults()
    {
        var defaults = ParseArgs([])!;

        options.MemTable = defaults.MemTable;
        options.MaxMemTableCount = defaults.MaxMemTableCount;
        SetPath(defaults.DataPath);
    }

    private void DrawText(string text, int x, int y, int size, Color color) =>
        DrawTextEx(font, text, new Vector2(x, y), size, 1, color);

    /// <summary>
    /// Draws one line. When it is too long, the start is cut off, because the end of a path says more.
    /// </summary>
    private void DrawEndOf(string text, int x, int y, int width, Color color)
    {
        var hidden = Math.Max(0, (int)MeasureTextEx(font, text, SmallFontSize, 1).X - width);

        BeginScissorMode(x, y, width, SmallFontSize + 4);
            DrawText(text, x - hidden, y, SmallFontSize, color);
        EndScissorMode();
    }

    /// <summary>
    /// Splits a text into lines, at a space when there is one
    /// </summary>
    private IEnumerable<string> Wrap(string text, int width)
    {
        while (text.Length > 0)
        {
            var length = text.Length;
            while (length > 1 && MeasureTextEx(font, text[..length], SmallFontSize, 1).X > width) length--;

            if (length < text.Length && text.LastIndexOf(' ', length) is > 0 and var space)
            {
                length = space + 1;
            }

            yield return text[..length];
            text = text[length..];
        }
    }
}
