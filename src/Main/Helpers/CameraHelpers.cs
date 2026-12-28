using Raylib_cs;
using static Raylib_cs.Raylib;
using static Raylib_cs.Raymath;

namespace Main.Helpers;

public static class CameraHelpers
{
    /// <summary>
    /// Zooms and pans while the mouse is over the canvas. Home goes back to the start.
    /// </summary>
    public static void HandleCamera(ref Camera2D camera, Camera2D start, Rectangle canvas)
    {
        if (IsKeyPressed(KeyboardKey.Home))
        {
            camera = start;
        }

        if (!CheckCollisionPointRec(GetMousePosition(), canvas)) return;

        var wheel = GetMouseWheelMove();
        if (wheel != 0)
        {
            HandleCameraZoom(ref camera, wheel);
        }

        if (IsMouseButtonDown(MouseButton.Left))
        {
            HandleCameraPan(ref camera);
        }
    }

    private static void HandleCameraZoom(ref Camera2D camera, float delta, float zoomScale = 0.2f, float zoomMin = 0.1f, float zoomMax = 10.0f)
    {
        var mouseWorldPos = GetScreenToWorld2D(GetMousePosition(), camera);

        camera.Offset = GetMousePosition();

        camera.Target = mouseWorldPos;

        var scale = zoomScale * delta;
        camera.Zoom = Clamp((float)Math.Exp(Math.Log(camera.Zoom) + scale), zoomMin, zoomMax);
    }

    private static void HandleCameraPan(ref Camera2D camera)
    {
        var delta = GetMouseDelta();

        delta = Vector2Scale(delta, -1.0f / camera.Zoom);
        camera.Target = Vector2Add(camera.Target, delta);
    }
}