using System;
using Veldrid.Windowing;

namespace Veldrid.SDL3;

public sealed class Sdl3WindowSystem : IWindowSystem
{
    private bool _disposed;

    public Sdl3WindowSystem()
    {
        Sdl3Runtime.Acquire();
    }

    public IWindow CreateWindow(WindowOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(options);

        if (options.Width <= 0 || options.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Window width and height must be positive.");
        }

        Sdl3Runtime.Acquire();
        try
        {
            return new Sdl3Window(options);
        }
        catch
        {
            Sdl3Runtime.Release();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Sdl3Runtime.Release();
    }
}
