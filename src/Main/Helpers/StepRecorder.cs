using Core.MemTables.VisualizerHelpers;

namespace Main.Helpers;

/// <summary>
/// Collects the memtable's steps so the screen can replay them
/// </summary>
public class StepRecorder : IMemTableTrace
{
    public List<MemTableStep> Steps { get; } = [];

    public void OnStep(MemTableStep step) => Steps.Add(step);

    /// <summary>
    /// Replaces all steps with a single one that shows the memtable as it is now
    /// </summary>
    public void KeepResultOnly(string description)
    {
        if (Steps.Count == 0) return;

        var result = Steps[^1] with { Description = description, Key = null, Level = null };
        Steps.Clear();
        Steps.Add(result);
    }
}
