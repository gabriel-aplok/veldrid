using System.Diagnostics;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Widget;
using Veldrid.Hosting;
using Veldrid.SDL3;
using Veldrid.SDL3.Android;
using Veldrid.Windowing;

namespace Veldrid.AndroidSample;

[Activity(
    Label = "@string/app_name",
    MainLauncher = true,
    AlwaysRetainTaskState = true,
    LaunchMode = LaunchMode.SingleInstance,
    Exported = true,
    ConfigurationChanges =
        ConfigChanges.LayoutDirection | ConfigChanges.Locale | ConfigChanges.GrammaticalGender |
        ConfigChanges.FontScale | ConfigChanges.FontWeightAdjustment | ConfigChanges.Orientation |
        ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
        ConfigChanges.Navigation)]
public class MainActivity : Sdl3AndroidActivity
{
    private const string LogTag = "VeldridAndroidSample";
    private const string DefaultBackend = "vulkan";
    private const int GraphWidth = 96;
    private const int GraphHeight = 8;

    private readonly float[] _frameTimes = new float[GraphWidth];
    private readonly RgbaByte[] _frameGraph = new RgbaByte[GraphWidth * GraphHeight];
    private string _backend = DefaultBackend;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        _backend = Intent?.GetStringExtra("backend") ?? DefaultBackend;
        base.OnCreate(savedInstanceState);
        Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        Toast.MakeText(this, "Drag to orbit, pinch to zoom, tap to change palette.", ToastLength.Long)?.Show();
    }

    protected override void Main()
    {
        try
        {
            Run();
        }
        catch (Exception ex)
        {
            Log.Error(LogTag, ex.ToString());
        }
    }

    private void Run()
    {
        GraphicsBackend backend = _backend.Equals("opengl", StringComparison.OrdinalIgnoreCase)
            || _backend.Equals("opengles", StringComparison.OrdinalIgnoreCase)
                ? GraphicsBackend.OpenGLES
                : GraphicsBackend.Vulkan;

        using Sdl3WindowSystem windowSystem = new Sdl3WindowSystem();
        WindowOptions windowOptions = new WindowOptions
        {
            Title = "Veldrid Cube Demo",
            Width = 800,
            Height = 600,
            InitialState = WindowState.BorderlessFullScreen,
            FullscreenMode = WindowFullscreenMode.Borderless,
            Orientation = WindowOrientation.Landscape,
            ImmersiveMode = true,
            SafeAreaMode = WindowSafeAreaMode.Respect,
            Theme = WindowTheme.Dark,
            Resizable = true
        };

        GraphicsDeviceOptions deviceOptions = new GraphicsDeviceOptions(
            debug: false,
            swapchainDepthFormat: PixelFormat.R16_UNorm,
            syncToVerticalBlank: true);

        using VeldridHost host = VeldridHost.Create(
            windowSystem,
            windowOptions,
            deviceOptions,
            backend);

        IWindow window = host.Window;
        GraphicsDevice gd = host.GraphicsDevice;
        CommandList cl = gd.ResourceFactory.CreateCommandList();
        CubeDemoRenderer renderer = new CubeDemoRenderer();
        renderer.CreateDeviceObjects(gd);
        ConfigureDebugText(gd, window);
        Log.Info(
            LogTag,
            $"Created {gd.BackendType} device: {gd.DeviceName}, API {gd.ApiVersion}, window {window.Width}x{window.Height}");

        uint lastWidth = (uint)window.Width;
        uint lastHeight = (uint)window.Height;
        bool paused = false;
        bool recreateDevice = false;
        Stopwatch stopwatch = Stopwatch.StartNew();
        double previousSeconds = 0;
        float fps = 0f;
        float fpsAccumulator = 0f;
        int fpsFrames = 0;

        window.LifecycleChanged += lifecycle =>
        {
            Log.Info(LogTag, $"Lifecycle: {lifecycle}");
            switch (lifecycle)
            {
                case WindowLifecycleEvent.EnteringBackground:
                case WindowLifecycleEvent.EnteredBackground:
                    paused = true;
                    break;
                case WindowLifecycleEvent.EnteringForeground:
                case WindowLifecycleEvent.EnteredForeground:
                    paused = false;
                    recreateDevice = true;
                    break;
                case WindowLifecycleEvent.LowMemory:
                    Log.Warn(LogTag, "Low memory event.");
                    break;
            }
        };

        while (window.Exists)
        {
            WindowInputSnapshot snapshot = window.PumpEvents();
            if (!window.Exists)
            {
                break;
            }

            if (paused)
            {
                previousSeconds = stopwatch.Elapsed.TotalSeconds;
                Thread.Sleep(16);
                continue;
            }

            if (recreateDevice)
            {
                recreateDevice = false;
                gd.WaitForIdle();
                renderer.DestroyDeviceObjects();
                cl.Dispose();
                gd = host.RecreateGraphicsDevice(deviceOptions);
                cl = gd.ResourceFactory.CreateCommandList();
                renderer.CreateDeviceObjects(gd);
                ConfigureDebugText(gd, window);
                lastWidth = (uint)window.Width;
                lastHeight = (uint)window.Height;
                previousSeconds = stopwatch.Elapsed.TotalSeconds;
                Log.Info(
                    LogTag,
                    $"Recreated {gd.BackendType} device after resume: {gd.DeviceName}, window {window.Width}x{window.Height}");
            }

            int width = window.Width;
            int height = window.Height;
            if ((uint)width != lastWidth || (uint)height != lastHeight)
            {
                gd.ResizeMainWindow((uint)width, (uint)height);
                lastWidth = (uint)width;
                lastHeight = (uint)height;
                ConfigureDebugText(gd, window);
            }

            double now = stopwatch.Elapsed.TotalSeconds;
            float deltaSeconds = (float)(now - previousSeconds);
            previousSeconds = now;
            fpsAccumulator += deltaSeconds;
            fpsFrames++;
            if (fpsAccumulator >= 0.25f)
            {
                fps = fpsFrames / fpsAccumulator;
                fpsAccumulator = 0f;
                fpsFrames = 0;
            }

            UpdateFrameGraph(deltaSeconds);
            renderer.Update(gd, deltaSeconds, snapshot, width, height);
            gd.DebugText.Clear();
            gd.DebugText.Print(0, 0, 0x0f, $"Veldrid {gd.BackendType} | {fps:0} FPS");
            gd.DebugText.Print(0, 1, 0x0b, "Drag: orbit  Pinch: zoom  Tap: palette");
            gd.DebugText.Image(4, 24, GraphWidth, GraphHeight, _frameGraph);
            renderer.Render(gd, cl);
        }

        gd.WaitForIdle();
        renderer.DestroyDeviceObjects();
        cl.Dispose();
    }

    private static void ConfigureDebugText(GraphicsDevice gd, IWindow window)
    {
        Rectangle safeArea = window.SafeArea;
        int left = Math.Max(24, safeArea.X);
        int right = Math.Max(24, window.Width - safeArea.Right);
        int top = Math.Max(20, safeArea.Y);
        int bottom = Math.Max(20, window.Height - safeArea.Bottom);
        gd.DebugText.Scale = 2;
        gd.DebugText.Padding = new System.Numerics.Vector2(Math.Max(left, right), Math.Max(top, bottom));
    }

    private void UpdateFrameGraph(float deltaSeconds)
    {
        Array.Copy(_frameTimes, 1, _frameTimes, 0, GraphWidth - 1);
        _frameTimes[GraphWidth - 1] = Math.Clamp(deltaSeconds, 0f, 0.05f);

        for (int x = 0; x < GraphWidth; x++)
        {
            float frameTime = _frameTimes[x];
            int barHeight = (int)MathF.Ceiling(Math.Clamp(frameTime / 0.033f, 0f, 1f) * GraphHeight);
            RgbaByte barColor = frameTime > 0.025f
                ? new RgbaByte(255, 85, 85, 255)
                : frameTime > 0.017f
                    ? new RgbaByte(255, 255, 85, 255)
                    : new RgbaByte(85, 255, 85, 255);
            for (int y = 0; y < GraphHeight; y++)
            {
                bool filled = GraphHeight - 1 - y < barHeight;
                _frameGraph[y * GraphWidth + x] = filled
                    ? barColor
                    : new RgbaByte(0, 0, 0, 140);
            }
        }
    }
}
