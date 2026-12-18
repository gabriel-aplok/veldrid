using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Veldrid.Windowing;
using Sdl = global::SDL3.SDL;

namespace Veldrid.SDL3;

internal static class Sdl3EventPump
{
    private static readonly object s_sync = new();
    private static readonly Dictionary<uint, Sdl3Window> s_windows = new();
    private static readonly Sdl.EventFilter s_eventWatch = OnEventWatch;

    public static void StartWatching()
    {
        Sdl.AddEventWatch(s_eventWatch, IntPtr.Zero);
    }

    public static void StopWatching()
    {
        Sdl.RemoveEventWatch(s_eventWatch, IntPtr.Zero);
    }

    private static bool OnEventWatch(IntPtr userdata, ref Sdl.Event ev)
    {
        Sdl.EventType type = (Sdl.EventType)ev.Type;
        if (!IsLifecycleEvent(type))
        {
            return true;
        }

        WindowLifecycleEvent lifecycle = type switch
        {
            Sdl.EventType.Terminating => WindowLifecycleEvent.Terminating,
            Sdl.EventType.LowMemory => WindowLifecycleEvent.LowMemory,
            Sdl.EventType.WillEnterBackground => WindowLifecycleEvent.EnteringBackground,
            Sdl.EventType.DidEnterBackground => WindowLifecycleEvent.EnteredBackground,
            Sdl.EventType.WillEnterForeground => WindowLifecycleEvent.EnteringForeground,
            _ => WindowLifecycleEvent.EnteredForeground
        };

        Sdl3Window[] windows;
        lock (s_sync)
        {
            windows = new Sdl3Window[s_windows.Count];
            s_windows.Values.CopyTo(windows, 0);
        }

        foreach (Sdl3Window window in windows)
        {
            window.NotifyLifecycle(lifecycle);
        }

        return true;
    }

    public static void Register(Sdl3Window window)
    {
        lock (s_sync)
        {
            s_windows[window.WindowId] = window;
        }
    }

    public static void Unregister(Sdl3Window window)
    {
        lock (s_sync)
        {
            s_windows.Remove(window.WindowId);
        }
    }

    public static void Poll()
    {
        while (Sdl.PollEvent(out Sdl.Event ev))
        {
            Sdl.EventType type = (Sdl.EventType)ev.Type;
            if (type == Sdl.EventType.Quit)
            {
                CloseAllWindows();
                continue;
            }

            WindowEventData data = Translate(type, in ev);
            uint windowId = GetWindowId(in ev);
            if (windowId == 0)
            {
                continue;
            }

            lock (s_sync)
            {
                if (s_windows.TryGetValue(windowId, out Sdl3Window? window))
                {
                    window.PendingEvents.Add(data);
                }
            }
        }
    }

    public static void DrainEvents(Sdl3Window window, List<WindowEventData> destination)
    {
        lock (s_sync)
        {
            if (window.PendingEvents.Count == 0)
            {
                return;
            }

            destination.AddRange(window.PendingEvents);
            window.PendingEvents.Clear();
        }
    }

    private static void CloseAllWindows()
    {
        Sdl3Window[] windows;
        lock (s_sync)
        {
            if (s_windows.Count == 0)
            {
                return;
            }

            windows = new Sdl3Window[s_windows.Count];
            s_windows.Values.CopyTo(windows, 0);
        }

        foreach (Sdl3Window window in windows)
        {
            window.Close();
        }
    }

    private static uint GetWindowId(in Sdl.Event ev)
    {
        IntPtr window = Sdl.GetWindowFromEvent(in ev);
        return window == IntPtr.Zero ? 0 : Sdl.GetWindowID(window);
    }

    private static bool IsLifecycleEvent(Sdl.EventType type)
    {
        return type is Sdl.EventType.Terminating
            or Sdl.EventType.LowMemory
            or Sdl.EventType.WillEnterBackground
            or Sdl.EventType.DidEnterBackground
            or Sdl.EventType.WillEnterForeground
            or Sdl.EventType.DidEnterForeground;
    }

    private static WindowEventData Translate(Sdl.EventType type, in Sdl.Event ev)
    {
        switch (type)
        {
            case Sdl.EventType.WindowShown:
            case Sdl.EventType.WindowHidden:
            case Sdl.EventType.WindowExposed:
            case Sdl.EventType.WindowMoved:
            case Sdl.EventType.WindowResized:
            case Sdl.EventType.WindowMinimized:
            case Sdl.EventType.WindowMaximized:
            case Sdl.EventType.WindowRestored:
            case Sdl.EventType.WindowMouseEnter:
            case Sdl.EventType.WindowMouseLeave:
            case Sdl.EventType.WindowFocusGained:
            case Sdl.EventType.WindowFocusLost:
            case Sdl.EventType.WindowCloseRequested:
            case Sdl.EventType.WindowDisplayChanged:
            case Sdl.EventType.WindowDisplayScaleChanged:
            case Sdl.EventType.WindowSafeAreaChanged:
            case Sdl.EventType.WindowOccluded:
            case Sdl.EventType.WindowEnterFullscreen:
            case Sdl.EventType.WindowLeaveFullscreen:
                return new WindowEventData
                {
                    Type = type,
                    Int1 = ev.Window.Data1,
                    Int2 = ev.Window.Data2
                };
            case Sdl.EventType.KeyDown:
            case Sdl.EventType.KeyUp:
                return new WindowEventData
                {
                    Type = type,
                    Scancode = ev.Key.Scancode,
                    Mod = ev.Key.Mod,
                    Down = ev.Key.Down,
                    Repeat = ev.Key.Repeat
                };
            case Sdl.EventType.TextInput:
                return new WindowEventData
                {
                    Type = type,
                    Text = Marshal.PtrToStringUTF8(ev.Text.Text)
                };
            case Sdl.EventType.TextEditing:
                return new WindowEventData
                {
                    Type = type,
                    Int1 = ev.Edit.Start,
                    Int2 = ev.Edit.Length,
                    Text = Marshal.PtrToStringUTF8(ev.Edit.Text)
                };
            case Sdl.EventType.MouseMotion:
                return new WindowEventData
                {
                    Type = type,
                    FloatX = ev.Motion.X,
                    FloatY = ev.Motion.Y,
                    FloatXRel = ev.Motion.XRel,
                    FloatYRel = ev.Motion.YRel
                };
            case Sdl.EventType.MouseButtonDown:
            case Sdl.EventType.MouseButtonUp:
                return new WindowEventData
                {
                    Type = type,
                    Button = ev.Button.Button,
                    Down = ev.Button.Down,
                    FloatX = ev.Button.X,
                    FloatY = ev.Button.Y
                };
            case Sdl.EventType.MouseWheel:
                return new WindowEventData
                {
                    Type = type,
                    FloatY = ev.Wheel.Y
                };
            case Sdl.EventType.DropFile:
                return new WindowEventData
                {
                    Type = type,
                    Text = Marshal.PtrToStringUTF8(ev.Drop.Data)
                };
            case Sdl.EventType.FingerDown:
            case Sdl.EventType.FingerUp:
            case Sdl.EventType.FingerMotion:
            case Sdl.EventType.FingerCanceled:
                return new WindowEventData
                {
                    Type = type,
                    TouchDeviceId = ev.TFinger.TouchID,
                    FingerId = ev.TFinger.FingerID,
                    FloatX = ev.TFinger.X,
                    FloatY = ev.TFinger.Y,
                    FloatXRel = ev.TFinger.DX,
                    FloatYRel = ev.TFinger.DY,
                    Pressure = ev.TFinger.Pressure
                };
            case Sdl.EventType.PenProximityIn:
            case Sdl.EventType.PenProximityOut:
                return new WindowEventData
                {
                    Type = type,
                    PenId = ev.PProximity.Which,
                    PenState = ev.PProximity.PenState,
                    PenDeviceType = ev.PProximity.DeviceType
                };
            case Sdl.EventType.PenDown:
            case Sdl.EventType.PenUp:
                return new WindowEventData
                {
                    Type = type,
                    PenId = ev.PTouch.Which,
                    PenState = ev.PTouch.PenState,
                    PenDeviceType = ev.PTouch.DeviceType,
                    FloatX = ev.PTouch.X,
                    FloatY = ev.PTouch.Y
                };
            case Sdl.EventType.PenMotion:
                return new WindowEventData
                {
                    Type = type,
                    PenId = ev.PMotion.Which,
                    PenState = ev.PMotion.PenState,
                    PenDeviceType = ev.PMotion.DeviceType,
                    FloatX = ev.PMotion.X,
                    FloatY = ev.PMotion.Y
                };
            case Sdl.EventType.PenButtonDown:
            case Sdl.EventType.PenButtonUp:
                return new WindowEventData
                {
                    Type = type,
                    PenId = ev.PButton.Which,
                    PenState = ev.PButton.PenState,
                    PenDeviceType = ev.PButton.DeviceType,
                    FloatX = ev.PButton.X,
                    FloatY = ev.PButton.Y,
                    Button = ev.PButton.Button,
                    Down = ev.PButton.Down
                };
            case Sdl.EventType.PenAxis:
                return new WindowEventData
                {
                    Type = type,
                    PenId = ev.PAxis.Which,
                    PenState = ev.PAxis.PenState,
                    PenDeviceType = ev.PAxis.DeviceType,
                    FloatX = ev.PAxis.X,
                    FloatY = ev.PAxis.Y,
                    PenAxis = ev.PAxis.Axis,
                    AxisValue = ev.PAxis.Value
                };
            default:
                return new WindowEventData { Type = type };
        }
    }
}
