using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Apos.Tablet {
    /// <summary>Reads the `WM_POINTER` messages of a window by standing in front of its window
    /// procedure. Every message still goes through, so the window sees the pen as a mouse too.</summary>
    [SupportedOSPlatform("windows")]
    internal sealed unsafe class WindowsInkTablet : ITablet {
        public static WindowsInkTablet? TryOpen(nint window) {
            if (!OperatingSystem.IsWindowsVersionAtLeast(6, 2)) return null;

            var tablet = new WindowsInkTablet(window);
            return tablet._previousProc != 0 ? tablet : null;
        }

        private WindowsInkTablet(nint window) {
            _window = window;
            _proc = WindowProc;
            _procPointer = Marshal.GetFunctionPointerForDelegate(_proc);
            _previousProc = SetWindowProc(window, _procPointer);
            if (_previousProc == 0) return;

            // Without these, Windows holds a press back to see if it becomes a right click or a
            // flick, and draws ripples over the stroke.
            SetPropW(window, GestureProperty, GestureFlags);
            SetFeedback(false);
        }

        public TabletApi Api => TabletApi.WindowsInk;
        public string Name => "Windows Ink";
        public bool IsConnected { get; private set; }
        public bool OwnsCursor { get; private set; }
        public TabletPacket State { get; private set; }
        public ReadOnlySpan<TabletPacket> Packets => CollectionsMarshal.AsSpan(_packets);

        public void Update() {
            _packets.Clear();
            (_packets, _incoming) = (_incoming, _packets);
        }

        public void Dispose() {
            if (_isDisposed) return;
            _isDisposed = true;

            if (!IsWindow(_window)) return;
            RemovePropW(_window, GestureProperty);
            SetFeedback(true);

            if (GetWindowProc(_window) == _procPointer) {
                SetWindowProc(_window, _previousProc);
            } else {
                // Something else stands in front of the window now and still calls this one.
                lock (_orphans) _orphans.Add(this);
            }
        }

        private nint WindowProc(nint window, uint message, nint wParam, nint lParam) {
            if (!_isDisposed) {
                switch (message) {
                    case WM_POINTERENTER:
                    case WM_POINTERUPDATE:
                    case WM_POINTERDOWN:
                    case WM_POINTERUP:
                        ReadPointer((uint)(wParam & 0xFFFF));
                        break;
                    case WM_POINTERLEAVE:
                    case WM_POINTERCAPTURECHANGED:
                        if ((uint)(wParam & 0xFFFF) == _pointerId) Leave();
                        break;
                    case WM_DISPLAYCHANGE:
                        _device = 0;
                        break;
                    case WM_TABLET_QUERYSYSTEMGESTURESTATUS:
                        return GestureFlags;
                }
            }
            return CallWindowProcW(_previousProc, window, message, wParam, lParam);
        }

        private void ReadPointer(uint id) {
            if (GetPointerType(id, out int type) == 0 || type != PT_PEN) return;

            _pointerId = id;
            IsConnected = true;
            OwnsCursor = true;

            // A message stands for every reading since the last one, newest first.
            uint count = (uint)_history.Length;
            fixed (PenInfo* p = _history) {
                if (GetPointerPenInfoHistory(id, ref count, p) == 0) return;
            }
            if (count > _history.Length) {
                _history = new PenInfo[count];
                fixed (PenInfo* p = _history) {
                    if (GetPointerPenInfoHistory(id, ref count, p) == 0) return;
                }
            }

            Point origin = default;
            User32.ClientToScreen(_window, ref origin);
            for (int i = (int)Math.Min(count, _history.Length) - 1; i >= 0; i--) {
                Add(Convert(_history[i], origin));
            }
        }

        private void Leave() {
            OwnsCursor = false;
            _pointerId = 0;
            // Losing the pen mid stroke skips the message for the lift.
            if ((State.Buttons & TabletButtons.Tip) != 0) {
                Add(State with { Pressure = 0f, Buttons = State.Buttons & ~TabletButtons.Tip });
            }
        }

        private void Add(TabletPacket packet) {
            _incoming.Add(packet);
            State = packet;
        }

        private TabletPacket Convert(in PenInfo pen, Point origin) {
            bool isTouching = (pen.Pointer.Flags & POINTER_FLAG_INCONTACT) != 0;

            float pressure = 0f;
            if (isTouching) {
                // Pens without a sensor still draw, and a light touch can round down to nothing.
                pressure = (pen.Mask & PEN_MASK_PRESSURE) != 0
                    ? Math.Clamp(pen.Pressure / MaxPressure, 1f / MaxPressure, 1f)
                    : 1f;
            }

            TabletButtons buttons = TabletButtons.None;
            if (isTouching) buttons |= TabletButtons.Tip;
            if ((pen.PenFlags & PEN_FLAG_BARREL) != 0) buttons |= TabletButtons.Lower;

            var (x, y) = ToScreen(pen.Pointer);
            return new TabletPacket(
                x - origin.X, y - origin.Y, pressure,
                (pen.Mask & PEN_MASK_TILT_X) != 0 ? pen.TiltX : 0f,
                (pen.Mask & PEN_MASK_TILT_Y) != 0 ? pen.TiltY : 0f,
                buttons, (pen.PenFlags & (PEN_FLAG_INVERTED | PEN_FLAG_ERASER)) != 0
            );
        }

        /// <summary>The pixel location is rounded, so this goes through the tablet's own units.</summary>
        private (float X, float Y) ToScreen(in PointerInfo pointer) {
            Point pixel = pointer.PixelLocationRaw;

            if (pointer.SourceDevice != _device) {
                _device = pointer.SourceDevice;
                _hasRects = GetPointerDeviceRects(_device, out _deviceRect, out _displayRect) != 0
                    && _deviceRect.Width > 0 && _deviceRect.Height > 0;
            }
            if (!_hasRects) return (pixel.X, pixel.Y);

            double fx = (double)(pointer.HimetricLocationRaw.X - _deviceRect.Left) / _deviceRect.Width;
            double fy = (double)(pointer.HimetricLocationRaw.Y - _deviceRect.Top) / _deviceRect.Height;
            float x = (float)(_displayRect.Left + fx * _displayRect.Width);
            float y = (float)(_displayRect.Top + fy * _displayRect.Height);

            // Rotated and rescaled displays can disagree with the rectangles.
            bool agrees = MathF.Abs(x - pixel.X) <= 2f && MathF.Abs(y - pixel.Y) <= 2f;
            return agrees ? (x, y) : (pixel.X, pixel.Y);
        }

        private void SetFeedback(bool isDefault) {
            int enabled = 0;
            for (int type = FEEDBACK_PEN_BARRELVISUALIZATION; type <= FEEDBACK_PEN_RIGHTTAP; type++) {
                if (isDefault) {
                    SetWindowFeedbackSetting(_window, type, 0, 0, null);
                } else {
                    SetWindowFeedbackSetting(_window, type, 0, sizeof(int), &enabled);
                }
            }
        }

        private readonly nint _window;
        private readonly WindowProcDelegate _proc;
        private readonly nint _procPointer;
        private readonly nint _previousProc;
        private bool _isDisposed;

        private uint _pointerId;
        private nint _device;
        private bool _hasRects;
        private Rect _deviceRect;
        private Rect _displayRect;
        private PenInfo[] _history = new PenInfo[32];
        private List<TabletPacket> _packets = [];
        private List<TabletPacket> _incoming = [];

        private static readonly List<WindowsInkTablet> _orphans = [];

        private const float MaxPressure = 1024f;
        private const string GestureProperty = "MicrosoftTabletPenServiceProperty";
        // Press and hold, tap feedback, barrel feedback, and flicks.
        private const int GestureFlags = 0x00000001 | 0x00000008 | 0x00000010 | 0x00010000;

        private const int GWLP_WNDPROC = -4;
        private const uint WM_DISPLAYCHANGE = 0x007E;
        private const uint WM_POINTERUPDATE = 0x0245;
        private const uint WM_POINTERDOWN = 0x0246;
        private const uint WM_POINTERUP = 0x0247;
        private const uint WM_POINTERENTER = 0x0249;
        private const uint WM_POINTERLEAVE = 0x024A;
        private const uint WM_POINTERCAPTURECHANGED = 0x024C;
        private const uint WM_TABLET_QUERYSYSTEMGESTURESTATUS = 0x02CC;
        private const int PT_PEN = 3;
        private const uint POINTER_FLAG_INCONTACT = 0x0004;
        private const uint PEN_FLAG_BARREL = 1;
        private const uint PEN_FLAG_INVERTED = 2;
        private const uint PEN_FLAG_ERASER = 4;
        private const uint PEN_MASK_PRESSURE = 1;
        private const uint PEN_MASK_TILT_X = 4;
        private const uint PEN_MASK_TILT_Y = 8;
        private const int FEEDBACK_PEN_BARRELVISUALIZATION = 2;
        private const int FEEDBACK_PEN_RIGHTTAP = 6;

        [StructLayout(LayoutKind.Sequential)]
        private struct PointerInfo {
            public int Type;
            public uint Id;
            public uint FrameId;
            public uint Flags;
            public nint SourceDevice;
            public nint Target;
            public Point PixelLocation;
            public Point HimetricLocation;
            public Point PixelLocationRaw;
            public Point HimetricLocationRaw;
            public uint Time;
            public uint HistoryCount;
            public int InputData;
            public uint KeyStates;
            public ulong PerformanceCount;
            public int ButtonChangeType;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PenInfo {
            public PointerInfo Pointer;
            public uint PenFlags;
            public uint Mask;
            public uint Pressure;
            public uint Rotation;
            public int TiltX;
            public int TiltY;
        }

        private delegate nint WindowProcDelegate(nint window, uint message, nint wParam, nint lParam);

        // 32 bit Windows only has the versions without `Ptr`.
        private static nint SetWindowProc(nint window, nint proc) => IntPtr.Size == 8
            ? SetWindowLongPtrW(window, GWLP_WNDPROC, proc)
            : SetWindowLongW(window, GWLP_WNDPROC, (int)proc);
        private static nint GetWindowProc(nint window) => IntPtr.Size == 8
            ? GetWindowLongPtrW(window, GWLP_WNDPROC)
            : GetWindowLongW(window, GWLP_WNDPROC);

        [DllImport("user32.dll")] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
        [DllImport("user32.dll")] private static extern int SetWindowLongW(nint window, int index, int value);
        [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
        [DllImport("user32.dll")] private static extern int GetWindowLongW(nint window, int index);
        [DllImport("user32.dll")] private static extern nint CallWindowProcW(nint previous, nint window, uint message, nint wParam, nint lParam);
        [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int SetPropW(nint window, string name, nint value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint RemovePropW(nint window, string name);
        [DllImport("user32.dll")] private static extern int SetWindowFeedbackSetting(nint window, int feedback, uint flags, int size, void* configuration);
        [DllImport("user32.dll")] private static extern int GetPointerType(uint id, out int type);
        [DllImport("user32.dll")] private static extern int GetPointerPenInfoHistory(uint id, ref uint count, PenInfo* info);
        [DllImport("user32.dll")] private static extern int GetPointerDeviceRects(nint device, out Rect deviceRect, out Rect displayRect);
    }
}
