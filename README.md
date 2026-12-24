# Apos.Tablet

Pen tablet input for .NET.

[![Discord](https://img.shields.io/discord/355231098122272778.svg)](https://discord.gg/MonoGame)

## Documentation

* [Getting started](https://apostolique.github.io/Apos.Tablet/getting-started/)
* [Packets](https://apostolique.github.io/Apos.Tablet/packets/)
* [Pen and mouse](https://apostolique.github.io/Apos.Tablet/mouse/)
* [MonoGame](https://apostolique.github.io/Apos.Tablet/monogame/)
* [Browser](https://apostolique.github.io/Apos.Tablet/browser/)
* [Platforms](https://apostolique.github.io/Apos.Tablet/platforms/)

## Build

[![NuGet](https://img.shields.io/nuget/v/Apos.Tablet.svg)](https://www.nuget.org/packages/Apos.Tablet/) [![NuGet](https://img.shields.io/nuget/dt/Apos.Tablet.svg)](https://www.nuget.org/packages/Apos.Tablet/)

## Features

* Position with fractions of a pixel, pressure, tilt, pen buttons, and eraser
* Every reading between two frames, so fast strokes stay round
* Tablets can be plugged in after the app starts
* Windows (Wintab and Windows Ink), Linux (X11 and XWayland), macOS, and browsers
* No dependencies

## Getting started

Install with:

```
dotnet add package Apos.Tablet
```

Give it the native handle of your window:

```csharp
using Apos.Tablet;

ITablet? tablet = TabletInput.Open(windowHandle);
```

It returns null when the system has no API to read a pen from. Call `Update` once per frame, then read the packets:

```csharp
tablet.Update();

foreach (TabletPacket packet in tablet.Packets) {
    if (packet.Pressure > 0f) {
        DrawTo(packet.X, packet.Y, packet.Pressure);
    }
}
```

Read the [Getting started](https://apostolique.github.io/Apos.Tablet/getting-started/) guide for the rest.

## Other projects you might like

* [Apos.Input](https://github.com/Apostolique/Apos.Input) - Input library for MonoGame.
* [Apos.Shapes](https://github.com/Apostolique/Apos.Shapes) - Shape rendering in MonoGame.
* [Mitten](https://github.com/Apostolique/Mitten) - Infinite canvas drawing application.
