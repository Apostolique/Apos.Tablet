# Getting started
This guide will show you how to read a pen with the Apos.Tablet library.

The library only needs a window. It works with any .NET app that can give you its native handle. I've only used it with MonoGame so far, which has its own [guide](../monogame/README.md).

## Install

Install using the following dotnet command:

```
dotnet add package Apos.Tablet
```

You can find other ways to install it on the [NuGet page](https://www.nuget.org/packages/Apos.Tablet/).

## Open

Import the library with:

```csharp
using Apos.Tablet;
```

Then open the tablet with the handle of your window:

```csharp
ITablet? tablet = TabletInput.Open(windowHandle);
```

The handle depends on the system:

| System | Handle |
| --- | --- |
| Windows | `HWND` |
| Linux | X11 `Window` |
| macOS | `NSWindow` |

`Open` returns null when the system has no API to read a pen from. The tablet can be plugged in later. Browsers don't have window handles, so they use a different function. Read [Browser](../browser/README.md).

Call it from the thread that created the window, and use the tablet from that same thread.

## Read

Call `Update` once per frame, then go through the packets. A packet is one reading from the pen:

```csharp
tablet.Update();

foreach (TabletPacket packet in tablet.Packets) {
    if (packet.Pressure > 0f) {
        DrawTo(packet.X, packet.Y, packet.Pressure);
    }
}
```

`X` and `Y` start from the top left corner of the window's content. `Pressure` goes from 0 to 1, and it's 0 while the pen hovers.

A tablet sends readings faster than most apps draw frames, so there are often a few packets per frame. Draw all of them to keep fast strokes round.

## Close

Dispose the tablet before the window closes:

```csharp
tablet.Dispose();
```

## Follow up

[Packets](../packets/README.md), a guide that covers everything a pen reports.
