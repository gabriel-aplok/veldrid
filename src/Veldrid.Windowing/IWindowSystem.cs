using System;

namespace Veldrid.Windowing;

public interface IWindowSystem : IDisposable
{
    IWindow CreateWindow(WindowOptions options);
}
