using System;
using System.Runtime.InteropServices;

namespace GameProject {
    public static class NativeWindow {
        /// <summary>Gets the system's window from an SDL one. Zero when it isn't supported.</summary>
        public static nint FromSdl(nint window) {
            // On Windows, `mgruntime` hides the SDL functions.
            if (OperatingSystem.IsWindows()) return FindOnWindows();

            // This is an `SDL_SysWMinfo`: the SDL version, then the window system at 4 and its handles at 8.
            byte[] info = new byte[128];
            SDL_GetVersion(info);
            if (SDL_GetWindowWMInfo(window, info) == 0) return 0;

            return BitConverter.ToInt32(info, 4) switch {
                2 => (nint)BitConverter.ToInt64(info, 16), // X11
                4 => (nint)BitConverter.ToInt64(info, 8), // macOS
                _ => 0
            };
        }

        private static nint FindOnWindows() {
            nint window = 0;
            while ((window = FindWindowExW(0, window, "SDL_app", 0)) != 0) {
                GetWindowThreadProcessId(window, out int process);
                if (process == Environment.ProcessId) return window;
            }
            return 0;
        }

        static NativeWindow() {
            // SDL is inside of `mgruntime` with Vulkan, and a library of its own with DesktopGL.
            string sdl = OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib" : "libSDL2-2.0.so.0";
            NativeLibrary.SetDllImportResolver(typeof(NativeWindow).Assembly, (library, assembly, path) => {
                if (library != "SDL2") return 0;
                return NativeLibrary.TryLoad("mgruntime", assembly, path, out nint runtime)
                    ? runtime
                    : NativeLibrary.Load(sdl, assembly, path);
            });
        }

        [DllImport("SDL2")] private static extern void SDL_GetVersion(byte[] version);
        [DllImport("SDL2")] private static extern int SDL_GetWindowWMInfo(nint window, byte[] info);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern nint FindWindowExW(nint parent, nint after, string type, nint title);
        [DllImport("user32")] private static extern int GetWindowThreadProcessId(nint window, out int process);
    }
}
