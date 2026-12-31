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
        175 => "Vol +", 176 => "Next Track", 177 => "Previous Track", 179 => "Play/Pause",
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

// Listen for the same key transitions as the foreground app, without reserving
// a Windows shortcut. Only remember the state of configured keys and modifiers.
public sealed class Hotkeys : IDisposable
{
    private sealed class Binding(Shortcut key, Action invoke, bool repeatable)
    {
        public readonly Shortcut Key = key;
        public readonly Action Invoke = invoke;
        public readonly bool Repeatable = repeatable;
        public bool Active;
    }

    private readonly List<Binding> bindings = [];
    private readonly HashSet<int> watched = [];
    private readonly HashSet<int> held = [];
    private readonly RawKeyboard keyboard;
    public Hotkeys() => keyboard = new(Transition);
    public bool InputFailed { get; private set; }
    internal bool UsesKey(int code) => watched.Contains(code);
    public bool MatchesConsoleKey(Shortcut input) =>
        bindings.Any(b => b.Key.Modifiers == input.Modifiers && b.Key.Contains(input.Code));
    public event Action<Channel, Operation>? Pressed;
    public event Action<TrackAction>? TrackPressed;

    public void Register(Settings settings)
    {
        Load(settings, IsDown);
        InputFailed = bindings.Count != 0 && !keyboard.Start();
    }

    internal void Load(Settings settings, Func<int, bool> isDown)
    {
        Clear();
        foreach (var channel in settings.Channels.Where(c => c.Enabled))
            foreach (var (action, key) in channel.Keys)
                bindings.Add(new(key, () => Pressed?.Invoke(channel, action), action is Operation.Up or Operation.Down));
        foreach (var (track, key) in settings.Tracks)
            bindings.Add(new(key, () => TrackPressed?.Invoke(track), false));

        foreach (var binding in bindings)
        {
            watched.Add(binding.Key.Code);
            if (binding.Key.ExtraCodes != null) watched.UnionWith(binding.Key.ExtraCodes);
        }
        if (bindings.Count == 0) return;
        // Don't fire when a shortcut is still held after editing its assignment.
        foreach (int code in watched)
            if (isDown(code)) held.Add(code);
        foreach (int code in Modifiers)
            if (isDown(code)) held.Add(code);
    }

    private static readonly int[] Modifiers = [91, 92, 160, 161, 162, 163, 164, 165];
    private Mods CurrentMods =>
        (held.Contains(162) || held.Contains(163) ? Mods.Ctrl : 0) |
        (held.Contains(164) || held.Contains(165) ? Mods.Alt : 0) |
        (held.Contains(160) || held.Contains(161) ? Mods.Shift : 0);

    internal void Transition(int code, bool pressed)
    {
        if (bindings.Count == 0 || (!UsesKey(code) && code is not (91 or 92 or >= 160 and <= 165))) return;
        bool repeat = pressed && !held.Add(code);
        if (!pressed) held.Remove(code);
        var mods = CurrentMods;
        bool win = held.Contains(91) || held.Contains(92);
        foreach (var binding in bindings)
        {
            var key = binding.Key;
            if (win || mods != key.Modifiers || (!pressed && key.Contains(code)))
            {
                binding.Active = false;
                continue;
            }
            if (!pressed || !key.Contains(code)) continue;
            if (repeat)
            {
                if (!binding.Active || !binding.Repeatable) continue;
            }
            else
            {
                if (!held.Contains(key.Code) || (key.ExtraCodes != null && !key.ExtraCodes.All(held.Contains)))
                    continue;
                binding.Active = true;
            }
            binding.Invoke();
        }
    }

    public void Clear()
    {
        keyboard.Stop();
        bindings.Clear();
        watched.Clear();
        held.Clear();
        InputFailed = false;
    }

    public void ProcessMessage(nint window, int message, nint data) =>
        keyboard.ProcessMessage(window, message, data);

    public void PumpConsole() => keyboard.Pump();
    public void Dispose() => Clear();

    public static bool IsDown(int code) => (GetAsyncKeyState(code) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
