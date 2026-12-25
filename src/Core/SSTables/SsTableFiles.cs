using System.Globalization;
using System.Text.RegularExpressions;
using Core.Common;

namespace Core.SSTables;

public record SsTableFile(string FullPath, int Tier, DateTime WrittenAt);

/// <summary>
/// The only place that decides which files are SSTables, how they are named and how they are ordered
/// </summary>
public static partial class SsTableFiles
{
    private const string TimeFormat = "yyyyMMddHHmmssfffffff";

    // 14 digits: names written before fractions of a second were added. 21 digits: current names.
    [GeneratedRegex(@"\At([123])_" + FileConstants.FileBaseName + @"_([0-9]{14}(?:[0-9]{7})?)\z")]
    private static partial Regex NamePattern();

    /// <summary>
    /// Lists the SSTables in search order: lowest tier first, newest file first within a tier
    /// </summary>
    public static List<SsTableFile> List(string directoryPath) =>
        Directory.EnumerateFiles(directoryPath)
            .Select(Parse)
            .OfType<SsTableFile>()
            .OrderBy(f => f.Tier)
            .ThenByDescending(f => f.WrittenAt)
            .ToList();

    /// <summary>
    /// Returns a path that sorts as the newest file in the tier, even after two quick writes or a clock change
    /// </summary>
    public static string NextPath(string directoryPath, int tier)
    {
        var writtenAt = DateTime.UtcNow;
        var newest = List(directoryPath).FirstOrDefault(f => f.Tier == tier);

        if (newest is not null && newest.WrittenAt >= writtenAt)
        {
            writtenAt = newest.WrittenAt.AddTicks(1);
        }

        var time = writtenAt.ToString(TimeFormat, CultureInfo.InvariantCulture);
        return Path.Combine(directoryPath, $"t{tier}_{FileConstants.FileBaseName}_{time}");
    }

    private static SsTableFile? Parse(string path)
    {
        var match = NamePattern().Match(Path.GetFileName(path));

        if (!match.Success || !DateTime.TryParseExact(match.Groups[2].Value.PadRight(TimeFormat.Length, '0'),
                TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var writtenAt))
        {
            return null;
        }

        return new SsTableFile(path, int.Parse(match.Groups[1].Value), writtenAt);
    }
}
