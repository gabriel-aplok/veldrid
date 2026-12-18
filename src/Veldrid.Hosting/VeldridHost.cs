using System;
using Veldrid.Windowing;

namespace Veldrid.Hosting;

public sealed class VeldridHost : IDisposable
{
    private bool _disposed;
    private readonly GraphicsBackend _backend;

    public IWindow Window { get; }
    public GraphicsDevice GraphicsDevice { get; private set; }

    private VeldridHost(IWindow window, GraphicsDevice graphicsDevice, GraphicsBackend backend)
    {
        Window = window;
        GraphicsDevice = graphicsDevice;
        _backend = backend;
    }

    public static VeldridHost Create(
        IWindowSystem windowSystem,
        WindowOptions windowOptions,
        GraphicsDeviceOptions deviceOptions,
        GraphicsBackend? backend = null)
    {
        if (windowSystem is null)
        {
            throw new ArgumentNullException(nameof(windowSystem));
        }

        if (windowOptions is null)
        {
            throw new ArgumentNullException(nameof(windowOptions));
        }

        GraphicsBackend resolvedBackend = backend ?? GraphicsDevice.GetPlatformDefaultBackend();
        IWindow window = windowSystem.CreateWindow(windowOptions with { GraphicsBackend = resolvedBackend });
        try
        {
            GraphicsDevice graphicsDevice = GraphicsDeviceHost.Create(window, deviceOptions, resolvedBackend);
            return new VeldridHost(window, graphicsDevice, resolvedBackend);
        }
        catch
        {
            window.Dispose();
            throw;
        }
    }

    public static VeldridHost Attach(
        IWindow window,
        GraphicsDeviceOptions deviceOptions,
        GraphicsBackend? backend = null)
    {
        if (window is null)
        {
            throw new ArgumentNullException(nameof(window));
        }

        GraphicsBackend resolvedBackend = backend ?? GraphicsDevice.GetPlatformDefaultBackend();
        return new VeldridHost(
            window,
            GraphicsDeviceHost.Create(window, deviceOptions, resolvedBackend),
            resolvedBackend);
    }

    public GraphicsDevice RecreateGraphicsDevice(GraphicsDeviceOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GraphicsDevice.Dispose();
        GraphicsDevice = GraphicsDeviceHost.Create(Window, options, _backend);
        return GraphicsDevice;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GraphicsDevice.Dispose();
        Window.Dispose();
    }
}
