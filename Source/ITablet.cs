using System;

namespace Apos.Tablet {
    /// <summary>A source of pen input for one window.</summary>
    public interface ITablet : IDisposable {
        /// <summary>The API the input comes from. Never <see cref="TabletApi.Auto"/>.</summary>
        TabletApi Api { get; }

        /// <summary>The name of the tablet, or of the API when it doesn't name its devices.</summary>
        string Name { get; }

        /// <summary>Whether there is a pen to read from. With Windows Ink, macOS, and browsers, it
        /// becomes true when the pen first hovers over the window. It only becomes false again with
        /// XInput2, when the tablet is unplugged.</summary>
        bool IsConnected { get; }

        /// <summary>Whether <see cref="State"/> is a better cursor position than the system's,
        /// which can lag behind the pen or stop following it.</summary>
        bool OwnsCursor { get; }

        /// <summary>The most recent reading.</summary>
        TabletPacket State { get; }

        /// <summary>Every reading between the last two calls to <see cref="Update"/>, oldest first.</summary>
        ReadOnlySpan<TabletPacket> Packets { get; }

        /// <summary>Collects new readings and drops the previous ones. Call it once per frame,
        /// from the thread that opened the tablet.</summary>
        void Update();
    }
}
