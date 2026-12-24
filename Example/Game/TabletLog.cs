using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Apos.Tablet;
using MonoGame.Framework.Utilities;

namespace GameProject {
    /// <summary>Records what the pen sends, to attach to a bug report.</summary>
    public sealed class TabletLog : IDisposable {
        public TabletLog() {
            // A browser has no folder to save to, so the log goes to its console, without the packets.
            if (!OperatingSystem.IsBrowser()) {
                Path = System.IO.Path.Combine(AppContext.BaseDirectory, "tablet.log");
                _file = new StreamWriter(Path);
            }

            string? version = typeof(ITablet).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            Write($"Apos.Tablet {version}");
            Write($"{RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}, {RuntimeInformation.FrameworkDescription}");
            Write($"{PlatformInfo.MonoGamePlatform}, {PlatformInfo.GraphicsBackend}");
        }

        public string? Path { get; }

        public void Write(string message) {
            if (_file is null) {
                Console.WriteLine(message);
                return;
            }
            _file.WriteLine(message);
            _file.Flush();
        }

        public void Write(double time, in TabletPacket packet) {
            if (_file is null || _packets == MaxPackets) return;

            _packets++;
            _file.WriteLine(FormattableString.Invariant(
                $"{time:0} {packet.X:0.00},{packet.Y:0.00} pressure {packet.Pressure:0.0000} tilt {packet.TiltX:0.0},{packet.TiltY:0.0} {packet.Buttons}{(packet.IsEraser ? " eraser" : "")}"
            ));
            if (_packets == MaxPackets) Write($"Stopped after {MaxPackets} packets");
        }

        public void Dispose() => _file?.Dispose();

        private readonly StreamWriter? _file;
        private int _packets;

        private const int MaxPackets = 50000;
    }
}
