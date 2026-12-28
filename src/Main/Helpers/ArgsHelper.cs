using System.CommandLine;

namespace Main.Helpers;

public class ProgramOptions
{
    public int MaxMemTableCount { get; set; }
    public required string DataPath { get; set; }
    public MemTableKind MemTable { get; set; }
}

public static class ArgsHelper
{
    private const int DefaultMemTableCount = 10;
    public const int MaxMemTableCount = 20;
    public const int MinMemTableCount = 10;
    
    public static ProgramOptions? ParseArgs(string[] args)
    {
        // DoNotVerify: a new Linux account does not have this folder yet, and the path would be empty
        var defaultDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        
        Option<int> maxMemTableCount = new("--max-count")
        {
            Description = $"Maximum count of the memtable. (min: {MinMemTableCount}, max: {MaxMemTableCount})",
            DefaultValueFactory = _ => DefaultMemTableCount,
        };
        maxMemTableCount.Validators.Add(result =>
        {
            // Text that is not a number already gets an error from the parser
            if (result.Tokens is [var token] && int.TryParse(token.Value, out var count) &&
                count is < MinMemTableCount or > MaxMemTableCount)
            {
                result.AddError($"Value must be between {MinMemTableCount} and {MaxMemTableCount}");
            }
        });
        
        Option<string> dataPath = new("--data-path")
        {
            Description = "Data directory for the SSTables.",
            DefaultValueFactory = _ => defaultDataPath
        };

        Option<MemTableKind> memTable = new("--memtable")
        {
            Description = "Data structure of the memtable.",
            DefaultValueFactory = _ => MemTableKind.RedBlackTree
        };
        memTable.Validators.Add(result =>
        {
            // The parser accepts any number as an enum value
            if (result.Tokens is [var token] && int.TryParse(token.Value, out _))
            {
                result.AddError($"Memtable must be {string.Join(" or ", Enum.GetNames<MemTableKind>())}");
            }
        });

        RootCommand rootCommand = new("LSM Engine")
        {
            maxMemTableCount,
            dataPath,
            memTable
        };

        var result = rootCommand.Parse(args);

        // Check for errors
        if (result.Errors.Count > 0)
        {
            foreach (var error in result.Errors)
                Console.WriteLine(error.Message);

            // Show help manually
            rootCommand.Parse("--help").Invoke();
            return null;
        }

        // Check if user explicitly asked for help
        if (result.Tokens.Any(t => t.Value is "--help" or "-h"))
        {
            rootCommand.Parse("--help").Invoke();
            return null;
        }
        
        return new ProgramOptions
        {
            MaxMemTableCount = result.GetValue(maxMemTableCount),
            DataPath = result.GetValue(dataPath)!,
            MemTable = result.GetValue(memTable)
        };
    }
}