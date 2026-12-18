using System;
using System.Numerics;
using Veldrid.OpenGL;

namespace Veldrid.Windowing;

public interface IWindow : IDisposable
{
    IntPtr Handle { get; }
    SwapchainSource SwapchainSource { get; }
    bool Exists { get; }
    string Title { get; set; }
    int X { get; set; }
    int Y { get; set; }
    int Width { get; set; }
    int Height { get; set; }
    Rectangle Bounds { get; }
    Rectangle SafeArea { get; }
    WindowState WindowState { get; set; }
    bool Visible { get; set; }
    bool Focused { get; }
    bool Resizable { get; set; }
    bool BorderVisible { get; set; }
    float Opacity { get; set; }
    bool CursorVisible { get; set; }
    bool CursorRelativeMode { get; set; }
    Vector2 ScaleFactor { get; }
    float DisplayScale { get; }
    DisplayOrientation DisplayOrientation { get; }
    Vector2 MouseDelta { get; }
    bool IsTextInputActive { get; }
    bool IsScreenKeyboardVisible { get; }
    bool HasScreenKeyboardSupport { get; }

    event Action Resized;
    event Action<WindowClosingEventArgs> Closing;
    event Action Closed;
    event Action FocusLost;
    event Action FocusGained;
    event Action Shown;
    event Action Hidden;
    event Action MouseEntered;
    event Action MouseLeft;
    event Action Exposed;
    event Action<Point> Moved;
    event Action<MouseWheelEventArgs> MouseWheel;
    event Action<MouseMoveEventArgs> MouseMove;
    event Action<MouseEvent> MouseDown;
    event Action<MouseEvent> MouseUp;
    event Action<KeyEvent> KeyDown;
    event Action<KeyEvent> KeyUp;
    event Action<DragDropEvent> DragDrop;
    event Action<TouchEvent> TouchDown;
    event Action<TouchEvent> TouchMove;
    event Action<TouchEvent> TouchUp;
    event Action<TouchEvent> TouchCancel;
    event Action<PenEvent> PenInput;
    event Action<string> TextInput;
    event Action<TextEditingEvent> TextEditing;
    event Action<bool> ScreenKeyboardVisibilityChanged;
    event Action<WindowLifecycleEvent> LifecycleChanged;
    event Action SafeAreaChanged;
    event Action DisplayScaleChanged;
    event Action OrientationChanged;

    Point ClientToScreen(Point p);
    Point ScreenToClient(Point p);
    void SetMousePosition(Vector2 position);
    void SetMousePosition(int x, int y);
    bool StartTextInput(TextInputOptions? options = null);
    bool StopTextInput();
    bool SetTextInputArea(Rectangle area, int cursorPosition = 0);
    WindowInputSnapshot PumpEvents();
    void Close();
    OpenGLPlatformInfo CreateOpenGLPlatformInfo(GraphicsDeviceOptions options, GraphicsBackend backend);
}
