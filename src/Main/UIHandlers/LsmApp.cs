using Bogus;
using Core.Common;
using Core.Compaction;
using Core.Engine;
using Core.MemTables.RedBlackTree;
using Core.MemTables.RedBlackTree.VisualizerHelpers;
using Main.Helpers;
using Raylib_cs;

namespace Main.UIHandlers;

public partial class LsmApp
{
    public UIState UiState { get; private set; }
    public Font Font { get; set; }

    private readonly LsmEngine _engine;
    private readonly StepRecorder _recorder = new();
    private readonly string _dataPath;

    public LsmApp(UIState uiState, ProgramOptions programOptions)
    {
        UiState = uiState;
        SsTablesSearchResults = [];
        Faker = new Faker();
        _dataPath = Path.Combine(programOptions.DataPath, FileConstants.DataDirectoryName);
        _engine = new LsmEngine(_dataPath, programOptions.MaxMemTableCount, new RedBlackTree(_recorder), new TieredStrategy());
    }

    private void Search()
    {
        _recorder.Steps.Clear();
        var result = _engine.Get(int.Parse(UiState.Input));
        SsTablesSearchResults = result.Probes;
    }

    private bool TryGetCurrentStep(out MemTableStep step)
    {
        if (Steps.Count != 0)
        {
            step = Steps[UiState.CurrentStepIndex];
            return true;
        }
        
        step = null!;
        return false;
    }

    private void SetCurrentMouseCursor(MouseCursor? mouseCursor)
    {
        if (mouseCursor is null) return;
        
        UiState.CurrentMouseCursor = mouseCursor.Value;
    }
}