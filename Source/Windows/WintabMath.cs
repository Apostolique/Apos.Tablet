using System;

namespace Apos.Tablet {
    internal static class WintabMath {
        /// <summary>Maps one axis of a packet onto the span of the desktop the tablet covers.</summary>
        public static float ToScreen(int value, int extent, int screenOrigin, int screenExtent) =>
            (float)(screenOrigin + (double)value / extent * screenExtent);

        /// <summary>Wintab counts up from the bottom while the desktop counts down from the top.</summary>
        public static float ToScreenFlipped(int value, int extent, int screenOrigin, int screenExtent) =>
            ToScreen(extent - value, extent, screenOrigin, screenExtent);

        /// <summary>Converts Wintab's compass style orientation to tilt from upright.</summary>
        /// <param name="azimuth">Tenths of a degree, clockwise from the top of the tablet.</param>
        /// <param name="altitude">Tenths of a degree above the tablet, negative when flipped to the eraser.</param>
        public static (float X, float Y) ToTilt(int azimuth, int altitude) {
            double a = azimuth / 10.0 * Math.PI / 180.0;
            double b = Math.Abs(altitude) / 10.0 * Math.PI / 180.0;

            double reach = Math.Cos(b);
            double height = Math.Sin(b);
            return (
                (float)(Math.Atan2(Math.Sin(a) * reach, height) * 180.0 / Math.PI),
                (float)(Math.Atan2(-Math.Cos(a) * reach, height) * 180.0 / Math.PI)
            );
        }
    }
}
