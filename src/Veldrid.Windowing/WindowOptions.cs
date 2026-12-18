namespace Veldrid.Windowing;

public sealed record WindowOptions
{
    public string Title { get; init; } = "Veldrid";
    public int X { get; init; } = WindowPosition.Centered;
    public int Y { get; init; } = WindowPosition.Centered;
    public int Width { get; init; } = 960;
    public int Height { get; init; } = 540;
    public WindowState InitialState { get; init; } = WindowState.Normal;
    public WindowFullscreenMode FullscreenMode { get; init; } = WindowFullscreenMode.Exclusive;
    public WindowOrientation Orientation { get; init; } = WindowOrientation.Any;
    public bool ImmersiveMode { get; init; }
    public WindowSafeAreaMode SafeAreaMode { get; init; } = WindowSafeAreaMode.Respect;
    public bool Resizable { get; init; } = true;
    public bool BorderVisible { get; init; } = true;
    public WindowTheme Theme { get; init; } = WindowTheme.System;
    public GraphicsBackend? GraphicsBackend { get; init; }
}
