namespace Apos.Tablet {
    /// <summary>The system API pen input is read from.</summary>
    public enum TabletApi {
        /// <summary>Picks for you. On Windows that's Wintab as soon as its driver reports a
        /// tablet, and Windows Ink until then.</summary>
        Auto,
        /// <summary>Windows, through the tablet vendor's driver.</summary>
        Wintab,
        /// <summary>Windows, through the pen support built into the system.</summary>
        WindowsInk,
        /// <summary>Linux, on X11 or XWayland.</summary>
        XInput2,
        /// <summary>macOS.</summary>
        AppKit,
        /// <summary>The browser. Opened with <see cref="TabletInput.OpenBrowserAsync"/>.</summary>
        PointerEvents
    }
}
