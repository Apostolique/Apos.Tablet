# Platforms
This page shows which API the library uses on each system, what it can do there, and what to check when a pen doesn't work.

| | Wintab | Windows Ink | XInput2 | AppKit | Pointer Events |
| --- | --- | --- | --- | --- | --- |
| System | Windows | Windows 8+ | Linux | macOS | Browser |
| Pressure | Yes | Yes | Yes | Yes | Yes |
| Tilt | Yes | Yes | Yes | Yes | Yes |
| Eraser | Yes | Yes | Yes | Yes | Yes |
| Lower button | Yes | Yes | Yes | Yes | Yes |
| Upper button | Yes | No | Yes | Yes | No |
| Position | Pixels | Pixels | Pixels | Points | CSS pixels |
| `IsConnected` becomes true | When plugged in | On first hover | When plugged in | On first hover | On first hover |
| Can own the cursor | No | Yes | No | No | Yes |

Tilt and the eraser only work with tablets that have them.

## Windows

There are two APIs for pens on Windows. Wintab comes with the tablet's driver. Windows Ink is built into the system.

By default you get Wintab as soon as its driver reports a tablet, and Windows Ink until then. It switches automatically when a tablet is plugged in.

Though some drivers report a tablet through Wintab and never send anything. You can add a setting that lets people choose:

```csharp
ITablet? tablet = TabletInput.Open(windowHandle, TabletApi.WindowsInk);
```

You can also pass `TabletApi.Wintab`. It returns null when no Wintab driver is installed.

While Windows Ink is open, the library turns off the press and hold gesture and the ripples for your window. Otherwise, Windows delays the start of a stroke to check if it's a right click.

**There's no pressure:** try the other API. Then check for a "Use Windows Ink" option in the tablet's settings, since Windows Ink doesn't get pressure when it's off.

## Linux

The library reads XInput2 on X11. It needs `libX11` and `libXi`, which desktop distributions already have.

On Wayland, it only works with X11 windows, through XWayland. With SDL you can ask for X11 like this:

```
SDL_VIDEODRIVER=x11 ./YourGame
```

`Lower` and `Upper` are X buttons 2 and 3. If someone remaps those in their driver, they change here too.

**There's no pressure:** check that the tablet reports pressure to X:

```
xinput list --long | grep "Abs Pressure"
```

If that prints nothing, the driver doesn't report any.

## macOS

The library watches the events that your app receives, so it doesn't need any permissions.

Positions are in points. On a Retina display, multiply them by the window's `backingScaleFactor` if you draw in pixels.

Side buttons can click while the pen hovers. Read [Pen and mouse](../mouse/README.md#clicks-on-macos) if that makes your app draw.

**There's no pressure:** the vendor's driver has to be installed, and macOS may ask to allow it in the "Security & Privacy" settings.

## Browser

Browsers use Pointer Events. Read [Browser](../browser/README.md).

## See what the pen sends

The repo has an [example](https://github.com/Apostolique/Apos.Tablet/tree/main/Example) that draws with the pen and shows everything it reports. You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) to run it:

```
git clone https://github.com/Apostolique/Apos.Tablet.git
cd Apos.Tablet
dotnet run --project Example/Platforms/DesktopGL
```

The pen draws in white and the mouse draws in gray. If the pen draws in gray, your app only gets a mouse. On Windows, the 1, 2, and 3 keys switch between the APIs.

It also saves what the pen sends to `tablet.log`. If your tablet doesn't work, you can open an [issue](https://github.com/Apostolique/Apos.Tablet/issues) with that file and the name of your tablet.

In your own app, you can print the packets:

```csharp
Console.WriteLine($"{tablet.Api}: {tablet.Name}");

foreach (TabletPacket packet in tablet.Packets) {
    Console.WriteLine(packet);
}
```
