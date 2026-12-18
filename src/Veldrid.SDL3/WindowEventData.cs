using Sdl = global::SDL3.SDL;

namespace Veldrid.SDL3;

internal readonly struct WindowEventData
{
    public Sdl.EventType Type { get; init; }
    public int Int1 { get; init; }
    public int Int2 { get; init; }
    public float FloatX { get; init; }
    public float FloatY { get; init; }
    public float FloatXRel { get; init; }
    public float FloatYRel { get; init; }
    public float Pressure { get; init; }
    public byte Button { get; init; }
    public bool Down { get; init; }
    public bool Repeat { get; init; }
    public Sdl.Scancode Scancode { get; init; }
    public Sdl.Keymod Mod { get; init; }
    public ulong TouchDeviceId { get; init; }
    public ulong FingerId { get; init; }
    public uint PenId { get; init; }
    public Sdl.PenInputFlags PenState { get; init; }
    public Sdl.PenAxis PenAxis { get; init; }
    public Sdl.PenDeviceType PenDeviceType { get; init; }
    public float AxisValue { get; init; }
    public string? Text { get; init; }
}
