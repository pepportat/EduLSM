using Core.MemTables.VisualizerHelpers;

namespace Main.Helpers;

/// <summary>
/// Collects the memtable's steps so the screen can replay them
/// </summary>
public class StepRecorder : IMemTableTrace
{
    public List<MemTableStep> Steps { get; } = [];

    public void OnStep(MemTableStep step) => Steps.Add(step);
}
