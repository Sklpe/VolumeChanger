using static VolumeChanger.Core.Strings;
namespace VolumeChanger.Core;

public sealed class Controller : IDisposable
{
    public const string Instance = @"Local\VolumeChanger.v3";
    public static string AlreadyRunning
    {
        get
        {
            Strings.Use(Settings.Load(Settings.DefaultPath).Language);
            return T.AlreadyRunning;
        }
    }
    public Settings Config { get; }
    public Hotkeys Keys { get; } = new();
    public Mixer Audio { get; } = new();
    private readonly string path;
    public string? SaveError { get; private set; }
    public string? Warning => SaveError ?? (Keys.Failed.Count == 0 ? Audio.Error :
        T.UnavailableKeys(string.Join(", ", Keys.Failed)));
    public event Action<string>? Activity;

    public Controller(string path)
    {
        this.path = path;
        Config = Settings.Load(path);
        Strings.Use(Config.Language);
        Keys.Pressed += Execute;
        Keys.Register(Config);
        Audio.Scan();
    }

    public void ChangeLanguage(string language)
    {
        if (language is not ("en" or "ru")) throw new ArgumentOutOfRangeException(nameof(language));
        Config.Language = language;
        Strings.Use(language);
        Save();
    }

    public void SetEnabled(Channel channel, bool enabled, bool menuMode = false)
    {
        channel.Enabled = enabled;
        if (menuMode) Keys.Clear();
        else Keys.Register(Config);
        Save();
    }

    public void Execute(Channel channel, Operation action)
    {
        if (!channel.Enabled)
        {
            Activity?.Invoke($"{channel.Name}  •  {T.ControlOff}");
            return;
        }
        bool ok = Audio.Execute(channel, action);
        if (action == Operation.Step) Save();
        Activity?.Invoke(ok ? $"{channel.Name}  •  {action.Title()}" : $"{channel.Name}  •  {T.StartPlayback}");
    }

    public void Assign(Channel channel, Operation action, Shortcut? key)
    {
        if (channel.Enabled && key is { Valid: true } shortcut && !Keys.Available(shortcut))
            throw new ArgumentException(T.KeyInUse(shortcut));
        Config.Bind(channel, action, key);
    }

    public void Save()
    {
        try
        {
            Config.Save(path);
            SaveError = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SaveError = T.SaveFailed + ex.Message;
        }
    }

    public void Dispose()
    {
        Keys.Dispose();
        Audio.Dispose();
    }
}
