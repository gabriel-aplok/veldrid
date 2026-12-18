using Veldrid.Windowing;
using Sdl = global::SDL3.SDL;

namespace Veldrid.SDL3;

internal static class Sdl3InputMapping
{
    public static MouseButton MapMouseButton(byte button)
    {
        return button switch
        {
            1 => MouseButton.Left,
            2 => MouseButton.Middle,
            3 => MouseButton.Right,
            4 => MouseButton.Button1,
            5 => MouseButton.Button2,
            _ => MouseButton.Left
        };
    }

    public static PenAxis MapPenAxis(Sdl.PenAxis axis)
    {
        return axis switch
        {
            Sdl.PenAxis.Pressure => PenAxis.Pressure,
            Sdl.PenAxis.XTilt => PenAxis.XTilt,
            Sdl.PenAxis.YTilt => PenAxis.YTilt,
            Sdl.PenAxis.Distance => PenAxis.Distance,
            Sdl.PenAxis.Rotation => PenAxis.Rotation,
            Sdl.PenAxis.Slider => PenAxis.Slider,
            Sdl.PenAxis.TangetialPressure => PenAxis.TangentialPressure,
            _ => PenAxis.Pressure
        };
    }

    public static ModifierKeys MapModifiers(Sdl.Keymod mod)
    {
        ModifierKeys result = ModifierKeys.None;
        if ((mod & (Sdl.Keymod.LShift | Sdl.Keymod.RShift)) != 0)
        {
            result |= ModifierKeys.Shift;
        }

        if ((mod & (Sdl.Keymod.LAlt | Sdl.Keymod.RAlt)) != 0)
        {
            result |= ModifierKeys.Alt;
        }

        if ((mod & (Sdl.Keymod.LCtrl | Sdl.Keymod.RCtrl)) != 0)
        {
            result |= ModifierKeys.Control;
        }

        if ((mod & (Sdl.Keymod.LGUI | Sdl.Keymod.RGUI)) != 0)
        {
            result |= ModifierKeys.Gui;
        }

        return result;
    }

    public static Key MapKey(Sdl.Scancode scancode)
    {
        return scancode switch
        {
            Sdl.Scancode.A => Key.A,
            Sdl.Scancode.B => Key.B,
            Sdl.Scancode.C => Key.C,
            Sdl.Scancode.D => Key.D,
            Sdl.Scancode.E => Key.E,
            Sdl.Scancode.F => Key.F,
            Sdl.Scancode.G => Key.G,
            Sdl.Scancode.H => Key.H,
            Sdl.Scancode.I => Key.I,
            Sdl.Scancode.J => Key.J,
            Sdl.Scancode.K => Key.K,
            Sdl.Scancode.L => Key.L,
            Sdl.Scancode.M => Key.M,
            Sdl.Scancode.N => Key.N,
            Sdl.Scancode.O => Key.O,
            Sdl.Scancode.P => Key.P,
            Sdl.Scancode.Q => Key.Q,
            Sdl.Scancode.R => Key.R,
            Sdl.Scancode.S => Key.S,
            Sdl.Scancode.T => Key.T,
            Sdl.Scancode.U => Key.U,
            Sdl.Scancode.V => Key.V,
            Sdl.Scancode.W => Key.W,
            Sdl.Scancode.X => Key.X,
            Sdl.Scancode.Y => Key.Y,
            Sdl.Scancode.Z => Key.Z,
            Sdl.Scancode.Alpha1 => Key.Number1,
            Sdl.Scancode.Alpha2 => Key.Number2,
            Sdl.Scancode.Alpha3 => Key.Number3,
            Sdl.Scancode.Alpha4 => Key.Number4,
            Sdl.Scancode.Alpha5 => Key.Number5,
            Sdl.Scancode.Alpha6 => Key.Number6,
            Sdl.Scancode.Alpha7 => Key.Number7,
            Sdl.Scancode.Alpha8 => Key.Number8,
            Sdl.Scancode.Alpha9 => Key.Number9,
            Sdl.Scancode.Alpha0 => Key.Number0,
            Sdl.Scancode.Return => Key.Enter,
            Sdl.Scancode.Escape => Key.Escape,
            Sdl.Scancode.Backspace => Key.BackSpace,
            Sdl.Scancode.Tab => Key.Tab,
            Sdl.Scancode.Space => Key.Space,
            Sdl.Scancode.Minus => Key.Minus,
            Sdl.Scancode.Equals => Key.Plus,
            Sdl.Scancode.Leftbracket => Key.BracketLeft,
            Sdl.Scancode.Rightbracket => Key.BracketRight,
            Sdl.Scancode.Backslash => Key.BackSlash,
            Sdl.Scancode.Semicolon => Key.Semicolon,
            Sdl.Scancode.Apostrophe => Key.Quote,
            Sdl.Scancode.Grave => Key.Grave,
            Sdl.Scancode.Comma => Key.Comma,
            Sdl.Scancode.Period => Key.Period,
            Sdl.Scancode.Slash => Key.Slash,
            Sdl.Scancode.Capslock => Key.CapsLock,
            Sdl.Scancode.F1 => Key.F1,
            Sdl.Scancode.F2 => Key.F2,
            Sdl.Scancode.F3 => Key.F3,
            Sdl.Scancode.F4 => Key.F4,
            Sdl.Scancode.F5 => Key.F5,
            Sdl.Scancode.F6 => Key.F6,
            Sdl.Scancode.F7 => Key.F7,
            Sdl.Scancode.F8 => Key.F8,
            Sdl.Scancode.F9 => Key.F9,
            Sdl.Scancode.F10 => Key.F10,
            Sdl.Scancode.F11 => Key.F11,
            Sdl.Scancode.F12 => Key.F12,
            Sdl.Scancode.Printscreen => Key.PrintScreen,
            Sdl.Scancode.Scrolllock => Key.ScrollLock,
            Sdl.Scancode.Pause => Key.Pause,
            Sdl.Scancode.Insert => Key.Insert,
            Sdl.Scancode.Home => Key.Home,
            Sdl.Scancode.Pageup => Key.PageUp,
            Sdl.Scancode.Delete => Key.Delete,
            Sdl.Scancode.End => Key.End,
            Sdl.Scancode.Pagedown => Key.PageDown,
            Sdl.Scancode.Right => Key.Right,
            Sdl.Scancode.Left => Key.Left,
            Sdl.Scancode.Down => Key.Down,
            Sdl.Scancode.Up => Key.Up,
            Sdl.Scancode.NumLockClear => Key.NumLock,
            Sdl.Scancode.KpDivide => Key.KeypadDivide,
            Sdl.Scancode.KpMultiply => Key.KeypadMultiply,
            Sdl.Scancode.KpMinus => Key.KeypadMinus,
            Sdl.Scancode.KpPlus => Key.KeypadPlus,
            Sdl.Scancode.KpEnter => Key.KeypadEnter,
            Sdl.Scancode.Kp1 => Key.Keypad1,
            Sdl.Scancode.Kp2 => Key.Keypad2,
            Sdl.Scancode.Kp3 => Key.Keypad3,
            Sdl.Scancode.Kp4 => Key.Keypad4,
            Sdl.Scancode.Kp5 => Key.Keypad5,
            Sdl.Scancode.Kp6 => Key.Keypad6,
            Sdl.Scancode.Kp7 => Key.Keypad7,
            Sdl.Scancode.Kp8 => Key.Keypad8,
            Sdl.Scancode.Kp9 => Key.Keypad9,
            Sdl.Scancode.Kp0 => Key.Keypad0,
            Sdl.Scancode.KpPeriod => Key.KeypadPeriod,
            Sdl.Scancode.NonUsBackSlash => Key.NonUSBackSlash,
            Sdl.Scancode.KpEquals => Key.KeypadPlus,
            Sdl.Scancode.F13 => Key.F13,
            Sdl.Scancode.F14 => Key.F14,
            Sdl.Scancode.F15 => Key.F15,
            Sdl.Scancode.F16 => Key.F16,
            Sdl.Scancode.F17 => Key.F17,
            Sdl.Scancode.F18 => Key.F18,
            Sdl.Scancode.F19 => Key.F19,
            Sdl.Scancode.F20 => Key.F20,
            Sdl.Scancode.F21 => Key.F21,
            Sdl.Scancode.F22 => Key.F22,
            Sdl.Scancode.F23 => Key.F23,
            Sdl.Scancode.F24 => Key.F24,
            Sdl.Scancode.Menu => Key.Menu,
            Sdl.Scancode.LCtrl => Key.ControlLeft,
            Sdl.Scancode.LShift => Key.ShiftLeft,
            Sdl.Scancode.LAlt => Key.AltLeft,
            Sdl.Scancode.RCtrl => Key.ControlRight,
            Sdl.Scancode.RShift => Key.ShiftRight,
            Sdl.Scancode.RAlt => Key.AltRight,
            Sdl.Scancode.LGUI => Key.LWin,
            Sdl.Scancode.RGUI => Key.RWin,
            _ => Key.Unknown
        };
    }
}
