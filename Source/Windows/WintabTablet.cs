using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Apos.Tablet {
    [SupportedOSPlatform("windows")]
    internal sealed unsafe class WintabTablet : ITablet {
        public static WintabTablet? TryOpen(nint window) {
            try {
                return WTInfoA(0, 0, null) != 0 ? new WintabTablet(window) : null;
            } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException) {
                return null;
            }
        }

        private WintabTablet(nint window) {
            _window = window;
            Connect();
        }

        public TabletApi Api => TabletApi.Wintab;
        public string Name { get; private set; } = "Wintab";
        public bool IsConnected => _handle != 0;
        public bool OwnsCursor => false;
        public TabletPacket State { get; private set; }
        public ReadOnlySpan<TabletPacket> Packets => CollectionsMarshal.AsSpan(_packets);

        public void Update() {
            _packets.Clear();
            if (_isDisposed) return;
            if (_handle == 0) {
                if (Environment.TickCount64 - _lastAttempt < RetryDelay) return;
                Connect();
                if (_handle == 0) return;
            }

            // Another drawing app's context can end up above this one, and it gets the packets.
            bool isForeground = User32.GetForegroundWindow() == _window;
            if (isForeground && !_wasForeground) WTOverlap(_handle, 1);
            _wasForeground = isForeground;

            Point origin = default;
            User32.ClientToScreen(_window, ref origin);

            Packet* buffer = stackalloc Packet[QueueSize];
            int count;
            do {
                count = WTPacketsGet(_handle, QueueSize, buffer);
                for (int i = 0; i < count; i++) {
                    _packets.Add(Convert(buffer[i], origin));
                }
            } while (count == QueueSize);

            if (_packets.Count > 0) State = _packets[^1];
        }

        public void Dispose() {
            _isDisposed = true;
            if (_handle == 0) return;
            WTClose(_handle);
            _handle = 0;
        }

        /// <summary>The driver answers without a tablet, so this fails until one is plugged in.</summary>
        private void Connect() {
            _lastAttempt = Environment.TickCount64;

            uint devices = 0;
            if (WTInfoA(WTI_INTERFACE, IFC_NDEVICES, &devices) == 0 || devices == 0) return;

            LogContext context;
            if (WTInfoA(WTI_DEFSYSCTX, 0, &context) == 0) return;
            if (context.InExtX == 0 || context.InExtY == 0) return;

            // The default is -1, which stands for every device.
            uint device = WTI_DEVICES + (context.Device < devices ? context.Device : 0);
            Axis pressure;
            if (WTInfoA(device, DVC_NPRESSURE, &pressure) == 0 || pressure.Max <= pressure.Min) return;
            Axis* orientation = stackalloc Axis[3];
            _hasTilt = WTInfoA(device, DVC_ORIENTATION, orientation) != 0
                && orientation[0].Resolution != 0 && orientation[1].Resolution != 0;

            context.Options |= CXO_MESSAGES;
            context.PktData = PacketFields;
            context.PktMode = 0;
            context.MoveMask = PacketFields;
            context.BtnUpMask = context.BtnDnMask;
            // The default output is whole pixels. The tablet's own resolution is finer.
            context.OutOrgX = 0;
            context.OutOrgY = 0;
            context.OutExtX = Math.Abs(context.InExtX);
            context.OutExtY = Math.Abs(context.InExtY);
            _context = context;
            _pressure = pressure;

            _handle = WTOpenA(_window, &context, 1);
            if (_handle == 0) return;

            // A failed resize leaves the context with no queue at all, so it has to end on a
            // size the driver takes.
            for (int size = QueueSize; size > 0 && WTQueueSizeSet(_handle, size) == 0; size /= 2) { }

            Name = ReadName(device);
        }

        private TabletPacket Convert(in Packet p, Point origin) {
            float x = WintabMath.ToScreen(p.X, _context.OutExtX, _context.SysOrgX, _context.SysExtX);
            float y = WintabMath.ToScreenFlipped(p.Y, _context.OutExtY, _context.SysOrgY, _context.SysExtY);
            float pressure = (float)((long)p.NormalPressure - _pressure.Min) / (_pressure.Max - _pressure.Min);
            var tilt = _hasTilt ? WintabMath.ToTilt(p.Azimuth, p.Altitude) : default;

            return new TabletPacket(
                x - origin.X, y - origin.Y, Math.Clamp(pressure, 0f, 1f), tilt.X, tilt.Y,
                (TabletButtons)(p.Buttons & 7), (p.Status & TPS_INVERT) != 0
            );
        }

        private static string ReadName(uint device) {
            uint size = WTInfoA(device, DVC_NAME, null);
            if (size is 0 or > 1024) return "Wintab";

            byte[] name = new byte[size];
            fixed (byte* p = name) WTInfoA(device, DVC_NAME, p);
            return Encoding.UTF8.GetString(name).TrimEnd('\0', ' ');
        }

        private readonly nint _window;
        private nint _handle;
        private bool _isDisposed;
        private long _lastAttempt;
        private LogContext _context;
        private Axis _pressure;
        private bool _hasTilt;
        private bool _wasForeground;
        private readonly List<TabletPacket> _packets = [];

        private const int QueueSize = 128;
        private const long RetryDelay = 1000;

        private const uint WTI_INTERFACE = 1;
        private const uint WTI_DEFSYSCTX = 4;
        private const uint WTI_DEVICES = 100;
        private const uint IFC_NDEVICES = 4;
        private const uint DVC_NAME = 1;
        private const uint DVC_NPRESSURE = 15;
        private const uint DVC_ORIENTATION = 17;
        private const uint CXO_MESSAGES = 0x0004;
        private const uint TPS_INVERT = 0x0010;

        // PK_STATUS | PK_BUTTONS | PK_X | PK_Y | PK_NORMAL_PRESSURE | PK_ORIENTATION. The driver
        // lays a packet out from exactly these, so `Packet` has to match.
        private const uint PacketFields = 0x0002 | 0x0040 | 0x0080 | 0x0100 | 0x0400 | 0x1000;

        [StructLayout(LayoutKind.Sequential)]
        private struct Packet {
            public uint Status;
            public uint Buttons;
            public int X;
            public int Y;
            public uint NormalPressure;
            public int Azimuth;
            public int Altitude;
            public int Twist;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Axis {
            public int Min;
            public int Max;
            public uint Units;
            public uint Resolution;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LogContext {
            public fixed byte Name[40];
            public uint Options;
            public uint Status;
            public uint Locks;
            public uint MsgBase;
            public uint Device;
            public uint PktRate;
            public uint PktData;
            public uint PktMode;
            public uint MoveMask;
            public uint BtnDnMask;
            public uint BtnUpMask;
            public int InOrgX;
            public int InOrgY;
            public int InOrgZ;
            public int InExtX;
            public int InExtY;
            public int InExtZ;
            public int OutOrgX;
            public int OutOrgY;
            public int OutOrgZ;
            public int OutExtX;
            public int OutExtY;
            public int OutExtZ;
            public uint SensX;
            public uint SensY;
            public uint SensZ;
            public int SysMode;
            public int SysOrgX;
            public int SysOrgY;
            public int SysExtX;
            public int SysExtY;
            public uint SysSensX;
            public uint SysSensY;
        }

        [DllImport("Wintab32.dll")] private static extern uint WTInfoA(uint category, uint index, void* output);
        [DllImport("Wintab32.dll")] private static extern nint WTOpenA(nint window, LogContext* context, int enable);
        [DllImport("Wintab32.dll")] private static extern int WTClose(nint context);
        [DllImport("Wintab32.dll")] private static extern int WTOverlap(nint context, int toTop);
        [DllImport("Wintab32.dll")] private static extern int WTQueueSizeSet(nint context, int size);
        [DllImport("Wintab32.dll")] private static extern int WTPacketsGet(nint context, int max, Packet* packets);
    }
}
