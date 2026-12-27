using Core.Common;
using Core.Compaction;
using Core.Engine;
using Core.MemTables;
using Core.MemTables.RedBlackTree;
using Core.MemTables.SkipList;
using Main.Helpers;
using Main.Screens;
using Raylib_cs;

namespace Main;

/// <summary>
/// Creates the engine and the screens, and connects them
/// </summary>
public class LsmApp
{
    private readonly UIState _uiState;
    private readonly MemTableScreen _memTableScreen;
    private readonly SsTableScreen _ssTableScreen;

    public LsmApp(UIState uiState, ProgramOptions options, Font font)
    {
        var dataPath = Path.Combine(options.DataPath, FileConstants.DataDirectoryName);
        var recorder = new StepRecorder();
        var engine = new LsmEngine(dataPath, options.MaxMemTableCount, CreateMemTable(options.MemTable, recorder), new TieredStrategy());

        _uiState = uiState;
        _memTableScreen = new MemTableScreen(uiState, engine, recorder, font);
        _ssTableScreen = new SsTableScreen(uiState, engine, dataPath, font);
    }

    private static IMemTable CreateMemTable(MemTableKind kind, StepRecorder recorder) => kind switch
    {
        MemTableKind.RedBlackTree => new RedBlackTree(recorder),
        MemTableKind.SkipList => new SkipList(recorder),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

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
    }
}
