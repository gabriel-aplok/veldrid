using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Veldrid.OpenGL;
using Veldrid.Windowing;
using Sdl = global::SDL3.SDL;

namespace Veldrid.SDL3;

public sealed class Sdl3Window : IWindow
{
    private readonly IntPtr _window;
    private readonly uint _windowId;
    private readonly IntPtr _nativeHandle;
    private readonly List<WindowEventData> _events = new();
    private SwapchainSource? _swapchainSource;
    private bool _exists;
    private bool _runtimeLease = true;
    private bool _fullscreenBorderless;
    private readonly WindowFullscreenMode _fullscreenMode;
    private readonly WindowSafeAreaMode _safeAreaMode;
    private readonly Dictionary<PenAxis, float> _penAxes = new();
    private DisplayOrientation _lastDisplayOrientation;

    private readonly WindowInputSnapshot _publicSnapshot = new();
    private readonly WindowInputSnapshot _privateSnapshot = new();

    private string _title;
    private Point _cachedPosition;
    private Point _cachedSize;
    private int _currentMouseX;
    private int _currentMouseY;
    private readonly bool[] _currentMouseButtonStates = new bool[(int)MouseButton.LastButton + 1];
    private Vector2 _currentMouseDelta;
    private bool _firstMouseEvent = true;

    internal uint WindowId => _windowId;

    internal List<WindowEventData> PendingEvents { get; } = new();

    internal void NotifyLifecycle(WindowLifecycleEvent lifecycle)
    {
        LifecycleChanged?.Invoke(lifecycle);
    }

    internal Sdl3Window(WindowOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _title = options.Title ?? "Veldrid";
        _fullscreenMode = options.FullscreenMode;
        _safeAreaMode = options.SafeAreaMode;
        ApplyOrientationHint(options.Orientation);

        Sdl.WindowFlags flags = CreateWindowFlags(options);
        _window = Sdl.CreateWindow(_title, options.Width, options.Height, flags);
        if (_window == IntPtr.Zero)
        {
            throw new InvalidOperationException("SDL3 window creation failed: " + Sdl.GetError());
        }

        try
        {
            _windowId = Sdl.GetWindowID(_window);
            if (options.X != WindowPosition.Undefined || options.Y != WindowPosition.Undefined)
            {
                Sdl.SetWindowPosition(_window, options.X, options.Y);
            }

            bool androidImmersive = IsAndroidImmersive(options);
            _fullscreenBorderless = options.InitialState == WindowState.BorderlessFullScreen
                || (options.InitialState == WindowState.FullScreen && options.FullscreenMode == WindowFullscreenMode.Borderless)
                || androidImmersive;

            RefreshCachedSize();
            RefreshCachedPosition();
            if (options.InitialState == WindowState.FullScreen && options.FullscreenMode == WindowFullscreenMode.Exclusive)
            {
                ApplyExclusiveFullscreen();
                Sdl.SetWindowFullscreen(_window, true);
            }

            _nativeHandle = ResolveNativeHandle();
            if (options.Theme != WindowTheme.System)
            {
                NativeWindowTheme.Apply(_nativeHandle, options.Theme == WindowTheme.Dark);
            }

            _lastDisplayOrientation = QueryDisplayOrientation();
            _exists = true;
            Sdl3EventPump.Register(this);
        }
        catch
        {
            Sdl.DestroyWindow(_window);
            _runtimeLease = false;
            throw;
        }
    }

    private static Sdl.WindowFlags CreateWindowFlags(WindowOptions options)
    {
        Sdl.WindowFlags flags = 0;
        if (options.Resizable)
        {
            flags |= Sdl.WindowFlags.Resizable;
        }

        bool fullscreen = options.InitialState is WindowState.FullScreen or WindowState.BorderlessFullScreen;
        bool androidImmersive = IsAndroidImmersive(options);
        bool borderlessFullscreen = options.InitialState == WindowState.BorderlessFullScreen
            || (options.InitialState == WindowState.FullScreen && options.FullscreenMode == WindowFullscreenMode.Borderless)
            || androidImmersive;

        if (!options.BorderVisible || borderlessFullscreen)
        {
            flags |= Sdl.WindowFlags.Borderless;
        }

        if (options.InitialState == WindowState.Hidden)
        {
            flags |= Sdl.WindowFlags.Hidden;
        }
        else if (fullscreen || androidImmersive)
        {
            flags |= Sdl.WindowFlags.Fullscreen;
        }

        flags |= options.InitialState switch
        {
            WindowState.Maximized => Sdl.WindowFlags.Maximized,
            WindowState.Minimized => Sdl.WindowFlags.Minimized,
            _ => 0
        };

        if (!OperatingSystem.IsAndroid())
        {
            if (options.GraphicsBackend is GraphicsBackend.OpenGL or GraphicsBackend.OpenGLES)
            {
                flags |= Sdl.WindowFlags.OpenGL;
            }
            else if (options.GraphicsBackend == GraphicsBackend.Vulkan)
            {
                flags |= Sdl.WindowFlags.Vulkan;
            }
        }

        return flags;
    }

    private static bool IsAndroidImmersive(WindowOptions options)
    {
        return OperatingSystem.IsAndroid()
            && options.ImmersiveMode
            && options.InitialState != WindowState.Hidden;
    }

    private static void ApplyOrientationHint(WindowOrientation orientation)
    {
        if (!OperatingSystem.IsAndroid())
        {
            return;
        }

        string? value = orientation switch
        {
            WindowOrientation.Landscape => "LandscapeLeft LandscapeRight",
            WindowOrientation.LandscapeFlipped => "LandscapeRight",
            WindowOrientation.Portrait => "Portrait",
            WindowOrientation.PortraitFlipped => "PortraitUpsideDown",
            _ => null
        };

        if (value == null)
        {
            Sdl.ResetHint(Sdl.Hints.Orientations);
        }
        else
        {
            Sdl.SetHint(Sdl.Hints.Orientations, value);
        }
    }

    public IntPtr Handle => _exists ? _nativeHandle : IntPtr.Zero;

    public SwapchainSource SwapchainSource
    {
        get
        {
            if (OperatingSystem.IsAndroid())
            {
                return CreateSwapchainSource();
            }

            return _swapchainSource ??= CreateSwapchainSource();
        }
    }

    public bool Exists => _exists;

    public string Title
    {
        get => _title;
        set
        {
            _title = value ?? string.Empty;
            if (_exists)
            {
                Sdl.SetWindowTitle(_window, _title);
            }
        }
    }

    public int X
    {
        get => _cachedPosition.X;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowPosition(_window, value, Y);
                _cachedPosition = new Point(value, _cachedPosition.Y);
            }
        }
    }

    public int Y
    {
        get => _cachedPosition.Y;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowPosition(_window, X, value);
                _cachedPosition = new Point(_cachedPosition.X, value);
            }
        }
    }

    public int Width
    {
        get => _cachedSize.X;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowSize(_window, value, Height);
                _cachedSize = new Point(value, _cachedSize.Y);
            }
        }
    }

    public int Height
    {
        get => _cachedSize.Y;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowSize(_window, Width, value);
                _cachedSize = new Point(_cachedSize.X, value);
            }
        }
    }

    public Rectangle Bounds => new Rectangle(_cachedPosition, _cachedSize);

    public Rectangle SafeArea
    {
        get
        {
            if (!_exists || _safeAreaMode == WindowSafeAreaMode.FullWindow)
            {
                return new Rectangle(0, 0, Width, Height);
            }

            if (Sdl.GetWindowSafeArea(_window, out Sdl.Rect rect))
            {
                return new Rectangle(rect.X, rect.Y, rect.W, rect.H);
            }

            return new Rectangle(0, 0, Width, Height);
        }
    }

    public WindowState WindowState
    {
        get
        {
            if (!_exists)
            {
                return WindowState.Hidden;
            }

            Sdl.WindowFlags flags = Sdl.GetWindowFlags(_window);
            if ((flags & Sdl.WindowFlags.Fullscreen) != 0)
            {
                return _fullscreenBorderless ? WindowState.BorderlessFullScreen : WindowState.FullScreen;
            }

            if ((flags & Sdl.WindowFlags.Minimized) != 0)
            {
                return WindowState.Minimized;
            }

            if ((flags & Sdl.WindowFlags.Maximized) != 0)
            {
                return WindowState.Maximized;
            }

            if ((flags & Sdl.WindowFlags.Hidden) != 0)
            {
                return WindowState.Hidden;
            }

            return WindowState.Normal;
        }
        set
        {
            if (!_exists)
            {
                return;
            }

            switch (value)
            {
                case WindowState.Normal:
                    _fullscreenBorderless = false;
                    Sdl.SetWindowFullscreen(_window, false);
                    Sdl.RestoreWindow(_window);
                    break;
                case WindowState.FullScreen:
                    if (_fullscreenMode == WindowFullscreenMode.Borderless)
                    {
                        _fullscreenBorderless = true;
                        Sdl.SetWindowFullscreenMode(_window, IntPtr.Zero);
                    }
                    else
                    {
                        _fullscreenBorderless = false;
                        ApplyExclusiveFullscreen();
                    }
                    Sdl.SetWindowFullscreen(_window, true);
                    break;
                case WindowState.BorderlessFullScreen:
                    _fullscreenBorderless = true;
                    Sdl.SetWindowFullscreenMode(_window, IntPtr.Zero);
                    Sdl.SetWindowFullscreen(_window, true);
                    break;
                case WindowState.Maximized:
                    Sdl.MaximizeWindow(_window);
                    break;
                case WindowState.Minimized:
                    Sdl.MinimizeWindow(_window);
                    break;
                case WindowState.Hidden:
                    Sdl.HideWindow(_window);
                    break;
                default:
                    throw new InvalidOperationException("Illegal WindowState value: " + value);
            }
        }
    }

    private void ApplyExclusiveFullscreen()
    {
        uint display = Sdl.GetDisplayForWindow(_window);
        if (display != 0
            && Sdl.GetClosestFullscreenDisplayMode(display, Width, Height, 0, false, out Sdl.DisplayMode mode)
            && Sdl.SetWindowFullscreenMode(_window, mode))
        {
            return;
        }

        Sdl.SetWindowFullscreenMode(_window, IntPtr.Zero);
    }

    public bool Visible
    {
        get => _exists && (Sdl.GetWindowFlags(_window) & Sdl.WindowFlags.Hidden) == 0;
        set
        {
            if (!_exists)
            {
                return;
            }

            if (value)
            {
                Sdl.ShowWindow(_window);
            }
            else
            {
                Sdl.HideWindow(_window);
            }
        }
    }

    public bool Focused => _exists && (Sdl.GetWindowFlags(_window) & Sdl.WindowFlags.InputFocus) != 0;

    public bool Resizable
    {
        get => _exists && (Sdl.GetWindowFlags(_window) & Sdl.WindowFlags.Resizable) != 0;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowResizable(_window, value);
            }
        }
    }

    public bool BorderVisible
    {
        get => _exists && (Sdl.GetWindowFlags(_window) & Sdl.WindowFlags.Borderless) == 0;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowBordered(_window, value);
            }
        }
    }

    public float Opacity
    {
        get => _exists ? Sdl.GetWindowOpacity(_window) : float.NaN;
        set
        {
            if (_exists)
            {
                Sdl.SetWindowOpacity(_window, value);
            }
        }
    }

    public bool CursorVisible
    {
        get => _exists && Sdl.CursorVisible();
        set
        {
            if (!_exists)
            {
                return;
            }

            if (value)
            {
                Sdl.ShowCursor();
            }
            else
            {
                Sdl.HideCursor();
            }
        }
    }

    public bool CursorRelativeMode
    {
        get => _exists && Sdl.GetWindowRelativeMouseMode(_window);
        set
        {
            if (_exists)
            {
                Sdl.SetWindowRelativeMouseMode(_window, value);
            }
        }
    }

    public float DisplayScale
    {
        get
        {
            if (!_exists)
            {
                return 1f;
            }

            float scale = Sdl.GetWindowDisplayScale(_window);
            return scale > 0f ? scale : 1f;
        }
    }

    public Vector2 ScaleFactor => new Vector2(DisplayScale);

    public DisplayOrientation DisplayOrientation => _exists ? QueryDisplayOrientation() : _lastDisplayOrientation;

    public Vector2 MouseDelta => _currentMouseDelta;

    public bool IsTextInputActive => _exists && Sdl.TextInputActive(_window);

    public bool IsScreenKeyboardVisible => _exists && Sdl.ScreenKeyboardShown(_window);

    public bool HasScreenKeyboardSupport => Sdl.HasScreenKeyboardSupport();

    public event Action? Resized;
    public event Action<WindowClosingEventArgs>? Closing;
    public event Action? Closed;
    public event Action? FocusLost;
    public event Action? FocusGained;
    public event Action? Shown;
    public event Action? Hidden;
    public event Action? MouseEntered;
    public event Action? MouseLeft;
    public event Action? Exposed;
    public event Action<Point>? Moved;
    public event Action<MouseWheelEventArgs>? MouseWheel;
    public event Action<MouseMoveEventArgs>? MouseMove;
    public event Action<MouseEvent>? MouseDown;
    public event Action<MouseEvent>? MouseUp;
    public event Action<KeyEvent>? KeyDown;
    public event Action<KeyEvent>? KeyUp;
    public event Action<DragDropEvent>? DragDrop;
    public event Action<TouchEvent>? TouchDown;
    public event Action<TouchEvent>? TouchMove;
    public event Action<TouchEvent>? TouchUp;
    public event Action<TouchEvent>? TouchCancel;
    public event Action<PenEvent>? PenInput;
    public event Action<string>? TextInput;
    public event Action<TextEditingEvent>? TextEditing;
    public event Action<bool>? ScreenKeyboardVisibilityChanged;
    public event Action<WindowLifecycleEvent>? LifecycleChanged;
    public event Action? SafeAreaChanged;
    public event Action? DisplayScaleChanged;
    public event Action? OrientationChanged;

    public Point ClientToScreen(Point p) => new Point(p.X + _cachedPosition.X, p.Y + _cachedPosition.Y);

    public Point ScreenToClient(Point p) => new Point(p.X - _cachedPosition.X, p.Y - _cachedPosition.Y);

    public void SetMousePosition(Vector2 position) => SetMousePosition((int)position.X, (int)position.Y);

    public void SetMousePosition(int x, int y)
    {
        if (!_exists)
        {
            return;
        }

        Sdl.WarpMouseInWindow(_window, x, y);
        _currentMouseX = x;
        _currentMouseY = y;
        _privateSnapshot.MousePosition = new Vector2(x, y);
    }

    public bool StartTextInput(TextInputOptions? options = null)
    {
        if (!_exists)
        {
            return false;
        }

        if (options == null)
        {
            return Sdl.StartTextInput(_window);
        }

        uint props = Sdl.CreateProperties();
        try
        {
            Sdl.SetNumberProperty(props, Sdl.Props.TextInputTypeNumber, (long)(int)options.Type);
            Sdl.SetBooleanProperty(props, Sdl.Props.TextInputMultilineBoolean, options.Multiline);
            Sdl.SetBooleanProperty(props, Sdl.Props.TextInputAutoCorrectBoolean, options.AutoCorrect);
            if (options.MaxLength.HasValue)
            {
                Sdl.SetNumberProperty(props, Sdl.Props.TextInputMaxLengthNumber, options.MaxLength.Value);
            }

            if (options.Title != null)
            {
                Sdl.SetStringProperty(props, Sdl.Props.TextInputTitleString, options.Title);
            }

            if (options.Placeholder != null)
            {
                Sdl.SetStringProperty(props, Sdl.Props.TextInputPlaceholderString, options.Placeholder);
            }

            return Sdl.StartTextInputWithProperties(_window, props);
        }
        finally
        {
            Sdl.DestroyProperties(props);
        }
    }

    public bool StopTextInput()
    {
        return _exists && Sdl.StopTextInput(_window);
    }

    public bool SetTextInputArea(Rectangle area, int cursorPosition = 0)
    {
        if (!_exists)
        {
            return false;
        }

        Sdl.Rect rect = new Sdl.Rect
        {
            X = area.X,
            Y = area.Y,
            W = area.Width,
            H = area.Height
        };
        return Sdl.SetTextInputArea(_window, in rect, cursorPosition);
    }

    public WindowInputSnapshot PumpEvents()
    {
        if (!_exists)
        {
            return _publicSnapshot;
        }

        _currentMouseDelta = Vector2.Zero;
        Sdl3EventPump.Poll();
        Sdl3EventPump.DrainEvents(this, _events);

        for (int i = 0; i < _events.Count; i++)
        {
            if (!_exists)
            {
                break;
            }

            HandleEvent(_events[i]);
        }

        _events.Clear();
        UpdateDisplayOrientation();
        _privateSnapshot.CopyTo(_publicSnapshot);
        _privateSnapshot.Clear();
        return _publicSnapshot;
    }

    private void HandleEvent(WindowEventData ev)
    {
        switch (ev.Type)
        {
            case Sdl.EventType.WindowCloseRequested:
                Close();
                break;
            case Sdl.EventType.WindowResized:
            case Sdl.EventType.WindowMinimized:
            case Sdl.EventType.WindowMaximized:
            case Sdl.EventType.WindowRestored:
                RefreshCachedSize();
                Resized?.Invoke();
                break;
            case Sdl.EventType.WindowMoved:
                _cachedPosition = new Point(ev.Int1, ev.Int2);
                Moved?.Invoke(_cachedPosition);
                break;
            case Sdl.EventType.WindowShown:
                Shown?.Invoke();
                break;
            case Sdl.EventType.WindowHidden:
                Hidden?.Invoke();
                break;
            case Sdl.EventType.WindowMouseEnter:
                MouseEntered?.Invoke();
                break;
            case Sdl.EventType.WindowMouseLeave:
                MouseLeft?.Invoke();
                break;
            case Sdl.EventType.WindowExposed:
                Exposed?.Invoke();
                break;
            case Sdl.EventType.WindowFocusGained:
                if (!OperatingSystem.IsAndroid())
                {
                    Sdl.StartTextInput(_window);
                }
                FocusGained?.Invoke();
                break;
            case Sdl.EventType.WindowFocusLost:
                Sdl.StopTextInput(_window);
                FocusLost?.Invoke();
                break;
            case Sdl.EventType.WindowSafeAreaChanged:
                SafeAreaChanged?.Invoke();
                break;
            case Sdl.EventType.WindowDisplayScaleChanged:
                DisplayScaleChanged?.Invoke();
                break;
            case Sdl.EventType.KeyDown:
            case Sdl.EventType.KeyUp:
                HandleKeyboardEvent(ev);
                break;
            case Sdl.EventType.TextInput:
                HandleTextInputEvent(ev.Text);
                break;
            case Sdl.EventType.TextEditing:
                HandleTextEditingEvent(ev);
                break;
            case Sdl.EventType.ScreenKeyboardShown:
                ScreenKeyboardVisibilityChanged?.Invoke(true);
                break;
            case Sdl.EventType.ScreenKeyboardHidden:
                ScreenKeyboardVisibilityChanged?.Invoke(false);
                break;
            case Sdl.EventType.MouseMotion:
                HandleMouseMotionEvent(ev);
                break;
            case Sdl.EventType.MouseButtonDown:
            case Sdl.EventType.MouseButtonUp:
                HandleMouseButtonEvent(ev);
                break;
            case Sdl.EventType.MouseWheel:
                HandleMouseWheelEvent(ev.FloatY);
                break;
            case Sdl.EventType.DropFile:
                if (ev.Text != null)
                {
                    DragDrop?.Invoke(new DragDropEvent(ev.Text));
                }
                break;
            case Sdl.EventType.FingerDown:
            case Sdl.EventType.FingerUp:
            case Sdl.EventType.FingerMotion:
            case Sdl.EventType.FingerCanceled:
                HandleTouchEvent(ev);
                break;
            case Sdl.EventType.PenProximityIn:
            case Sdl.EventType.PenProximityOut:
            case Sdl.EventType.PenDown:
            case Sdl.EventType.PenUp:
            case Sdl.EventType.PenMotion:
            case Sdl.EventType.PenButtonDown:
            case Sdl.EventType.PenButtonUp:
            case Sdl.EventType.PenAxis:
                HandlePenEvent(ev);
                break;
            default:
                break;
        }
    }

    private void HandleTextInputEvent(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        _privateSnapshot.AddTextInput(text);
        foreach (char c in text)
        {
            _privateSnapshot.AddKeyChar(c);
        }

        TextInput?.Invoke(text);
    }

    private void HandleTextEditingEvent(WindowEventData ev)
    {
        TextEditingEvent textEditingEvent = new TextEditingEvent(ev.Text ?? string.Empty, ev.Int1, ev.Int2);
        _privateSnapshot.AddTextEditingEvent(textEditingEvent);
        TextEditing?.Invoke(textEditingEvent);
    }

    private void HandleTouchEvent(WindowEventData ev)
    {
        TouchPhase phase = ev.Type switch
        {
            Sdl.EventType.FingerDown => TouchPhase.Began,
            Sdl.EventType.FingerMotion => TouchPhase.Moved,
            Sdl.EventType.FingerUp => TouchPhase.Ended,
            _ => TouchPhase.Cancelled
        };
        float width = Math.Max(1, Width);
        float height = Math.Max(1, Height);
        TouchPoint point = new TouchPoint(
            ev.TouchDeviceId,
            ev.FingerId,
            new Vector2(ev.FloatX * width, ev.FloatY * height),
            new Vector2(ev.FloatXRel * width, ev.FloatYRel * height),
            ev.Pressure);
        TouchEvent touchEvent = new TouchEvent(phase, point);
        _privateSnapshot.AddTouchEvent(touchEvent);

        switch (phase)
        {
            case TouchPhase.Began:
                TouchDown?.Invoke(touchEvent);
                break;
            case TouchPhase.Moved:
                TouchMove?.Invoke(touchEvent);
                break;
            case TouchPhase.Ended:
                TouchUp?.Invoke(touchEvent);
                break;
            case TouchPhase.Cancelled:
                TouchCancel?.Invoke(touchEvent);
                break;
        }
    }

    private void HandlePenEvent(WindowEventData ev)
    {
        PenPhase phase;
        PenAxis axis = PenAxis.Pressure;
        float axisValue = 0f;
        byte button = 0;
        bool down = false;
        Vector2 position = new Vector2(ev.FloatX, ev.FloatY);

        switch (ev.Type)
        {
            case Sdl.EventType.PenProximityIn:
                phase = PenPhase.ProximityIn;
                position = Vector2.Zero;
                break;
            case Sdl.EventType.PenProximityOut:
                phase = PenPhase.ProximityOut;
                position = Vector2.Zero;
                _penAxes.Clear();
                break;
            case Sdl.EventType.PenDown:
                phase = PenPhase.Down;
                break;
            case Sdl.EventType.PenUp:
                phase = PenPhase.Up;
                break;
            case Sdl.EventType.PenMotion:
                phase = PenPhase.Move;
                break;
            case Sdl.EventType.PenButtonDown:
                phase = PenPhase.ButtonDown;
                button = ev.Button;
                down = true;
                break;
            case Sdl.EventType.PenButtonUp:
                phase = PenPhase.ButtonUp;
                button = ev.Button;
                down = false;
                break;
            default:
                phase = PenPhase.Axis;
                axis = Sdl3InputMapping.MapPenAxis(ev.PenAxis);
                axisValue = ev.AxisValue;
                _penAxes[axis] = axisValue;
                break;
        }

        PenEvent penEvent = new PenEvent(
            ev.PenId,
            phase,
            position,
            GetPenAxis(PenAxis.Pressure),
            GetPenAxis(PenAxis.XTilt),
            GetPenAxis(PenAxis.YTilt),
            GetPenAxis(PenAxis.Rotation),
            (ev.PenState & Sdl.PenInputFlags.EraserTip) != 0,
            (ev.PenState & Sdl.PenInputFlags.Down) != 0 || down,
            button,
            axis,
            axisValue);
        _privateSnapshot.AddPenEvent(penEvent);
        PenInput?.Invoke(penEvent);
    }

    private float GetPenAxis(PenAxis axis)
    {
        return _penAxes.TryGetValue(axis, out float value) ? value : 0f;
    }

    private void HandleMouseWheelEvent(float delta)
    {
        _privateSnapshot.WheelDelta += delta;
        MouseWheel?.Invoke(new MouseWheelEventArgs(GetCurrentMouseState(), delta));
    }

    private void HandleMouseButtonEvent(WindowEventData ev)
    {
        _currentMouseX = (int)ev.FloatX;
        _currentMouseY = (int)ev.FloatY;
        _privateSnapshot.MousePosition = new Vector2(ev.FloatX, ev.FloatY);

        MouseButton button = Sdl3InputMapping.MapMouseButton(ev.Button);
        bool down = ev.Down;
        _currentMouseButtonStates[(int)button] = down;
        _privateSnapshot.SetMouseButton(button, down);
        MouseEvent mouseEvent = new MouseEvent(button, down);
        _privateSnapshot.AddMouseEvent(mouseEvent);
        if (down)
        {
            MouseDown?.Invoke(mouseEvent);
        }
        else
        {
            MouseUp?.Invoke(mouseEvent);
        }
    }

    private void HandleMouseMotionEvent(WindowEventData ev)
    {
        if (ev.FloatXRel == 0 && ev.FloatYRel == 0
            && (int)ev.FloatX == _currentMouseX && (int)ev.FloatY == _currentMouseY)
        {
            return;
        }

        Vector2 mousePos = new Vector2(ev.FloatX, ev.FloatY);
        Vector2 delta = new Vector2(ev.FloatXRel, ev.FloatYRel);
        _currentMouseX = (int)mousePos.X;
        _currentMouseY = (int)mousePos.Y;
        _privateSnapshot.MousePosition = mousePos;

        if (!_firstMouseEvent)
        {
            _currentMouseDelta += delta;
            MouseMove?.Invoke(new MouseMoveEventArgs(GetCurrentMouseState(), mousePos));
        }

        _firstMouseEvent = false;
    }

    private void HandleKeyboardEvent(WindowEventData ev)
    {
        KeyEvent keyEvent = new KeyEvent(
            Sdl3InputMapping.MapKey(ev.Scancode),
            ev.Down,
            Sdl3InputMapping.MapModifiers(ev.Mod),
            ev.Repeat);
        _privateSnapshot.AddKeyEvent(keyEvent);
        if (ev.Down)
        {
            KeyDown?.Invoke(keyEvent);
        }
        else
        {
            KeyUp?.Invoke(keyEvent);
        }
    }

    private MouseState GetCurrentMouseState()
    {
        return new MouseState(_currentMouseX, _currentMouseY, _currentMouseButtonStates);
    }

    public void Close()
    {
        if (!_exists)
        {
            return;
        }

        WindowClosingEventArgs args = new WindowClosingEventArgs();
        Closing?.Invoke(args);
        if (args.Cancel)
        {
            return;
        }

        _exists = false;
        Sdl3EventPump.Unregister(this);
        Sdl.DestroyWindow(_window);
        ReleaseRuntime();
        Closed?.Invoke();
    }

    public void Dispose()
    {
        Close();
    }

    private void ReleaseRuntime()
    {
        if (_runtimeLease)
        {
            _runtimeLease = false;
            Sdl3Runtime.Release();
        }
    }

    private void RefreshCachedSize()
    {
        if (Sdl.GetWindowSize(_window, out int w, out int h))
        {
            _cachedSize = new Point(w, h);
        }
    }

    private void RefreshCachedPosition()
    {
        if (Sdl.GetWindowPosition(_window, out int x, out int y))
        {
            _cachedPosition = new Point(x, y);
        }
    }

    private DisplayOrientation QueryDisplayOrientation()
    {
        uint display = Sdl.GetDisplayForWindow(_window);
        if (display == 0)
        {
            return DisplayOrientation.Unknown;
        }

        return Sdl.GetCurrentDisplayOrientation(display) switch
        {
            Sdl.DisplayOrientation.Landscape => DisplayOrientation.Landscape,
            Sdl.DisplayOrientation.LandscapeFlipped => DisplayOrientation.LandscapeFlipped,
            Sdl.DisplayOrientation.Portrait => DisplayOrientation.Portrait,
            Sdl.DisplayOrientation.PortraitFlipped => DisplayOrientation.PortraitFlipped,
            _ => DisplayOrientation.Unknown
        };
    }

    private void UpdateDisplayOrientation()
    {
        DisplayOrientation orientation = QueryDisplayOrientation();
        if (orientation == _lastDisplayOrientation)
        {
            return;
        }

        _lastDisplayOrientation = orientation;
        OrientationChanged?.Invoke();
    }

    private SwapchainSource CreateSwapchainSource()
    {
        if (!_exists)
        {
            throw new ObjectDisposedException(nameof(Sdl3Window));
        }

        uint props = Sdl.GetWindowProperties(_window);

        IntPtr hwnd = Sdl.GetPointerProperty(props, Sdl.Props.WindowWin32HWNDPointer, IntPtr.Zero);
        if (hwnd != IntPtr.Zero)
        {
            IntPtr hinstance = Sdl.GetPointerProperty(props, Sdl.Props.WindowWin32InstancePointer, IntPtr.Zero);
            return SwapchainSource.CreateWin32(hwnd, hinstance);
        }

        IntPtr androidNativeWindow = Sdl.GetPointerProperty(props, Sdl.Props.WindowAndroidWindowPointer, IntPtr.Zero);
        if (androidNativeWindow != IntPtr.Zero)
        {
            return SwapchainSource.CreateAndroidNativeWindow(androidNativeWindow);
        }

        IntPtr x11Display = Sdl.GetPointerProperty(props, Sdl.Props.WindowX11DisplayPointer, IntPtr.Zero);
        long x11Window = Sdl.GetNumberProperty(props, Sdl.Props.WindowX11WindowNumber, 0);
        if (x11Display != IntPtr.Zero && x11Window != 0)
        {
            return SwapchainSource.CreateXlib(x11Display, (IntPtr)x11Window);
        }

        IntPtr waylandDisplay = Sdl.GetPointerProperty(props, Sdl.Props.WindowWaylandDisplayPointer, IntPtr.Zero);
        IntPtr waylandSurface = Sdl.GetPointerProperty(props, Sdl.Props.WindowWaylandSurfacePointer, IntPtr.Zero);
        if (waylandDisplay != IntPtr.Zero && waylandSurface != IntPtr.Zero)
        {
            return SwapchainSource.CreateWayland(waylandDisplay, waylandSurface);
        }

        IntPtr cocoaWindow = Sdl.GetPointerProperty(props, Sdl.Props.WindowCocoaWindowPointer, IntPtr.Zero);
        if (cocoaWindow != IntPtr.Zero)
        {
            return SwapchainSource.CreateNSWindow(cocoaWindow);
        }

        throw new PlatformNotSupportedException("Cannot create a SwapchainSource for this SDL3 window.");
    }

    private IntPtr ResolveNativeHandle()
    {
        uint props = Sdl.GetWindowProperties(_window);

        IntPtr hwnd = Sdl.GetPointerProperty(props, Sdl.Props.WindowWin32HWNDPointer, IntPtr.Zero);
        if (hwnd != IntPtr.Zero)
        {
            return hwnd;
        }

        IntPtr androidNativeWindow = Sdl.GetPointerProperty(props, Sdl.Props.WindowAndroidWindowPointer, IntPtr.Zero);
        if (androidNativeWindow != IntPtr.Zero)
        {
            return androidNativeWindow;
        }

        long x11Window = Sdl.GetNumberProperty(props, Sdl.Props.WindowX11WindowNumber, 0);
        if (x11Window != 0)
        {
            return (IntPtr)x11Window;
        }

        IntPtr waylandSurface = Sdl.GetPointerProperty(props, Sdl.Props.WindowWaylandSurfacePointer, IntPtr.Zero);
        if (waylandSurface != IntPtr.Zero)
        {
            return waylandSurface;
        }

        IntPtr cocoaWindow = Sdl.GetPointerProperty(props, Sdl.Props.WindowCocoaWindowPointer, IntPtr.Zero);
        if (cocoaWindow != IntPtr.Zero)
        {
            return cocoaWindow;
        }

        return _window;
    }

    public OpenGLPlatformInfo CreateOpenGLPlatformInfo(GraphicsDeviceOptions options, GraphicsBackend backend)
    {
        if (!_exists)
        {
            throw new ObjectDisposedException(nameof(Sdl3Window));
        }

        if (backend is not (GraphicsBackend.OpenGL or GraphicsBackend.OpenGLES))
        {
            throw new VeldridException(
                $"{nameof(backend)} must be {nameof(GraphicsBackend.OpenGL)} or {nameof(GraphicsBackend.OpenGLES)}.");
        }

        ConfigureOpenGLAttributes(options, backend);
        IntPtr context = Sdl.GLCreateContext(_window);
        if (context == IntPtr.Zero)
        {
            throw new VeldridException("Unable to create OpenGL context: " + Sdl.GetError());
        }

        Sdl.GLSetSwapInterval(options.SyncToVerticalBlank ? 1 : 0);

        return new OpenGLPlatformInfo(
            context,
            name => Sdl.GLGetProcAddress(name),
            contextHandle => Sdl.GLMakeCurrent(_window, contextHandle),
            () => Sdl.GLGetCurrentContext(),
            () => Sdl.GLMakeCurrent(IntPtr.Zero, IntPtr.Zero),
            contextHandle => Sdl.GLDestroyContext(contextHandle),
            () => Sdl.GLSwapWindow(_window),
            sync => Sdl.GLSetSwapInterval(sync ? 1 : 0));
    }

    private static void ConfigureOpenGLAttributes(GraphicsDeviceOptions options, GraphicsBackend backend)
    {
        Sdl.GLResetAttributes();

        Sdl.GLContextFlag contextFlags = backend == GraphicsBackend.OpenGL
            ? Sdl.GLContextFlag.ForwardCompatible
            : 0;
        if (options.Debug)
        {
            contextFlags |= Sdl.GLContextFlag.Debug;
        }

        SetOpenGLAttribute(Sdl.GLAttr.ContextFlags, (int)contextFlags);

        GraphicsApiVersion version = GraphicsDevice.GetBackendVersion(backend);
        Sdl.GLProfile profile = backend == GraphicsBackend.OpenGL ? Sdl.GLProfile.Core : Sdl.GLProfile.ES;
        SetOpenGLAttribute(Sdl.GLAttr.ContextProfileMask, (int)profile);
        SetOpenGLAttribute(Sdl.GLAttr.ContextMajorVersion, version.Major);
        SetOpenGLAttribute(Sdl.GLAttr.ContextMinorVersion, version.Minor);

        int depthBits = 0;
        int stencilBits = 0;
        if (options.SwapchainDepthFormat.HasValue)
        {
            switch (options.SwapchainDepthFormat.Value)
            {
                case PixelFormat.R16_UNorm:
                    depthBits = 16;
                    break;
                case PixelFormat.D24_UNorm_S8_UInt:
                    depthBits = 24;
                    stencilBits = 8;
                    break;
                case PixelFormat.R32_Float:
                    depthBits = 32;
                    break;
                case PixelFormat.D32_Float_S8_UInt:
                    depthBits = 32;
                    stencilBits = 8;
                    break;
                default:
                    throw new VeldridException("Invalid depth format: " + options.SwapchainDepthFormat.Value);
            }
        }

        SetOpenGLAttribute(Sdl.GLAttr.DepthSize, depthBits);
        SetOpenGLAttribute(Sdl.GLAttr.StencilSize, stencilBits);
        SetOpenGLAttribute(Sdl.GLAttr.FrameBufferSRGBCapable, options.SwapchainSrgbFormat ? 1 : 0);
    }

    private static void SetOpenGLAttribute(Sdl.GLAttr attribute, int value)
    {
        if (!Sdl.GLSetAttribute(attribute, value))
        {
            throw new VeldridException($"Unable to set OpenGL attribute {attribute}: {Sdl.GetError()}");
        }
    }
}
