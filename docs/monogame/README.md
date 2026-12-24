# MonoGame
This guide will show you how to draw with a pen in a MonoGame game.

Before you start, make sure that you have a valid MonoGame project. You can create a new project by following this [other guide](https://learn-monogame.github.io/how-to/get-started/).

## WindowsDX

Pass `Window.Handle` to `Open`:

```csharp
_tablet = TabletInput.Open(Window.Handle);
```

## DesktopGL, Vulkan, and DirectX 12

On the other desktop platforms, `Window.Handle` is an SDL window. This class finds the system's window. Add it to your project:

```csharp
using System;
using System.Runtime.InteropServices;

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
```

It only works in 64-bit games. It returns 0 on native Wayland, which the library [doesn't support](../platforms/README.md#linux):

```csharp
nint window = NativeWindow.FromSdl(Window.Handle);
if (window != 0) _tablet = TabletInput.Open(window);
```

## Example

This is a small drawing game for DesktopGL. It uses [Apos.Shapes](https://github.com/Apostolique/Apos.Shapes) for the lines:

```csharp
using System.Collections.Generic;
using Apos.Shapes;
using Apos.Tablet;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

public class Game1 : Game {
    public Game1() {
        _graphics = new GraphicsDeviceManager(this) {
            GraphicsProfile = GraphicsProfile.HiDef
        };
        IsMouseVisible = true;
    }

    protected override void LoadContent() {
        _sb = new ShapeBatch(GraphicsDevice);

        nint window = NativeWindow.FromSdl(Window.Handle);
        if (window != 0) _tablet = TabletInput.Open(window);
    }

    protected override void UnloadContent() {
        _tablet?.Dispose();
    }

    protected override void Update(GameTime gameTime) {
        if (_tablet != null) {
            _tablet.Update();

            foreach (TabletPacket packet in _tablet.Packets) {
                if (packet.Pressure > 0f) {
                    Vector2 position = new(packet.X, packet.Y);
                    _lines.Add((_last ?? position, position, packet.Pressure * 10f));
                    _last = position;
                } else {
                    _last = null;
                }
            }
        }

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime) {
        GraphicsDevice.Clear(Color.Black);

        _sb.Begin();
        foreach (var (a, b, radius) in _lines) {
            _sb.FillLine(a, b, radius, Color.White);
        }
        _sb.End();

        base.Draw(gameTime);
    }

    GraphicsDeviceManager _graphics;
    ShapeBatch _sb;
    ITablet _tablet;

    Vector2? _last;
    List<(Vector2 A, Vector2 B, float Radius)> _lines = [];
}
```

It only draws with a pen. Read [Pen and mouse](../mouse/README.md) to add mouse support. The repo has a bigger [example](https://github.com/Apostolique/Apos.Tablet/tree/main/Example) with both, for DesktopGL, WindowsDX, Vulkan, DirectX 12, and the browser. For a full drawing app, you can look at [Mitten](https://github.com/Apostolique/Mitten).

## Follow up

[Platforms](../platforms/README.md), a page on what to expect from each system.
