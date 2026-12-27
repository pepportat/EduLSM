using Core.MemTables.VisualizerHelpers;

namespace Core.Tests;

public class StepList : IMemTableTrace
{
    public List<MemTableStep> Steps { get; } = [];

    public void OnStep(MemTableStep step) => Steps.Add(step);
}
