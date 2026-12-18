using Org.Libsdl.App;

namespace Veldrid.SDL3.Android;

public abstract class Sdl3AndroidActivity : SDLActivity
{
    protected override string[] GetLibraries() => ["SDL3"];
}
