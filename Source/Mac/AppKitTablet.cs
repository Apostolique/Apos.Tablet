using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Apos.Tablet {
    /// <summary>Watches the application's own events. macOS adds the pen's readings to its mouse
    /// events, and sends the ones in between as tablet events.</summary>
    [SupportedOSPlatform("macos")]
    internal sealed unsafe class AppKitTablet : ITablet {
        public static AppKitTablet? TryOpen(nint window) {
            nint eventClass = objc_getClass("NSEvent");
            return eventClass != 0 ? new AppKitTablet(window, eventClass) : null;
        }

        private AppKitTablet(nint window, nint eventClass) {
            _window = window;
            _eventClass = eventClass;

            // Otherwise macOS merges the moves the app was too slow to pick up.
            _wasCoalescing = SendByte(eventClass, _isMouseCoalescingEnabled) != 0;
            SendSetBool(eventClass, _setMouseCoalescingEnabled, 0);

            _self = GCHandle.Alloc(this);
            _descriptor = (BlockDescriptor*)NativeMemory.AllocZeroed((nuint)sizeof(BlockDescriptor));
            _descriptor->Size = (nuint)sizeof(Block);
            // A global block is never copied, so the pointer at the end of it stays valid.
            _block = (Block*)NativeMemory.AllocZeroed((nuint)sizeof(Block));
            _block->Isa = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock");
            _block->Flags = BLOCK_IS_GLOBAL;
            _block->Invoke = &OnEvent;
            _block->Descriptor = _descriptor;
            _block->Tablet = GCHandle.ToIntPtr(_self);

            _monitor = SendMonitor(eventClass, _addLocalMonitor, EventMask, _block);
        }

        public TabletApi Api => TabletApi.AppKit;
        public string Name => "AppKit";
        public bool IsConnected { get; private set; }
        public bool OwnsCursor => false;
        public TabletPacket State { get; private set; }
        public ReadOnlySpan<TabletPacket> Packets => CollectionsMarshal.AsSpan(_packets);

        public void Update() {
            _packets.Clear();
            (_packets, _incoming) = (_incoming, _packets);
        }

        public void Dispose() {
            if (_isDisposed) return;
            _isDisposed = true;

            if (_monitor != 0) SendSetPointer(_eventClass, _removeMonitor, _monitor);
            SendSetBool(_eventClass, _setMouseCoalescingEnabled, _wasCoalescing ? (byte)1 : (byte)0);
            NativeMemory.Free(_block);
            NativeMemory.Free(_descriptor);
            _self.Free();
        }

        /// <summary>Runs before the application handles an event, and hands it on untouched.</summary>
        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
        private static nint OnEvent(Block* block, nint e) {
            if (GCHandle.FromIntPtr(block->Tablet).Target is AppKitTablet tablet) tablet.Read(e);
            return e;
        }

        private void Read(nint e) {
            nuint type = SendUnsigned(e, _type);
            // Asking an event for something its type doesn't have throws, and nothing here
            // could catch it.
            short subtype = type is TabletPoint or TabletProximity ? (short)0 : SendShort(e, _subtype);

            if (type == TabletProximity || subtype == SubtypeProximity) {
                ReadProximity(e);
            } else if (type == TabletPoint || subtype == SubtypePoint) {
                if (SendPointer(e, _eventWindow) == _window) ReadPoint(e);
            }
        }

        private void ReadProximity(nint e) {
            if (SendByte(e, _isEnteringProximity) != 0) {
                _isEraser = SendUnsigned(e, _pointingDeviceType) == PointingDeviceEraser;
                IsConnected = true;
            } else if (State.Buttons != TabletButtons.None) {
                Add(State with { Pressure = 0f, Buttons = TabletButtons.None });
            }
        }

        private void ReadPoint(nint e) {
            // The bits line up with `TabletButtons`. The type of the event says nothing about the
            // tip, since a side button can click the left mouse button at full pressure.
            var buttons = (TabletButtons)(SendUnsigned(e, _buttonMask) & 7);

            // Zero while touching is a real reading. The driver sends it when it uses the pen for
            // something else, like scrolling with a button held.
            float pressure = (buttons & TabletButtons.Tip) != 0 ? Math.Clamp(SendFloat(e, _pressure), 0f, 1f) : 0f;

            nint view = SendPointer(_window, _contentView);
            CGPoint position = SendConvert(view, _convertPointFromView, SendPoint(e, _locationInWindow), 0);
            CGPoint tilt = SendPoint(e, _tilt);

            IsConnected = true;
            Add(new TabletPacket(
                // AppKit counts up from the bottom.
                (float)position.X, (float)(GetBounds(view).Height - position.Y), pressure,
                (float)(tilt.X * 90.0), (float)(-tilt.Y * 90.0), buttons, _isEraser
            ));
        }

        private void Add(TabletPacket packet) {
            _incoming.Add(packet);
            State = packet;
        }

        private static CGRect GetBounds(nint view) {
            // Intel returns a struct this big through a function of its own.
            if (RuntimeInformation.ProcessArchitecture == Architecture.X64) {
                SendRectStret(out CGRect rect, view, _bounds);
                return rect;
            }
            return SendRect(view, _bounds);
        }

        private readonly nint _window;
        private readonly nint _eventClass;
        private readonly nint _monitor;
        private readonly bool _wasCoalescing;
        private GCHandle _self;
        private readonly Block* _block;
        private readonly BlockDescriptor* _descriptor;
        private bool _isDisposed;
        private bool _isEraser;
        private List<TabletPacket> _packets = [];
        private List<TabletPacket> _incoming = [];

        private const nuint TabletPoint = 23;
        private const nuint TabletProximity = 24;
        private const short SubtypePoint = 1;
        private const short SubtypeProximity = 2;
        private const nuint PointingDeviceEraser = 3;
        private const int BLOCK_IS_GLOBAL = 1 << 28;

        // Every mouse button going down, up, and dragging, the mouse moving, and the pen.
        private const ulong EventMask =
            1ul << 1 | 1ul << 2 | 1ul << 3 | 1ul << 4 | 1ul << 5 | 1ul << 6 | 1ul << 7
            | 1ul << 23 | 1ul << 24 | 1ul << 25 | 1ul << 26 | 1ul << 27;

        private static readonly nint _type = sel_registerName("type");
        private static readonly nint _subtype = sel_registerName("subtype");
        private static readonly nint _eventWindow = sel_registerName("window");
        private static readonly nint _isEnteringProximity = sel_registerName("isEnteringProximity");
        private static readonly nint _pointingDeviceType = sel_registerName("pointingDeviceType");
        private static readonly nint _buttonMask = sel_registerName("buttonMask");
        private static readonly nint _pressure = sel_registerName("pressure");
        private static readonly nint _tilt = sel_registerName("tilt");
        private static readonly nint _locationInWindow = sel_registerName("locationInWindow");
        private static readonly nint _contentView = sel_registerName("contentView");
        private static readonly nint _bounds = sel_registerName("bounds");
        private static readonly nint _convertPointFromView = sel_registerName("convertPoint:fromView:");
        private static readonly nint _addLocalMonitor = sel_registerName("addLocalMonitorForEventsMatchingMask:handler:");
        private static readonly nint _removeMonitor = sel_registerName("removeMonitor:");
        private static readonly nint _isMouseCoalescingEnabled = sel_registerName("isMouseCoalescingEnabled");
        private static readonly nint _setMouseCoalescingEnabled = sel_registerName("setMouseCoalescingEnabled:");

        /// <summary>How the compiler lays out an Objective-C block, with a pointer of ours after it.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Block {
            public nint Isa;
            public int Flags;
            public int Reserved;
            public delegate* unmanaged[Cdecl]<Block*, nint, nint> Invoke;
            public BlockDescriptor* Descriptor;
            public nint Tablet;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BlockDescriptor {
            public nuint Reserved;
            public nuint Size;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CGPoint {
            public double X;
            public double Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CGRect {
            public double X;
            public double Y;
            public double Width;
            public double Height;
        }

        private const string LibObjC = "/usr/lib/libobjc.A.dylib";

        [DllImport(LibObjC)] private static extern nint objc_getClass(string name);
        [DllImport(LibObjC)] private static extern nint sel_registerName(string name);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern nint SendPointer(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern nuint SendUnsigned(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern short SendShort(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern byte SendByte(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern float SendFloat(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern CGPoint SendPoint(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern CGRect SendRect(nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend_stret")] private static extern void SendRectStret(out CGRect rect, nint self, nint selector);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern CGPoint SendConvert(nint self, nint selector, CGPoint point, nint view);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern void SendSetBool(nint self, nint selector, byte value);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern void SendSetPointer(nint self, nint selector, nint value);
        [DllImport(LibObjC, EntryPoint = "objc_msgSend")] private static extern nint SendMonitor(nint self, nint selector, ulong mask, Block* handler);
    }
}
