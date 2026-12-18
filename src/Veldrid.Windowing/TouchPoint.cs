using System.Numerics;

namespace Veldrid.Windowing;

public readonly struct TouchPoint
{
    public ulong DeviceId { get; }
    public ulong Id { get; }
    public Vector2 Position { get; }
    public Vector2 Delta { get; }
    public float Pressure { get; }

    public TouchPoint(ulong deviceId, ulong id, Vector2 position, Vector2 delta, float pressure)
    {
        DeviceId = deviceId;
        Id = id;
        Position = position;
        Delta = delta;
        Pressure = pressure;
    }
}
