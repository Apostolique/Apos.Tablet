# MonoGame
This guide will show you how to draw with a pen in a MonoGame game.

Before you start, make sure that you have a valid MonoGame project. You can create a new project by following this [other guide](https://learn-monogame.github.io/how-to/get-started/).

## WindowsDX

Pass `Window.Handle` to `Open`:

```csharp
_tablet = TabletInput.Open(Window.Handle);
```

## DesktopGL

On DesktopGL, `Window.Handle` is an SDL window. This class asks SDL for the system's window. Add it to your project:

```csharp
using System;
using System.Runtime.InteropServices;

public static class NativeWindow {
    /// <summary>Gets the system's window from an SDL one. Zero when it isn't supported.</summary>
    public static nint FromSdl(nint window) {
        byte[] info = new byte[128];
        SDL_GetVersion(info);
        if (SDL_GetWindowWMInfo(window, info) == 0) return 0;

        return BitConverter.ToInt32(info, 4) switch {
            1 => (nint)BitConverter.ToInt64(info, 8), // Windows
            2 => (nint)BitConverter.ToInt64(info, 16), // X11
            4 => (nint)BitConverter.ToInt64(info, 8), // macOS
            _ => 0
        };
    }

    static NativeWindow() {
        // MonoGame ships SDL under a different name on each system.
        string name = OperatingSystem.IsWindows() ? "SDL2.dll"
            : OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib"
            : "libSDL2-2.0.so.0";
        NativeLibrary.SetDllImportResolver(typeof(NativeWindow).Assembly, (library, assembly, path) =>
            library == "SDL2" ? NativeLibrary.Load(name, assembly, path) : 0);
    }

    [DllImport("SDL2")] private static extern void SDL_GetVersion(byte[] version);
    [DllImport("SDL2")] private static extern int SDL_GetWindowWMInfo(nint window, byte[] info);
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

It only draws with a pen. Read [Pen and mouse](../mouse/README.md) to add mouse support. For a full drawing app, you can look at [Mitten](https://github.com/Apostolique/Mitten).

## Follow up

[Platforms](../platforms/README.md), a page on what to expect from each system.
