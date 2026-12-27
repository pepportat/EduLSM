namespace Core.MemTables.VisualizerHelpers;

public interface IMemTableTrace
{
    void OnStep(MemTableStep step);
}
