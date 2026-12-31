using System.Runtime.InteropServices;

namespace VolumeChanger.Core;

// A message-only window on the caller's thread works for both WPF and CMD.
// RIDEV_INPUTSINK keeps shortcuts live in the background. Normal keyboard
// delivery stays enabled, including when another application has focus.
internal sealed class RawKeyboard(Action<int, bool> transition)
{
    private const int WmInput = 0x00FF;
    private const uint InputSink = 0x100, Remove = 1, RidInput = 0x10000003;
    private const ushort KeyBreak = 1, Extended = 2;
    private static readonly uint DeviceSize = (uint)Marshal.SizeOf<Device>();
    private static readonly uint HeaderSize = (uint)Marshal.SizeOf<Header>();
    private static readonly uint PacketSize = (uint)Marshal.SizeOf<Packet>();
    private nint window;

    public bool Start()
    {
        window = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, -3 /* HWND_MESSAGE */, 0, 0, 0);
        if (window == 0) return false;
        var keyboard = new Device { Page = 1, Usage = 6, Flags = InputSink, Target = window };
        if (RegisterRawInputDevices(ref keyboard, 1, DeviceSize)) return true;
        DestroyWindow(window);
        window = 0;
        return false;
    }

    public void Stop()
    {
        if (window == 0) return;
        var keyboard = new Device { Page = 1, Usage = 6, Flags = Remove };
        RegisterRawInputDevices(ref keyboard, 1, DeviceSize);
        DestroyWindow(window);
        window = 0;
    }

    public void ProcessMessage(nint target, int message, nint data)
    {
        if (message != WmInput || window == 0 || target != window) return;
        uint size = PacketSize;
        if (GetRawInputData(data, RidInput, out var packet, ref size, HeaderSize) != PacketSize ||
            packet.Header.Type != 1 || packet.VirtualKey == 255 || packet.ExtraInfo == TrackControls.Marker) return;

        // Raw input can report generic Shift/Ctrl/Alt. Track both sides so
        // releasing one of two held modifiers doesn't release the other.
        bool extended = (packet.Flags & Extended) != 0;
        int code = packet.VirtualKey switch
        {
            16 => packet.ScanCode == 0x36 ? 161 : 160,
            17 => extended ? 163 : 162,
            18 => extended ? 165 : 164,
            _ => packet.VirtualKey
        };
        transition(code, (packet.Flags & KeyBreak) == 0);
    }

    public void Pump()
    {
        while (window != 0 && PeekMessageW(out var msg, window, WmInput, WmInput, 1))
        {
            ProcessMessage(msg.Window, msg.Number, msg.LParam);
            DispatchMessageW(ref msg);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Device
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public uint Type, Size;
        public nint Device, WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Packet
    {
        public Header Header;
        public ushort ScanCode, Flags, Reserved, VirtualKey;
        public uint Message, ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Window;
        public int Number;
        public nint WParam, LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string? title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);
    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint data, uint command, out Packet packet, ref uint size, uint headerSize);
    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out Msg msg, nint window, uint first, uint last, uint remove);
    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref Msg msg);
}
