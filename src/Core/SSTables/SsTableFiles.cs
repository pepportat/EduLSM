using System.Globalization;
using System.Text.RegularExpressions;
using Core.Common;

namespace Core.SSTables;

public record SsTableFile(string FullPath, int Tier, DateTime WrittenAt);

/// <summary>
/// The only place that decides which files are SSTables and how they are ordered
/// </summary>
public static partial class SsTableFiles
{
    private const string TimeFormat = "yyyyMMddHHmmss";

    [GeneratedRegex(@"\At([123])_" + FileConstants.FileBaseName + @"_([0-9]{14})\z")]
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

    private static SsTableFile? Parse(string path)
    {
        var match = NamePattern().Match(Path.GetFileName(path));

        if (!match.Success || !DateTime.TryParseExact(match.Groups[2].Value, TimeFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var writtenAt))
        {
            return null;
        }

        return new SsTableFile(path, int.Parse(match.Groups[1].Value), writtenAt);
    }
}
