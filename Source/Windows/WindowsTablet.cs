using System;
using System.Runtime.Versioning;

namespace Apos.Tablet {
    /// <summary>Reads from Windows Ink until a Wintab tablet shows up.</summary>
    [SupportedOSPlatform("windows")]
    internal sealed class WindowsTablet : ITablet {
        public static ITablet? TryOpen(nint window) {
            ITablet? wintab = WintabTablet.TryOpen(window);
            if (wintab is null) return WindowsInkTablet.TryOpen(window);
            if (wintab.IsConnected) return wintab;

            ITablet? ink = WindowsInkTablet.TryOpen(window);
            return ink is null ? wintab : new WindowsTablet(wintab, ink);
        }

        private WindowsTablet(ITablet wintab, ITablet ink) {
            _wintab = wintab;
            _ink = ink;
        }

        public TabletApi Api => Current.Api;
        public string Name => Current.Name;
        public bool IsConnected => Current.IsConnected;
        public bool OwnsCursor => Current.OwnsCursor;
        public TabletPacket State => Current.State;
        public ReadOnlySpan<TabletPacket> Packets => Current.Packets;

        public void Update() {
            // Switching mid stroke would lose its lift.
            if (_ink is not null && (_ink.State.Buttons & TabletButtons.Tip) == 0) {
                _wintab.Update();
                if (_wintab.IsConnected) {
                    _ink.Dispose();
                    _ink = null;
                    return;
                }
            }
            Current.Update();
        }

        public void Dispose() {
            _wintab.Dispose();
            _ink?.Dispose();
        }

        private ITablet Current => _ink ?? _wintab;

        private readonly ITablet _wintab;
        private ITablet? _ink;
    }
}
