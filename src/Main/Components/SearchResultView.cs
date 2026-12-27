using System.Numerics;
using Core.Engine;
using Core.SSTables;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Main.Components;

/// <summary>
/// Draws the answer of the last search, and what happened in the memtable and in each SSTable
/// </summary>
public class SearchResultView(Font font)
{
    private const int MaxTables = 8;
    private const int TitleSize = 20;
    private const int RowSize = 16;
    private const int RowHeight = 22;
    private const int ResultColumn = 110;

    private static readonly Color FoundColor = new(52, 211, 153, 255);
    private static readonly Color DeletedColor = new(248, 113, 113, 255);

    /// <returns>The height it takes</returns>
    public int Draw(LookupResult result, int x, int y)
    {
        var top = y;

        DrawTextEx(font, Title(result), new Vector2(x, y), TitleSize, 1, ColorOf(result, Color.Gold));
        y += TitleSize + 8;

        DrawRow("MemTable", MemTableText(result), result.InMemTable is not null);

        // Tier 3 is never compacted, so there can be many tables
        for (var i = 0; i < Math.Min(result.Probes.Count, MaxTables); i++)
        {
            var probe = result.Probes[i];
            var number = result.Probes.Take(i + 1).Count(p => p.Tier == probe.Tier);
            DrawRow($"Tier {probe.Tier}, #{number}", TableText(result, probe), probe == result.FoundIn);
        }

        if (result.Probes.Count > MaxTables)
        {
            DrawRow($"+{result.Probes.Count - MaxTables} more", "", false);
        }

        if (result.Probes.Count > 0)
        {
            DrawRow("Press Tab to see the tables", "", false);
        }

        return y + 10 - top;

        void DrawRow(string where, string what, bool isAnswer)
        {
            var color = isAnswer ? ColorOf(result, Color.White) : Color.Gray;
            DrawTextEx(font, where, new Vector2(x, y), RowSize, 1, color);
            DrawTextEx(font, what, new Vector2(x + ResultColumn, y), RowSize, 1, color);
            y += RowHeight;
        }
    }

    private static string Title(LookupResult result)
    {
        if (result.Newest is not { } entry)
        {
            return $"{result.Key}: not found";
        }

        var where = result.FoundIn is { } table ? $"tier {table.Tier}" : "the memtable";
        return $"{result.Key}: {(entry.IsTombStoned ? "deleted" : "found")} in {where}";
    }

    private static Color ColorOf(LookupResult result, Color missing)
    {
        if (result.Newest is not { } entry)
        {
            return missing;
        }

        return entry.IsTombStoned ? DeletedColor : FoundColor;
    }

    private static string MemTableText(LookupResult result) =>
        result.InMemTable is null ? "Not here" : AnswerText(result);

    private static string TableText(LookupResult result, SearchResult probe)
    {
        if (!probe.FoundInBloomFilter)
        {
            return "Skipped by bloom filter";
        }

        if (!probe.FoundInSparseIndex)
        {
            return "Skipped, below its first key";
        }

        if (probe.KeyValuePair is null)
        {
            return "Read, but not here";
        }

        return probe == result.FoundIn ? AnswerText(result) : "Older copy, ignored";
    }

    private static string AnswerText(LookupResult result) =>
        result.Value is null ? "Deleted here" : $"Found: {result.Value}";
}
