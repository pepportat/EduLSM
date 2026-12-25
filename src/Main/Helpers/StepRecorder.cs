using Core.MemTables.RedBlackTree.VisualizerHelpers;

namespace Main.Helpers;

/// <summary>
/// Collects the tree's steps so the screen can replay them
/// </summary>
public class StepRecorder : ITreeTrace
{
    public List<MemTableStep> Steps { get; } = [];

    public void OnStep(MemTableStep step) => Steps.Add(step);
}
