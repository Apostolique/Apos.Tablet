using System.Runtime.InteropServices;

namespace Apos.Tablet {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Point {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
    }

    internal static partial class User32 {
        [DllImport("user32.dll")] public static extern int ClientToScreen(nint window, ref Point point);
        [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool IsWindow(nint window);
    }
}
