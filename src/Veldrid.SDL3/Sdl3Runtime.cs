using System;
using Sdl = global::SDL3.SDL;

namespace Veldrid.SDL3;

internal static class Sdl3Runtime
{
    private static readonly object s_sync = new();
    private static int s_refCount;

    public static void Acquire()
    {
        lock (s_sync)
        {
            if (s_refCount > 0)
            {
                s_refCount++;
                return;
            }

            if (OperatingSystem.IsAndroid())
            {
                Sdl.SetHint(Sdl.Hints.AndroidBlockOnPause, "1");
            }

            if (!Sdl.Init(Sdl.InitFlags.Video))
            {
                throw new InvalidOperationException("SDL3 initialization failed: " + Sdl.GetError());
            }

            Sdl.SetHint(Sdl.Hints.MouseFocusClickthrough, "1");
            Sdl3EventPump.StartWatching();
            s_refCount = 1;
        }
    }

    public static void Release()
    {
        lock (s_sync)
        {
            if (s_refCount == 0)
            {
                return;
            }

            s_refCount--;
            if (s_refCount == 0)
            {
                Sdl3EventPump.StopWatching();
                Sdl.Quit();
            }
        }
    }
}
