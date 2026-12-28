using Main.Helpers;
using Main.Screens;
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
        SetWindowMinSize(1150, 700); // the bars and the start screen do not fit in less
        SetExitKey(KeyboardKey.Null); // raylib closes the window on Escape by default
        var font = LoadFont(Path.Combine(AppContext.BaseDirectory, "resources", "Roboto-Medium.ttf"));
        SetTextureFilter(font.Texture, TextureFilter.Bilinear);

        // With arguments, the choices are already made. The start screen still shows when the folder cannot be opened.
        var setup = new SetupScreen(uiState, programOptions, font);
        var app = args.Length > 0 ? setup.Open() : null;
        
        SetTargetFPS(60);
        
        while (!WindowShouldClose())
        {
            uiState.UpdateScreenHeightAndWidth();
            
            SetMouseCursor(uiState.CurrentMouseCursor);
            uiState.CurrentMouseCursor = MouseCursor.Default; // Buttons set it again while hovered
            
            BeginDrawing();
                ClearBackground(Palette.Background);

                if (app is null)
                {
                    app = setup.Draw();
                }
                else
                {
                    uiState.SwitchTab();
                    app.Draw();
                }
            
            EndDrawing();
        }
        
        app?.Dispose();
        UnloadFont(font);
        CloseWindow();
    }
}
