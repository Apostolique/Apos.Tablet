# Packets
This guide will show you what a pen reports and how to turn it into strokes.

`Update` collects every reading since the last time you called it. They end up in `Packets`, oldest first:

```csharp
tablet.Update();

foreach (TabletPacket packet in tablet.Packets) {
    // ...
}
```

`Packets` is a span that the next `Update` reuses, so copy what you want to keep. It's empty when the pen didn't send anything since the last frame, like when it's held still or when it's out of range.

`State` is the most recent reading. Use it when you only need the current position of the pen, like to draw a cursor. Use `Packets` for strokes. A stroke drawn from `State` gets one point per frame, so fast curves turn into visible straight lines.

## What's in a packet

| Field | |
| --- | --- |
| `X`, `Y` | Position from the top left corner of the window's content |
| `Pressure` | 0 to 1 |
| `TiltX`, `TiltY` | Degrees from upright, -90 to 90 |
| `Buttons` | `Tip`, `Lower`, and `Upper` |
| `IsEraser` | Whether the pen is flipped over |

### Position

Positions have fractions. Tablets are a lot more precise than the screen, so don't round them before you draw. They can also be negative or go past the size of the window when the pen leaves it.

They're in pixels on Windows and Linux, in points on macOS, and in CSS pixels in browsers. A Retina display has 2 pixels per point.

### Pressure

A stroke starts when the pressure goes above 0 and ends when it goes back to 0:

```csharp
foreach (TabletPacket packet in tablet.Packets) {
    if (packet.Pressure > 0f) {
        if (!_isDrawing) BeginStroke();
        _isDrawing = true;
        AddPoint(packet.X, packet.Y, packet.Pressure);
    } else if (_isDrawing) {
        _isDrawing = false;
        EndStroke();
    }
}
```

The pressure is linear and raw. Tablet drivers have a setting for how firm the pen feels, so your app doesn't need one.

### Tilt

`TiltX` is positive when the pen leans right. `TiltY` is positive when it leans toward the user. Both are 0 when the pen is upright. They're always 0 on tablets that can't measure tilt.

To get the direction the pen leans in, for example to rotate a brush:

```csharp
float angle = MathF.Atan2(packet.TiltY, packet.TiltX);
```

### Buttons

`Buttons` is a set of flags, so check one with `&`:

```csharp
bool isTouching = (packet.Buttons & TabletButtons.Tip) != 0;
bool isLower = (packet.Buttons & TabletButtons.Lower) != 0;
```

`Tip` is the pen touching the tablet, with either end. `Lower` is the side button closest to the tip and `Upper` is the other one. Windows Ink and browsers don't report `Upper`.

`Tip` can be set while the pressure is 0. Let's say the driver has a side button set to scroll. While that button is held, touching the tablet scrolls, so the driver on macOS reports a pressure of 0. Use `Pressure` to know when to draw.

The driver also does what the button is set to, like a right click. Read [Pen and mouse](../mouse/README.md) to handle that.

### Eraser

`IsEraser` is true while the pen is flipped over to its eraser. It works while the pen hovers, so you can show an eraser cursor before it touches. In browsers it's only true while it touches:

```csharp
Tool tool = tablet.State.IsEraser ? Tool.Eraser : Tool.Brush;
```

## Connecting

`IsConnected` becomes true once there's a pen to read from. Wintab and XInput2 know as soon as the tablet is plugged in. With the others, it becomes true when the pen first hovers over the window.

It only becomes false again with XInput2, when the tablet is unplugged.

`Api` is the API the readings come from. `Name` is the name of the tablet with Wintab and XInput2, and the name of the API with the others. Both are useful in bug reports.

## Follow up

[Pen and mouse](../mouse/README.md), a guide on how to handle the mouse input that a pen also sends.
