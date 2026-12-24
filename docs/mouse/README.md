# Pen and mouse
This guide will show you how to support both a pen and a mouse in the same app.

On desktop, the system moves the mouse with the pen. Touching the tablet presses the left mouse button. Your menus and buttons work with a pen without any extra code. The issue is that a stroke arrives twice, once from the tablet with pressure and once from the mouse without it.

## Give the pen priority

The packets and the mouse don't always show up on the same frame. On macOS the mouse button can be pressed a frame before the packets arrive. When that happens, cancel the mouse stroke:

```csharp
tablet.Update();

bool penTouched = false;
foreach (TabletPacket packet in tablet.Packets) {
    if ((packet.Buttons & TabletButtons.Tip) != 0) penTouched = true;
}
bool penIsDown = penTouched || (tablet.State.Buttons & TabletButtons.Tip) != 0;

if (mouseWasPressed && !penIsDown) _isMouseDrawing = true;
if (mouseWasReleased || penTouched) _isMouseDrawing = false;
```

`mouseWasPressed` is only true on the frame where the button goes down. Otherwise the mouse can take over when the pen lifts.

Check `Tip` here instead of `Pressure`. When the driver scrolls with the pen, the pressure is 0 and the mouse shouldn't draw.

## Side buttons

The side buttons do what they're set to in the tablet's settings, like a right click, a middle click, or a key. Your app receives those as normal mouse and keyboard input.

You can also read `TabletButtons.Lower` and `TabletButtons.Upper` yourself. The driver's action still happens.

### Clicks on macOS

A side button can click while the pen hovers, so a button set to left click draws without touching the tablet. The old Wacom driver I tested on macOS 10.15 does the same with a right click, since MonoGame sees it as a left click. If you don't want hovering to draw, you can ignore the mouse while a side button is held:

```csharp
TabletButtons buttons = tablet.State.Buttons;
bool penClicked = tablet.Api == TabletApi.AppKit
    && (buttons & TabletButtons.Tip) == 0
    && (buttons & (TabletButtons.Lower | TabletButtons.Upper)) != 0;

if (penClicked) _isMouseDrawing = false;
```

Middle clicks work normally.

## The cursor

You can usually draw the cursor at the mouse position. Though with Windows Ink it can lag behind the pen, and in browsers it stops following the pen while it touches. `OwnsCursor` is true when that's the case:

```csharp
Vector2 cursor = tablet.OwnsCursor
    ? new Vector2(tablet.State.X, tablet.State.Y)
    : mousePosition;
```

With Windows Ink, it goes back to false when the pen leaves. In browsers, it goes back to false when the mouse moves.

## Follow up

[MonoGame](../monogame/README.md), a guide on drawing with a pen in a game.
