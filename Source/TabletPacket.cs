using System;

namespace Apos.Tablet {
    /// <summary>What is pressed on a pen.</summary>
    [Flags]
    public enum TabletButtons {
        /// <summary>Nothing is pressed.</summary>
        None = 0,
        /// <summary>The tip or the eraser is touching the tablet.</summary>
        Tip = 1,
        /// <summary>The button closest to the tip.</summary>
        Lower = 2,
        /// <summary>The button furthest from the tip. Windows Ink and browsers don't report it.</summary>
        Upper = 4
    }

    /// <summary>One reading from a pen.</summary>
    /// <param name="X">Pixels, or points on macOS, from the left edge of the window's content.</param>
    /// <param name="Y">Pixels, or points on macOS, from the top edge of the window's content.</param>
    /// <param name="Pressure">From 0 to 1. 0 while the pen hovers. It can also be 0 during a contact,
    /// like when the driver scrolls with the pen, so only draw above 0.</param>
    /// <param name="TiltX">Degrees from upright, from -90 to 90. Positive leans right.</param>
    /// <param name="TiltY">Degrees from upright, from -90 to 90. Positive leans toward the user.</param>
    /// <param name="Buttons">What is pressed.</param>
    /// <param name="IsEraser">Whether the pen is flipped over to its eraser.</param>
    public readonly record struct TabletPacket(
        float X, float Y, float Pressure, float TiltX, float TiltY, TabletButtons Buttons, bool IsEraser
    );
}
