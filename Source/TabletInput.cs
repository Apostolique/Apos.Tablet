using System;
using System.Runtime.Versioning;
using System.Threading.Tasks;

namespace Apos.Tablet {
    /// <summary>Opens pen input for a window.</summary>
    public static class TabletInput {
        /// <summary>Opens pen input for a desktop window.</summary>
        /// <param name="window">The native window: an `HWND` on Windows, an X11 `Window` on Linux,
        /// an `NSWindow` on macOS.</param>
        /// <param name="api">The API to read from.</param>
        /// <returns>Null when the API isn't available on this machine. A tablet doesn't have to be
        /// plugged in yet.</returns>
        /// <exception cref="ArgumentException">The handle is zero, or isn't a window on Windows.</exception>
        public static ITablet? Open(nint window, TabletApi api = TabletApi.Auto) {
            if (window == 0) throw new ArgumentException("The window handle is zero.", nameof(window));

            if (OperatingSystem.IsWindows()) {
                // Wintab opens on anything, and then its positions are off.
                if (!User32.IsWindow(window)) throw new ArgumentException("The handle isn't an HWND.", nameof(window));

                return api switch {
                    TabletApi.Auto => WindowsTablet.TryOpen(window),
                    TabletApi.Wintab => WintabTablet.TryOpen(window),
                    TabletApi.WindowsInk => WindowsInkTablet.TryOpen(window),
                    _ => null
                };
            }
            if (OperatingSystem.IsLinux() && api is (TabletApi.Auto or TabletApi.XInput2)) {
                return XInput2Tablet.TryOpen(window);
            }
            if (OperatingSystem.IsMacOS() && api is (TabletApi.Auto or TabletApi.AppKit)) {
                return AppKitTablet.TryOpen(window);
            }
            return null;
        }

        /// <summary>Opens pen input for a canvas.</summary>
        /// <param name="canvasId">The `id` of the canvas. Positions are in CSS pixels from its
        /// top left corner.</param>
        /// <remarks>
        /// The pen's own mouse and touch events are canceled, so a stroke only arrives here.
        /// </remarks>
        [SupportedOSPlatform("browser")]
        public static async Task<ITablet> OpenBrowserAsync(string canvasId) =>
            await PointerEventsTablet.OpenAsync(canvasId);
    }
}
