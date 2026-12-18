using System;
using System.Runtime.InteropServices;

namespace Veldrid.SDL3;

internal static partial class NativeWindowTheme
{
    private const uint DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const uint DwmwaUseImmersiveDarkMode = 20;

    public static void Apply(IntPtr windowHandle, bool dark)
    {
        if (!OperatingSystem.IsWindows() || windowHandle == IntPtr.Zero)
        {
            return;
        }

        int value = dark ? 1 : 0;
        if (DwmSetWindowAttribute(windowHandle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int)) != 0)
        {
            DwmSetWindowAttribute(windowHandle, DwmwaUseImmersiveDarkModeBefore20H1, ref value, sizeof(int));
        }
    }

    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(IntPtr windowHandle, uint attribute, ref int value, uint size);
}
