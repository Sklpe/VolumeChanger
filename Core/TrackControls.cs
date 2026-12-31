using System.Runtime.InteropServices;
using static VolumeChanger.Core.Strings;

namespace VolumeChanger.Core;

public enum TrackAction { Previous, Next, PlayPause }

public static class TrackControls
{
    internal const uint Marker = 0x56434D4B;
    private const uint Keyboard = 1, Extended = 1, KeyUp = 2;

    public static string Title(this TrackAction action) => action switch
    {
        TrackAction.Previous => T.PreviousTrack,
        TrackAction.Next => T.NextTrack,
        TrackAction.PlayPause => T.PlayPause,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    internal static ushort MediaKey(TrackAction action) => action switch
    {
        TrackAction.Previous => 0xB1,
        TrackAction.Next => 0xB0,
        TrackAction.PlayPause => 0xB3,
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    internal static bool Send(TrackAction action, Shortcut shortcut)
    {
        ushort key = MediaKey(action);
        // A physical media key already reaches Windows through normal input.
        if (shortcut.Contains(key)) return true;
        var press = new Input { Type = Keyboard, Data = new() { Key = key, Flags = Extended, ExtraInfo = Marker } };
        var release = press;
        release.Data.Flags |= KeyUp;
        return SendInput(2, [press, release], Marshal.SizeOf<Input>()) == 2;
    }

    // INPUT contains a union. The trailing 8 bytes account for the difference
    // between MOUSEINPUT (the largest member) and KEYBDINPUT.
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public Payload Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Payload
    {
        public ushort Key, Scan;
        public uint Flags, Time;
        public nuint ExtraInfo;
        public uint Padding1, Padding2;
    }

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int size);
}
