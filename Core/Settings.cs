using static VolumeChanger.Core.Strings;
using System.Text.Json;

namespace VolumeChanger.Core;

public enum Operation { Down, Up, Mute, Step }

public static class Labels
{
    public static string Title(this Operation action) => action switch
    {
        Operation.Down => T.Down,
        Operation.Up => T.Up,
        Operation.Mute => T.Mute,
        _ => T.StepAction
    };
}

public sealed class Channel
{
    public const int DefaultFirst = 1;
    public const int DefaultSecond = 10;
    public required string Name { get; set; }
    public bool Enabled { get; set; } = true;
    [System.Text.Json.Serialization.JsonInclude]
    public int FirstStep { get; private set; } = DefaultFirst;
    [System.Text.Json.Serialization.JsonInclude]
    public int SecondStep { get; private set; } = DefaultSecond;
    // Older settings store only the active percentage in Step.
    [System.Text.Json.Serialization.JsonInclude]
    public int Step { get; private set; } = DefaultFirst;
    public Dictionary<Operation, Shortcut> Keys { get; set; } = [];
    internal bool ValidSteps => FirstStep is >= 1 and <= 100 && SecondStep is >= 1 and <= 100 &&
        FirstStep != SecondStep && (Step == FirstStep || Step == SecondStep);

    public void SelectStep(bool second) => Step = second ? SecondStep : FirstStep;
    public void SwitchStep() => SelectStep(Step == FirstStep);

    public void SetSteps(string first, string second)
    {
        static int Parse(string input)
        {
            string value = input.Trim();
            if (value.EndsWith('%')) value = value[..^1].TrimEnd();
            if (!int.TryParse(value, out var percent) || percent is < 1 or > 100)
                throw new ArgumentException(T.BadStep);
            return percent;
        }

        int a = Parse(first), b = Parse(second);
        if (a == b) throw new ArgumentException(T.SameSteps);
        bool useSecond = Step == SecondStep;
        FirstStep = a;
        SecondStep = b;
        SelectStep(useSecond);
    }
}

public sealed class Settings
{
    public string Language { get; set; } = "en";
    public List<Channel> Channels { get; set; } = [];

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VolumeChanger", "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Settings Load(string path)
    {
        if (!File.Exists(path))
            return new Settings
            {
                Channels = [
                new() { Name = "brave.exe", Keys = new() {
                    [Operation.Down] = new(0x7C), [Operation.Up] = new(0x7D) } },
                new() { Name = "Яндекс Музыка.exe", Keys = new() {
                    [Operation.Down] = new(0x7E), [Operation.Up] = new(0x7F) } }
            ]
            };

        var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options);
        if (settings?.Channels == null) throw new InvalidDataException(T.MissingApps);
        if (settings.Language is not ("ru" or "en")) settings.Language = "en";
        var keys = new HashSet<Shortcut>();
        foreach (var channel in settings.Channels)
        {
            if (channel?.Keys == null || !channel.ValidSteps ||
                channel.Keys.Any(k => !Enum.IsDefined(k.Key) || !k.Value.Valid || !keys.Add(k.Value)))
                throw new InvalidDataException(T.InvalidConfig);
            channel.Name = settings.CheckName(channel.Name, channel);
        }
        return settings;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
        File.Move(temp, path, true);
    }

    public string CheckName(string? input, Channel? current = null)
    {
        var name = (input ?? "").Trim().Trim('"');
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        if (name.Length is 0 or > 251 || name.Trim(' ', '.').Length == 0 ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException(T.BadName);
        name += ".exe";
        if (Channels.Any(c => c != null && c != current &&
            string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(T.Duplicate);
        return name;
    }

    public void Bind(Channel channel, Operation action, Shortcut? key)
    {
        if (key == null)
        {
            channel.Keys.Remove(action);
            return;
        }
        if (!key.Value.Valid) throw new ArgumentException(T.OtherKey);
        foreach (var other in Channels)
            foreach (var entry in other.Keys)
            {
                if (other == channel && entry.Key == action) continue;
                if (entry.Value.Includes(key.Value) || key.Value.Includes(entry.Value))
                    throw new ArgumentException(T.Conflict(entry.Value, other.Name, entry.Key.Title()));
            }
        channel.Keys[action] = key.Value;
    }
}
