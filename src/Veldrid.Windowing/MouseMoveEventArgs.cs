using System.Numerics;

namespace Veldrid.Windowing;

public readonly struct MouseMoveEventArgs
{
    public MouseState State { get; }
    public Vector2 MousePosition { get; }

    public MouseMoveEventArgs(MouseState state, Vector2 mousePosition)
    {
        State = state;
        MousePosition = mousePosition;
    }
}
