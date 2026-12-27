using Core.Common;
using Core.Compaction;
using Core.Engine;
using Core.MemTables;
using Core.MemTables.RedBlackTree;
using Core.MemTables.SkipList;
using Main.Components;
using Main.Helpers;
using Main.Screens;
using Raylib_cs;

namespace Main;

/// <summary>
/// Creates the engine and the screens, and connects them
/// </summary>
public sealed class LsmApp : IDisposable
{
    private readonly UIState _uiState;
    private readonly LsmEngine _engine;
    private readonly MemTableScreen _memTableScreen;
    private readonly SsTableScreen _ssTableScreen;
    private readonly TopBar _topBar;

    public LsmApp(UIState uiState, ProgramOptions options, Font font)
    {
        var dataPath = Path.Combine(options.DataPath, FileConstants.DataDirectoryName);
        var recorder = new StepRecorder();

        _uiState = uiState;
        _engine = new LsmEngine(dataPath, options.MaxMemTableCount, CreateMemTable(options.MemTable, recorder), new TieredStrategy());

        // Opening the engine repeats every write in its log. Show the result, not each step again.
        recorder.KeepResultOnly($"Recovered keys from the log: {_engine.MemTableCount}");

        _memTableScreen = new MemTableScreen(uiState, _engine, recorder, font);
        _ssTableScreen = new SsTableScreen(uiState, _engine, dataPath, font);
        _topBar = new TopBar(uiState, _engine, font);
    }

    private static IMemTable CreateMemTable(MemTableKind kind, StepRecorder recorder) => kind switch
    {
        MemTableKind.RedBlackTree => new RedBlackTree(recorder),
        MemTableKind.SkipList => new SkipList(recorder),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public void Dispose() => _engine.Dispose();

    public void Draw()
    {
        switch (_uiState.CurrentTab)
        {
            case UITab.MemTable:
                _memTableScreen.Draw();
                break;
            case UITab.SSTable:
                _ssTableScreen.Draw();
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        _topBar.Draw();
    }
}
