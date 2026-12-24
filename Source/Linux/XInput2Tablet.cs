using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Apos.Tablet {
    /// <summary>Listens on an X connection of its own for the devices that have a pressure axis.</summary>
    [SupportedOSPlatform("linux")]
    internal sealed class XInput2Tablet : ITablet {
        public static XInput2Tablet? TryOpen(nint window) {
            try {
                nint display = XOpenDisplay(0);
                if (display == 0) return null;

                int major = 2;
                int minor = 2;
                if (XQueryExtension(display, "XInputExtension", out int opcode, out _, out _) == 0
                    || XIQueryVersion(display, ref major, ref minor) != 0) {
                    XCloseDisplay(display);
                    return null;
                }
                return new XInput2Tablet(window, display, opcode);
            } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) {
                return null;
            }
        }

        private XInput2Tablet(nint window, nint display, int opcode) {
            _window = window;
            _display = display;
            _xiOpcode = opcode;
            _absPressure = XInternAtom(display, "Abs Pressure", 0);
            _absTiltX = XInternAtom(display, "Abs Tilt X", 0);
            _absTiltY = XInternAtom(display, "Abs Tilt Y", 0);
            _eventBuffer = Marshal.AllocHGlobal(XEventSize);

            // Ahead of the first look at the devices, so one that shows up in between isn't missed.
            SelectHierarchyEvents();
            RefreshDevices();
        }

        public TabletApi Api => TabletApi.XInput2;
        public string Name { get; private set; } = "XInput2";
        public bool IsConnected => _devices.Count > 0;
        public bool OwnsCursor => false;
        public TabletPacket State { get; private set; }
        public ReadOnlySpan<TabletPacket> Packets => CollectionsMarshal.AsSpan(_packets);

        public void Update() {
            _packets.Clear();
            if (_display == 0) return;

            while (XPending(_display) > 0) {
                XNextEvent(_display, _eventBuffer);
                if (Marshal.ReadInt32(_eventBuffer) != GenericEvent) continue;
                var cookie = Marshal.PtrToStructure<XGenericEventCookie>(_eventBuffer);
                if (cookie.extension != _xiOpcode) continue;
                if (XGetEventData(_display, _eventBuffer) == 0) continue;
                try {
                    cookie = Marshal.PtrToStructure<XGenericEventCookie>(_eventBuffer);
                    HandleEvent(cookie.evtype, cookie.data);
                } finally {
                    XFreeEventData(_display, _eventBuffer);
                }
            }

            if (_packets.Count > 0) State = _packets[^1];
        }

        public void Dispose() {
            if (_display == 0) return;
            Marshal.FreeHGlobal(_eventBuffer);
            XCloseDisplay(_display);
            _display = 0;
            _devices.Clear();
        }

        private void HandleEvent(int evtype, nint data) {
            if (evtype == XI_HierarchyChanged) {
                RefreshDevices();
                return;
            }
            if (evtype != XI_ButtonPress && evtype != XI_ButtonRelease && evtype != XI_Motion) return;

            var e = Marshal.PtrToStructure<XIDeviceEvent>(data);
            if (!_devices.TryGetValue(e.deviceid, out Device? device)) return;

            ReadAxis(e, device.Pressure);
            ReadAxis(e, device.TiltX);
            ReadAxis(e, device.TiltY);

            // The mask is from just before the event.
            uint pressed = e.buttons_mask_len > 0 ? Marshal.ReadByte(e.buttons_mask) : 0u;
            if (e.detail is > 0 and < 8) {
                if (evtype == XI_ButtonPress) pressed |= 1u << e.detail;
                if (evtype == XI_ButtonRelease) pressed &= ~(1u << e.detail);
            }

            Axis pressure = device.Pressure!;
            _packets.Add(new TabletPacket(
                (float)e.event_x, (float)e.event_y,
                (float)Math.Clamp((pressure.Value - pressure.Min) / (pressure.Max - pressure.Min), 0.0, 1.0),
                (float)Math.Clamp(device.TiltX?.Value ?? 0.0, -90.0, 90.0),
                (float)Math.Clamp(device.TiltY?.Value ?? 0.0, -90.0, 90.0),
                (TabletButtons)((pressed >> 1) & 7), device.IsEraser
            ));
        }

        /// <summary>An event only carries the axes that changed, so the others keep their value.</summary>
        private static void ReadAxis(in XIDeviceEvent e, Axis? axis) {
            if (axis is null || !IsBitSet(e.valuators_mask, e.valuators_mask_len, axis.Number)) return;

            int index = 0;
            for (int i = 0; i < axis.Number; i++) {
                if (IsBitSet(e.valuators_mask, e.valuators_mask_len, i)) index++;
            }
            axis.Value = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(e.valuators_values, index * sizeof(double)));
        }

        private static bool IsBitSet(nint mask, int maskLen, int bit) {
            if (bit >= maskLen * 8) return false;
            return (Marshal.ReadByte(mask, bit >> 3) & (1 << (bit & 7))) != 0;
        }

        private void RefreshDevices() {
            var previous = _devices;
            _devices = [];
            List<string> names = [];

            nint infos = XIQueryDevice(_display, XIAllDevices, out int count);
            if (infos == 0) return;
            try {
                int stride = Marshal.SizeOf<XIDeviceInfo>();
                for (int i = 0; i < count; i++) {
                    var info = Marshal.PtrToStructure<XIDeviceInfo>(infos + i * stride);
                    // Masters mirror whichever slave is active.
                    if (info.use != XISlavePointer && info.use != XIFloatingSlave) continue;

                    string name = Marshal.PtrToStringUTF8(info.name) ?? $"device {info.deviceid}";
                    // Drivers list each end of a pen as its own device.
                    var device = new Device { IsEraser = name.Contains("eraser", StringComparison.OrdinalIgnoreCase) };

                    for (int c = 0; c < info.num_classes; c++) {
                        nint cls = Marshal.ReadIntPtr(info.classes, c * IntPtr.Size);
                        if (Marshal.ReadInt32(cls) != XIValuatorClass) continue;
                        var v = Marshal.PtrToStructure<XIValuatorClassInfo>(cls);
                        if (v.max <= v.min) continue;

                        var axis = new Axis { Number = v.number, Min = v.min, Max = v.max, Value = v.value };
                        if (v.label == _absPressure) device.Pressure = axis;
                        else if (v.label == _absTiltX) device.TiltX = axis;
                        else if (v.label == _absTiltY) device.TiltY = axis;
                    }
                    if (device.Pressure is null) continue;

                    _devices[info.deviceid] = previous.TryGetValue(info.deviceid, out Device? known) ? known : device;
                    names.Add(name);
                }
            } finally {
                XIFreeDeviceInfo(infos);
            }

            Name = names.Count > 0 ? string.Join(", ", names) : "XInput2";
            if (_devices.Count > 0) SelectDeviceEvents();
        }

        private void SelectDeviceEvents() {
            nint mask = Marshal.AllocHGlobal(4);
            try {
                Marshal.WriteInt32(mask, (1 << XI_ButtonPress) | (1 << XI_ButtonRelease) | (1 << XI_Motion));
                var masks = new XIEventMask[_devices.Count];
                int i = 0;
                foreach (int deviceid in _devices.Keys) {
                    masks[i++] = new XIEventMask { deviceid = deviceid, mask_len = 4, mask = mask };
                }
                XISelectEvents(_display, _window, masks, masks.Length);
                XFlush(_display);
            } finally {
                Marshal.FreeHGlobal(mask);
            }
        }

        private void SelectHierarchyEvents() {
            nint mask = Marshal.AllocHGlobal(4);
            try {
                Marshal.WriteInt32(mask, 1 << XI_HierarchyChanged);
                var masks = new XIEventMask[] {
                    new() { deviceid = XIAllDevices, mask_len = 4, mask = mask }
                };
                XISelectEvents(_display, XDefaultRootWindow(_display), masks, 1);
                XFlush(_display);
            } finally {
                Marshal.FreeHGlobal(mask);
            }
        }

        private class Axis {
            public int Number;
            public double Min;
            public double Max;
            public double Value;
        }

        private class Device {
            public Axis? Pressure;
            public Axis? TiltX;
            public Axis? TiltY;
            public bool IsEraser;
        }

        private readonly nint _window;
        private nint _display;
        private readonly nint _eventBuffer;
        private readonly int _xiOpcode;
        private readonly nint _absPressure;
        private readonly nint _absTiltX;
        private readonly nint _absTiltY;
        private Dictionary<int, Device> _devices = [];
        private readonly List<TabletPacket> _packets = [];

        private const int GenericEvent = 35;
        private const int XEventSize = 192;
        private const int XIAllDevices = 0;
        private const int XISlavePointer = 3;
        private const int XIFloatingSlave = 5;
        private const int XIValuatorClass = 2;
        private const int XI_ButtonPress = 4;
        private const int XI_ButtonRelease = 5;
        private const int XI_Motion = 6;
        private const int XI_HierarchyChanged = 11;

        [StructLayout(LayoutKind.Sequential)]
        private struct XIEventMask {
            public int deviceid;
            public int mask_len;
            public nint mask;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XIDeviceInfo {
            public int deviceid;
            public nint name;
            public int use;
            public int attachment;
            public int enabled;
            public int num_classes;
            public nint classes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XIValuatorClassInfo {
            public int type;
            public int sourceid;
            public int number;
            public nint label;
            public double min;
            public double max;
            public double value;
            public int resolution;
            public int mode;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct XGenericEventCookie {
            [FieldOffset(0)] public int type;
            [FieldOffset(32)] public int extension;
            [FieldOffset(36)] public int evtype;
            [FieldOffset(40)] public uint cookie;
            [FieldOffset(48)] public nint data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct XIDeviceEvent {
            [FieldOffset(0)] public int type;
            [FieldOffset(32)] public int extension;
            [FieldOffset(36)] public int evtype;
            [FieldOffset(48)] public int deviceid;
            [FieldOffset(52)] public int sourceid;
            [FieldOffset(56)] public int detail;
            [FieldOffset(88)] public double root_x;
            [FieldOffset(96)] public double root_y;
            [FieldOffset(104)] public double event_x;
            [FieldOffset(112)] public double event_y;
            [FieldOffset(120)] public int flags;
            [FieldOffset(128)] public int buttons_mask_len;
            [FieldOffset(136)] public nint buttons_mask;
            [FieldOffset(144)] public int valuators_mask_len;
            [FieldOffset(152)] public nint valuators_mask;
            [FieldOffset(160)] public nint valuators_values;
        }

        private const string LibX11 = "libX11.so.6";
        private const string LibXi = "libXi.so.6";

        [DllImport(LibX11)] private static extern nint XOpenDisplay(nint name);
        [DllImport(LibX11)] private static extern int XCloseDisplay(nint display);
        [DllImport(LibX11)] private static extern int XPending(nint display);
        [DllImport(LibX11)] private static extern int XNextEvent(nint display, nint ev);
        [DllImport(LibX11)] private static extern int XFlush(nint display);
        [DllImport(LibX11)] private static extern int XGetEventData(nint display, nint cookie);
        [DllImport(LibX11)] private static extern void XFreeEventData(nint display, nint cookie);
        [DllImport(LibX11)] private static extern nint XDefaultRootWindow(nint display);
        [DllImport(LibX11, CharSet = CharSet.Ansi)] private static extern int XQueryExtension(nint display, string name, out int opcode, out int firstEvent, out int firstError);
        [DllImport(LibX11, CharSet = CharSet.Ansi)] private static extern nint XInternAtom(nint display, string name, int onlyIfExists);
        [DllImport(LibXi)] private static extern int XIQueryVersion(nint display, ref int major, ref int minor);
        [DllImport(LibXi)] private static extern nint XIQueryDevice(nint display, int deviceid, out int ndevices);
        [DllImport(LibXi)] private static extern void XIFreeDeviceInfo(nint info);
        [DllImport(LibXi)] private static extern int XISelectEvents(nint display, nint window, [In] XIEventMask[] masks, int nmasks);
    }
}
