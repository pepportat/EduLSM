using System.Numerics;
using Core.Compaction;
using Core.Engine;
using Main.Helpers;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// The bar above both screens: the two tabs, and the path a key takes from the log down to tier 3
/// </summary>
public class TopBar(UIState uiState, LsmEngine engine, Font font)
{
    public const int Height = 60;

    private const int TabPadding = 18;
    private const int TabFontSize = 20;
    private const int PathMargin = 10;
    private const int BoxHeight = 44;
    private const int BoxPadding = 10;
    private const int BoxFontSize = 16;

    /// <param name="Limit">How many fit before it is full, or null when there is no limit</param>
    private record Place(string Name, int Count, int? Limit, UITab Tab, bool HasAnswer = false)
    {
        public string Text => Limit is null ? $"{Name} - {Count}" : $"{Name} - {Count}/{Limit}";
    }

    public void Draw()
    {
        DrawRectangle(0, 0, uiState.ScreenWidth, Height, Palette.Bar);
        DrawLine(0, Height, uiState.ScreenWidth, Height, Palette.Line);

        DrawTabs();
        DrawPath();
    }

    private void DrawTabs()
    {
        var x = DrawTab("MemTable", UITab.MemTable, 0);
        x = DrawTab("SSTables", UITab.SSTable, x);

        DrawTextEx(font, "Tab key switches", new Vector2(x + 10, (Height - BoxFontSize) / 2f), BoxFontSize, 1, Palette.QuietText);
    }

    /// <returns>Where the next tab starts</returns>
    private int DrawTab(string label, UITab tab, int x)
    {
        var width = (int)MeasureTextEx(font, label, TabFontSize, 1).X + 2 * TabPadding;
        var active = uiState.CurrentTab == tab;
        var hovered = OpenOnClick(new Rectangle(x, 0, width, Height), tab);

        DrawTextEx(font, label, new Vector2(x + TabPadding, (Height - TabFontSize) / 2f), TabFontSize, 1,
            active || hovered ? Palette.Text : Palette.QuietText);

        if (active)
        {
            DrawRectangle(x, Height - 3, width, 3, Palette.Text);
        }

        return x + width;
    }

    private void DrawPath()
    {
        var search = uiState.LastSearch;

        Place[] places =
        [
            new("WAL", engine.LogRecords.Count, null, UITab.MemTable),
            new("MemTable", engine.MemTableCount, engine.MemTableLimit, UITab.MemTable, search?.InMemTable is not null),
            Tier(1, TieredStrategy.TablesPerMerge),
            Tier(2, TieredStrategy.TablesPerMerge),
            Tier(3, null)
        ];

        var widths = places.Select(p => (int)MeasureTextEx(font, p.Text, BoxFontSize, 1).X + 2 * BoxPadding).ToArray();

        // The arrows share the room that the boxes leave. The path always ends right above the action button.
        var room = uiState.ScreenWidth - UIState.LeftPanelWidth - 2 * PathMargin - widths.Sum();
        var arrowWidth = Math.Max(20, room / (places.Length - 1));
        var x = UIState.LeftPanelWidth + PathMargin + room % (places.Length - 1);

        for (var i = 0; i < places.Length; i++)
        {
            if (i > 0)
            {
                DrawArrow(x, arrowWidth);
                x += arrowWidth;
            }

            DrawPlace(places[i], x, widths[i]);
            x += widths[i];
        }

        Place Tier(int tier, int? limit) => new($"Tier {tier}", engine.Tables.Count(t => t.Tier == tier), limit,
            UITab.SSTable, search?.FoundIn?.Tier == tier);
    }

    private void DrawPlace(Place place, int x, int width)
    {
        var box = new Rectangle(x, (Height - BoxHeight) / 2f, width, BoxHeight);
        var active = uiState.CurrentTab == place.Tab;
        var hovered = OpenOnClick(box, place.Tab);
        var border = hovered ? Palette.Text : Palette.Border;

        // The place where the last search found its answer gets the color of that answer
        if (place.HasAnswer)
        {
            border = SearchResultView.ColorOf(uiState.LastSearch!, border);
        }

        DrawRectangleRec(box, active ? Palette.Node : Palette.Card);
        DrawRectangleLinesEx(box, place.HasAnswer ? 2 : 1, border);
        DrawTextEx(font, place.Text, new Vector2(x + BoxPadding, box.Y + (place.Limit is null ? 14 : 9)), BoxFontSize, 1, Palette.Text);

        if (place.Limit is { } limit)
        {
            DrawParts(place.Count, limit, x + BoxPadding, (int)box.Y + 31, width - 2 * BoxPadding);
        }
    }

    /// <summary>
    /// One short line for each key or table that fits. All of them turn amber when it is full.
    /// </summary>
    private static void DrawParts(int count, int limit, int x, int y, int width)
    {
        const int gap = 2;
        var step = (width + gap) / (float)limit;
        var color = count >= limit ? Palette.Warning : Palette.Text;

        for (var i = 0; i < limit; i++)
        {
            DrawRectangleRec(new Rectangle(x + i * step, y, step - gap, 4), i < count ? color : Palette.Line);
        }
    }

    private static void DrawArrow(int x, int width)
    {
        const int y = Height / 2;
        var end = x + width - 5;

        DrawLineEx(new Vector2(x + 5, y), new Vector2(end - 6, y), 2, Palette.Border);
        DrawTriangle(new Vector2(end - 7, y - 5), new Vector2(end - 7, y + 5), new Vector2(end, y), Palette.Border);
    }

    /// <returns>True when the mouse is over the area</returns>
    private bool OpenOnClick(Rectangle area, UITab tab)
    {
        if (!CheckCollisionPointRec(GetMousePosition(), area))
        {
            return false;
        }

        uiState.SetCursor(MouseCursor.PointingHand);

        if (IsMouseButtonPressed(MouseButton.Left))
        {
            uiState.CurrentTab = tab;
        }

        return true;
    }
}
