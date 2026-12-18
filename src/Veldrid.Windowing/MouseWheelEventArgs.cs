namespace Veldrid.Windowing;

public readonly struct MouseWheelEventArgs
{
    public MouseState State { get; }
    public float WheelDelta { get; }

    public MouseWheelEventArgs(MouseState state, float wheelDelta)
    {
        State = state;
        WheelDelta = wheelDelta;
    }
}
