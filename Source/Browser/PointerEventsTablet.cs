using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading.Tasks;

namespace Apos.Tablet {
    [SupportedOSPlatform("browser")]
    internal sealed partial class PointerEventsTablet : ITablet {
        public static async Task<PointerEventsTablet> OpenAsync(string canvasId) {
            // As a `data:` URL so there's no file to serve next to the page.
            using Stream stream = typeof(PointerEventsTablet).Assembly.GetManifestResourceStream("apos-tablet.js")!;
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            await JSHost.ImportAsync(Module, "data:text/javascript;base64," + Convert.ToBase64String(bytes.ToArray()));

            OpenPage(canvasId);
            return new PointerEventsTablet();
        }

        private PointerEventsTablet() { }

        public TabletApi Api => TabletApi.PointerEvents;
        public string Name => "Pointer Events";
        public bool IsConnected { get; private set; }
        public bool OwnsCursor { get; private set; }
        public TabletPacket State { get; private set; }
        public ReadOnlySpan<TabletPacket> Packets => CollectionsMarshal.AsSpan(_packets);

        public void Update() {
            _packets.Clear();

            double[] flat = Drain();
            OwnsCursor = flat[0] != 0;
            for (int i = 1; i + Stride <= flat.Length; i += Stride) {
                int buttons = (int)flat[i + 5];
                bool isEraser = (buttons & 32) != 0;
                TabletButtons pressed = (TabletButtons)(buttons & 3);
                if (isEraser) pressed |= TabletButtons.Tip;

                _packets.Add(new TabletPacket(
                    (float)flat[i], (float)flat[i + 1], (float)flat[i + 2],
                    (float)flat[i + 3], (float)flat[i + 4], pressed, isEraser
                ));
            }

            if (_packets.Count > 0) {
                IsConnected = true;
                State = _packets[^1];
            }
        }

        public void Dispose() {
            if (_isDisposed) return;
            _isDisposed = true;
            ClosePage();
        }

        private bool _isDisposed;
        private readonly List<TabletPacket> _packets = [];

        private const string Module = "apos-tablet";
        private const int Stride = 6;

        [JSImport("open", Module)]
        private static partial void OpenPage(string canvasId);

        [JSImport("close", Module)]
        private static partial void ClosePage();

        /// <summary>Whether the pen owns the cursor, then x, y, pressure, tilt x, tilt y, and
        /// buttons for every reading.</summary>
        [JSImport("drain", Module)]
        [return: JSMarshalAs<JSType.Array<JSType.Number>>]
        private static partial double[] Drain();
    }
}
