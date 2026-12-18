namespace Veldrid.Windowing;

public readonly struct TouchEvent
{
    public TouchPhase Phase { get; }
    public TouchPoint Point { get; }

    public TouchEvent(TouchPhase phase, TouchPoint point)
    {
        Phase = phase;
        Point = point;
    }
}
