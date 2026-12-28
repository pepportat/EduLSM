using Core.Engine;
using Core.SSTables.Structure;
using Raylib_cs;

namespace Main.Helpers;

public class CompactionVisualizerData
{
    public CompactionVisualizerData(CompactionResult result)
    {
        CompactedTables = result.Inputs.ToList();
        CompactionResultFileName = result.OutputFileName;
        KeySources = result.KeySources;
    }

    public List<SsTable> CompactedTables { get; }
    public string? CompactionResultFileName { get; }

    private Dictionary<int, string> KeySources { get; }

    public Color SsTableColor(SsTable ssTable) => ColorList.Colors[CompactedTables.IndexOf(ssTable)];

    public Color KeyColor(int key)
    {
        var keySource = KeySources[key];
        
        var sourceSsTable = CompactedTables.First(s => s.FileName == keySource);
        
        return SsTableColor(sourceSsTable);
    }
}