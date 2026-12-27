using Main.Helpers;
using Raylib_cs;
using static Main.Helpers.ArgsHelper;
using static Raylib_cs.Raylib;

namespace Main;

class Program
{
    private static void Main(string[] args)
    {
        var programOptions = ParseArgs(args);

        if (programOptions is null)
        {
            return;
        }
        
        var uiState = new UIState();
        
        SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.Msaa4xHint);
        InitWindow(uiState.ScreenWidth, uiState.ScreenHeight, "Edu LSM");
        var font = LoadFont(Path.Combine(AppContext.BaseDirectory, "resources", "Roboto-Medium.ttf"));
        SetTextureFilter(font.Texture, TextureFilter.Bilinear);
        using var app = OpenApp(uiState, programOptions, font);
        
        SetTargetFPS(60);
        
        while (app is not null && !WindowShouldClose())
        {
            uiState.UpdateScreenHeightAndWidth();
            uiState.SwitchTab();
            
            SetMouseCursor(uiState.CurrentMouseCursor);
            uiState.CurrentMouseCursor = MouseCursor.Default; // Buttons set it again while hovered
            
            BeginDrawing();
                ClearBackground(new Color(3, 7, 18, 255));

                app.Draw();
            
            EndDrawing();
        }
        
        UnloadFont(font);
        CloseWindow();
    }

    /// <summary>
    /// Returns null when the data folder cannot be opened, for example because another copy of the app is using it
    /// </summary>
    private static LsmApp? OpenApp(UIState uiState, ProgramOptions options, Font font)
    {
        try
        {
            return new LsmApp(uiState, options, font);
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            Console.WriteLine($"Could not open the data folder. {e.Message}");
            return null;
        }
    }
}
