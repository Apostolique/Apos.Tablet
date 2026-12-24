# Browser
This guide will show you how to read a pen in a .NET app that runs in the browser.

In a browser, you open the tablet with the `id` of your canvas. It's async because it loads some JavaScript:

```html
<canvas id="canvas"></canvas>
```

```csharp
ITablet tablet = await TabletInput.OpenBrowserAsync("canvas");
```

After that, it works like on the other platforms. You don't have to add a JavaScript file to your page.

With MonoGame, `LoadContent` can't wait on anything, so open the tablet in `Program.cs` before the game starts and hand it to the game:

```csharp
ITablet tablet = await TabletInput.OpenBrowserAsync("canvas");

await BrowserGame.RunAsync(new Game1(tablet));
```

## Mouse and touch

A browser normally sends mouse and touch events for a pen too. The library cancels those, so strokes only arrive as packets.

That also means the mouse position stops following the pen while it touches. Use `tablet.State` for the cursor while `tablet.OwnsCursor` is true. Menus that only read the mouse won't react to the pen, so make them read `tablet.State` too.

Packets only come from pens.

## High-DPI screens

Positions are in CSS pixels. If your canvas has more pixels than that, multiply the positions by `window.devicePixelRatio`:

```csharp
float x = packet.X * devicePixelRatio;
float y = packet.Y * devicePixelRatio;
```

## No pressure on Windows

On Windows, browsers read pens through Windows Ink. If every stroke has the same width, make sure that Windows Ink is enabled in the tablet's settings. The Wacom driver calls it "Use Windows Ink".

Without it, the browser sees the pen as a mouse and there are no packets.

## Limits

The upper side button isn't reported, since browsers only have one button for the side of a pen.

The JavaScript loads from a `data:` URL. If your page has a content security policy, its `script-src` has to allow `data:`.

## Follow up

[Platforms](../platforms/README.md), a page on what to expect from each system.
