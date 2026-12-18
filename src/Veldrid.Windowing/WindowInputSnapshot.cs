using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace Veldrid.Windowing;

public class WindowInputSnapshot : InputSnapshot
{
    private readonly List<KeyEvent> _keyEvents = new();
    private readonly List<MouseEvent> _mouseEvents = new();
    private readonly List<char> _keyCharPresses = new();
    private readonly List<TouchEvent> _touchEvents = new();
    private readonly List<TouchPoint> _activeTouches = new();
    private readonly List<PenEvent> _penEvents = new();
    private readonly List<string> _textInputs = new();
    private readonly List<TextEditingEvent> _textEditingEvents = new();
    private readonly bool[] _mouseDown = new bool[(int)MouseButton.LastButton + 1];

    public IReadOnlyList<KeyEvent> KeyEvents => _keyEvents;
    public IReadOnlyList<MouseEvent> MouseEvents => _mouseEvents;
    public IReadOnlyList<char> KeyCharPresses => _keyCharPresses;
    public IReadOnlyList<TouchEvent> TouchEvents => _touchEvents;
    public IReadOnlyList<TouchPoint> ActiveTouches => _activeTouches;
    public IReadOnlyList<PenEvent> PenEvents => _penEvents;
    public IReadOnlyList<string> TextInputs => _textInputs;
    public IReadOnlyList<TextEditingEvent> TextEditingEvents => _textEditingEvents;
    public Vector2 MousePosition { get; internal set; }
    public float WheelDelta { get; internal set; }

    public bool IsMouseDown(MouseButton button)
    {
        int index = (int)button;
        return index >= 0 && index < _mouseDown.Length && _mouseDown[index];
    }

    internal void AddKeyEvent(KeyEvent ev) => _keyEvents.Add(ev);
    internal void AddMouseEvent(MouseEvent ev) => _mouseEvents.Add(ev);
    internal void AddKeyChar(char c) => _keyCharPresses.Add(c);
    internal void AddPenEvent(PenEvent ev) => _penEvents.Add(ev);
    internal void AddTextInput(string text) => _textInputs.Add(text);
    internal void AddTextEditingEvent(TextEditingEvent ev) => _textEditingEvents.Add(ev);

    internal void AddTouchEvent(TouchEvent ev)
    {
        _touchEvents.Add(ev);

        int existingIndex = -1;
        for (int i = 0; i < _activeTouches.Count; i++)
        {
            TouchPoint point = _activeTouches[i];
            if (point.DeviceId == ev.Point.DeviceId && point.Id == ev.Point.Id)
            {
                existingIndex = i;
                break;
            }
        }

        if (ev.Phase is TouchPhase.Ended or TouchPhase.Cancelled)
        {
            if (existingIndex >= 0)
            {
                _activeTouches.RemoveAt(existingIndex);
            }
        }
        else if (existingIndex >= 0)
        {
            _activeTouches[existingIndex] = ev.Point;
        }
        else
        {
            _activeTouches.Add(ev.Point);
        }
    }

    internal void SetMouseButton(MouseButton button, bool down)
    {
        int index = (int)button;
        if (index >= 0 && index < _mouseDown.Length)
        {
            _mouseDown[index] = down;
        }
    }

    internal void Clear()
    {
        _keyEvents.Clear();
        _mouseEvents.Clear();
        _keyCharPresses.Clear();
        _touchEvents.Clear();
        _penEvents.Clear();
        _textInputs.Clear();
        _textEditingEvents.Clear();
        WheelDelta = 0;
    }

    internal void CopyTo(WindowInputSnapshot other)
    {
        Debug.Assert(this != other);

        CopyList(_mouseEvents, other._mouseEvents);
        CopyList(_keyEvents, other._keyEvents);
        CopyList(_keyCharPresses, other._keyCharPresses);
        CopyList(_touchEvents, other._touchEvents);
        CopyList(_activeTouches, other._activeTouches);
        CopyList(_penEvents, other._penEvents);
        CopyList(_textInputs, other._textInputs);
        CopyList(_textEditingEvents, other._textEditingEvents);

        other.MousePosition = MousePosition;
        other.WheelDelta = WheelDelta;
        _mouseDown.CopyTo(other._mouseDown, 0);
    }

    private static void CopyList<T>(List<T> source, List<T> destination)
    {
        destination.Clear();
        destination.AddRange(source);
    }
}
