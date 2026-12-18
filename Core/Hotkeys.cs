using System.Runtime.InteropServices;

namespace VolumeChanger.Core;

[Flags]
public enum Mods { Alt = 1, Ctrl = 2, Shift = 4 }

public readonly record struct Shortcut(int Code, Mods Modifiers = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int[]? ExtraCodes = null)
{
    public static Shortcut FromKeys(IEnumerable<int> codes, Mods modifiers)
    {
        int[] ordered = codes.Distinct().Order().ToArray();
        return ordered.Length == 0 ? default : new(ordered[0], modifiers, ordered.Length > 1 ? ordered[1..] : null);
    }

    public bool Equals(Shortcut other) => Code == other.Code && Modifiers == other.Modifiers &&
        ExtraCodes.AsSpan().SequenceEqual(other.ExtraCodes);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Code);
        hash.Add(Modifiers);
        if (ExtraCodes != null) foreach (var code in ExtraCodes) hash.Add(code);
        return hash.ToHashCode();
    }

    public bool Includes(Shortcut other) => Modifiers == other.Modifiers && Contains(other.Code)
        && (other.ExtraCodes == null || other.ExtraCodes.All(Contains));

    internal bool Contains(int code) => Code == code || (ExtraCodes?.Contains(code) ?? false);

    private static bool IsMainKey(int code) => code is >= 8 and <= 254 and not (16 or 17 or 18 or 91 or 92)
        and not (>= 160 and <= 165) and not 231;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid
    {
        get
        {
            if (!IsMainKey(Code) || (Modifiers & ~(Mods.Alt | Mods.Ctrl | Mods.Shift)) != 0) return false;
            if (ExtraCodes == null) return Modifiers != 0 || Code is not (27 or 46);
            int previous = Code;
            foreach (int code in ExtraCodes)
            {
                if (!IsMainKey(code) || code <= previous) return false;
                previous = code;
            }
            return ExtraCodes.Length > 0;
        }
    }

    public static string Prefix(Mods mods) =>
        (mods.HasFlag(Mods.Ctrl) ? "Ctrl+" : "") +
        (mods.HasFlag(Mods.Alt) ? "Alt+" : "") +
        (mods.HasFlag(Mods.Shift) ? "Shift+" : "");

    public override string ToString() => Prefix(Modifiers) + Name(Code) +
        (ExtraCodes == null ? "" : "+" + string.Join("+", ExtraCodes.Select(Name)));

    private static string Name(int Code) => Code switch
    {
        >= 48 and <= 57 => ((char)Code).ToString(),
        >= 96 and <= 105 => "Num " + (Code - 96),
        20 => "Caps Lock",
        27 => "Esc",
        32 => "Space",
        33 => "PgUp",
        34 => "PgDn",
        37 => "←",
        38 => "↑",
        39 => "→",
        40 => "↓",
        46 => "Del",
        144 => "Num Lock",
        145 => "Scroll Lock",
        173 => "Mute",
        174 => "Vol −",
        175 => "Vol +",
        186 => ";",
        187 => "=",
        188 => ",",
        189 => "-",
        190 => ".",
        191 => "/",
        192 => "\u0060",
        219 => "[",
        220 => "\\",
        221 => "]",
        222 => "'",
        _ => ((ConsoleKey)Code).ToString()
    };

    public static Shortcut FromConsole(ConsoleKeyInfo info)
    {
        var mods = info.Modifiers;
        int code = (int)info.Key;
        // A pseudo-console can supply only a Unicode character instead of a virtual key.
        if (code is 0 or 231 && info.KeyChar != 0)
        {
            char character = char.ToUpperInvariant(info.KeyChar);
            if (mods.HasFlag(ConsoleModifiers.Control) && character is >= (char)1 and <= (char)26)
                code = 'A' + character - 1;
            else if (char.IsAsciiLetterOrDigit(character)) code = character;
            else
            {
                short scan = VkKeyScanW(info.KeyChar);
                if (scan != -1) code = scan & 0xFF;
            }
        }
        return new(code, (mods.HasFlag(ConsoleModifiers.Control) ? Mods.Ctrl : 0)
            | (mods.HasFlag(ConsoleModifiers.Alt) ? Mods.Alt : 0)
            | (mods.HasFlag(ConsoleModifiers.Shift) ? Mods.Shift : 0));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern short VkKeyScanW(char character);
}

// Both front ends register and dispatch on their own message-loop thread.
public sealed class Hotkeys : IDisposable
{
    public const int Message = 0x0312;
    private readonly Dictionary<int, (Channel Channel, Operation Action)> registered = [];
    public HashSet<Shortcut> Failed { get; } = [];
    private int nextId;
    private readonly List<Chord> chords = [];
    private readonly Func<int, bool> down;
    public bool HasChords => chords.Count != 0;
    public bool PartOfChord(int code) => chords.Any(c => c.Key.Contains(code));

    public Hotkeys() : this(IsDown) { }
    internal Hotkeys(Func<int, bool> keyState) => down = keyState;

    // RegisterHotKey accepts only one non-modifier. For other combinations check
    // just the configured keys, keeping ordinary typing available to other apps.
    private sealed class Chord(Shortcut key, Channel channel, Operation action)
    {
        public readonly Shortcut Key = key;
        public readonly Channel Channel = channel;
        public readonly Operation Action = action;
        public bool Held;
        public long RepeatAt = long.MaxValue;
    }

    public static bool IsDown(int code) => (GetAsyncKeyState(code) & 0x8000) != 0;

    private bool AllDown(Shortcut key)
    {
        if (!down(key.Code)) return false;
        foreach (int code in key.ExtraCodes!) if (!down(code)) return false;
        return true;
    }

    public void PollChords()
    {
        if (!HasChords) return;
        long now = Environment.TickCount64;
        Mods? mods = null;
        foreach (var chord in chords)
        {
            bool held = AllDown(chord.Key);
            bool wasHeld = chord.Held;
            chord.Held = held;
            if (!held)
            {
                chord.RepeatAt = long.MaxValue;
                continue;
            }
            mods ??= (down(17) ? Mods.Ctrl : 0) | (down(18) ? Mods.Alt : 0) | (down(16) ? Mods.Shift : 0);
            if (mods != chord.Key.Modifiers || down(91) || down(92))
            {
                chord.RepeatAt = long.MaxValue;
                continue;
            }
            if (wasHeld && now < chord.RepeatAt) continue;
            if (chord.Action is Operation.Up or Operation.Down) chord.RepeatAt = now + (wasHeld ? 85 : 420);
            Pressed?.Invoke(chord.Channel, chord.Action);
        }
    }

    public void Clear()
    {
        foreach (var id in registered.Keys) UnregisterHotKey(0, id);
        registered.Clear();
        chords.Clear();
        Failed.Clear();
    }

    // Both editors temporarily release our registrations before recording a new key.
    public bool Available(Shortcut key)
    {
        if (key.ExtraCodes != null) return true;
        nextId = nextId % 0xBFFF + 1;
        if (!RegisterHotKey(0, nextId, (uint)key.Modifiers, (uint)key.Code)) return false;
        UnregisterHotKey(0, nextId);
        return true;
    }

    public void Register(Settings settings)
    {
        Clear();
        foreach (var channel in settings.Channels.Where(c => c.Enabled))
            foreach (var (action, key) in channel.Keys)
            {
                if (key.ExtraCodes != null)
                {
                    chords.Add(new Chord(key, channel, action) { Held = AllDown(key) });
                    continue;
                }
                nextId = nextId % 0xBFFF + 1;
                uint flags = (uint)key.Modifiers;
                if (action is Operation.Mute or Operation.Step) flags |= 0x4000; // MOD_NOREPEAT
                if (RegisterHotKey(0, nextId, flags, (uint)key.Code))
                    registered.Add(nextId, (channel, action));
                else Failed.Add(key);
            }
    }

    public event Action<Channel, Operation>? Pressed;

    public void Dispatch(int id)
    {
        if (registered.TryGetValue(id, out var item)) Pressed?.Invoke(item.Channel, item.Action);
    }

    public void PumpConsole()
    {
        PollChords();
        while (PeekMessageW(out var msg, 0, Message, Message, 1))
            Dispatch((int)msg.WParam);
    }

    public void Dispose() => Clear();

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint Window;
        public uint Number;
        public nint WParam, LParam;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out Msg msg, nint window, uint first, uint last, uint remove);
}
