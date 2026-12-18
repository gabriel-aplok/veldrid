using System.Numerics;

namespace Veldrid.Windowing;

public readonly struct PenEvent
{
    public uint DeviceId { get; }
    public PenPhase Phase { get; }
    public Vector2 Position { get; }
    public float Pressure { get; }
    public float XTilt { get; }
    public float YTilt { get; }
    public float Rotation { get; }
    public bool IsEraser { get; }
    public bool Down { get; }
    public byte Button { get; }
    public PenAxis Axis { get; }
    public float AxisValue { get; }

    public PenEvent(
        uint deviceId,
        PenPhase phase,
        Vector2 position,
        float pressure,
        float xTilt,
        float yTilt,
        float rotation,
        bool isEraser,
        bool down,
        byte button,
        PenAxis axis,
        float axisValue)
    {
        DeviceId = deviceId;
        Phase = phase;
        Position = position;
        Pressure = pressure;
        XTilt = xTilt;
        YTilt = yTilt;
        Rotation = rotation;
        IsEraser = isEraser;
        Down = down;
        Button = button;
        Axis = axis;
        AxisValue = axisValue;
    }
}
