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
        var app = new LsmApp(uiState, programOptions, font);
        
        SetTargetFPS(60);
        
        while (!WindowShouldClose())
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
}
