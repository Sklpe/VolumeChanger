using static VolumeChanger.Core.Strings;
using System.Text;
using System.Runtime.InteropServices;
using VolumeChanger.Core;

namespace VolumeChanger.Cmd;

internal class Program(Controller app)
{
    private List<Channel> Channels => app.Config.Channels;
    private Channel? Current => Channels.ElementAtOrDefault(index);
    private int index;
    private string status = "";
    private string lastFrame = "";
    private bool menuMode;

    private readonly Updates updates = new();
    private Task? check;
    private long nextCheck;
    private bool blocked;
    private string updateLine = "";

    private void PollUpdates(long now)
    {
        if (check == null && now >= nextCheck) check = updates.CheckAsync();
        if (check is not { IsCompleted: true }) return;
        check.GetAwaiter().GetResult();
        check = null;
        nextCheck = now + (long)updates.NextCheck.TotalMilliseconds;
        SetUpdateState();
        Draw();
    }

    private void SetUpdateState()
    {
        if (blocked == updates.Required) return;
        blocked = updates.Required;
        if (blocked) app.Keys.Clear();
        else if (!menuMode) app.Keys.Register(app.Config);
    }

    private bool Install()
    {
        if (check != null) return false;
        app.Keys.Clear();
        updateLine = T.Updating;
        Draw();
        try
        {
            if (updates.InstallAsync().GetAwaiter().GetResult()) return true;
        }
        catch (Exception) { /* Keep the console open for retry or manual download. */ }
        SetUpdateState();
        if (!blocked && !menuMode) app.Keys.Register(app.Config);
        updateLine = T.UpdateError + "\n  " + Updates.Releases + "/latest";
        Draw();
        return false;
    }

    static int Main(string[] args)
    {
        if (!UpdateInstaller.Complete(args)) return 1;
        Console.OutputEncoding = Encoding.UTF8;
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            Console.WriteLine(T.ConsoleRequired);
            return 1;
        }
        using var instance = new Mutex(true, Controller.Instance, out var first);
        try
        {
            if (!first) throw new InvalidOperationException(Controller.AlreadyRunning);
            using var controller = new Controller(Settings.DefaultPath);
            new Program(controller).Run();
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            Console.WriteLine(T.SettingsFile + ": " + Settings.DefaultPath);
            Console.WriteLine(T.ExitKey);
            Console.ReadKey(true);
            return 1;
        }
        finally { Console.ResetColor(); Console.CursorVisible = true; }
    }

    private void Run()
    {
        Console.Title = "VolumeChanger  •  CMD";
        Console.CursorVisible = false;
        SetUpdateState();
        app.Activity += message => { status = message; Draw(); };
        Draw();
        long nextUpdate = Environment.TickCount64 + 500;
        int height = Console.WindowHeight;
        var input = GetStdHandle(-10); // STD_INPUT_HANDLE
        while (true)
        {
            app.Keys.PumpConsole();
            long now = Environment.TickCount64;
            PollUpdates(now);
            if (now >= nextUpdate)
            {
                int newHeight = Console.WindowHeight;
                if (app.Audio.Update() || newHeight != height) Draw();
                height = newHeight;
                nextUpdate = now + 500;
            }
            if (!Console.KeyAvailable)
            {
                const uint qsRawInput = 0x0400, mwmoInputAvailable = 4;
                uint result = MsgWaitForMultipleObjectsEx(1, ref input, (uint)(nextUpdate - now),
                    qsRawInput, mwmoInputAvailable);
                if (result == uint.MaxValue || (result == 0 && !Console.KeyAvailable))
                    Thread.Sleep(20);
                continue;
            }
            var key = Console.ReadKey(true);
            if (key.Key != ConsoleKey.Escape && app.Keys.MatchesConsoleKey(Shortcut.FromConsole(key)))
            {
                status = T.KeyInChord;
                Draw();
                continue;
            }
            if (key.KeyChar == '0' || key.Key is ConsoleKey.D0 or ConsoleKey.NumPad0) break;
            if ((blocked || updates.Available != null) && (key.Key == ConsoleKey.U || key.KeyChar is 'г' or 'Г'))
            {
                if (Install()) return;
                continue;
            }
            if (blocked) continue;
            status = "";
            try { Command(key); }
            catch (ArgumentException ex) { status = ex.Message; }
            Draw();
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int id);
    [DllImport("user32.dll")]
    private static extern uint MsgWaitForMultipleObjectsEx(uint count, ref nint handles, uint timeout, uint mask, uint flags);

    private void Command(ConsoleKeyInfo input)
    {
        var current = Current;
        if (input.Key == ConsoleKey.Escape)
        {
            menuMode = !menuMode;
            if (menuMode) app.Keys.Clear();
            else app.Keys.Register(app.Config);
            return;
        }
        var code = (ConsoleKey)Shortcut.FromConsole(input).Code;
        if (code == ConsoleKey.L || input.KeyChar is 'д' or 'Д')
        {
            app.ChangeLanguage(T.Russian ? "en" : "ru");
            return;
        }
        TrackAction? track = code == ConsoleKey.P || input.KeyChar is 'з' or 'З' ? TrackAction.Previous :
            code == ConsoleKey.N || input.KeyChar is 'т' or 'Т' ? TrackAction.Next :
            code == ConsoleKey.Spacebar || input.KeyChar == ' ' ? TrackAction.PlayPause : null;
        if (current == null && track == null && input.KeyChar != '2') { status = T.NeedProcess; return; }
        if (current != null && (code == ConsoleKey.T || input.KeyChar is 'е' or 'Е'))
        {
            app.SetEnabled(current, !current.Enabled, menuMode);
            status = $"{current.Name}  •  {(current.Enabled ? T.ControlOn : T.ControlOff)}";
            return;
        }
        switch (code)
        {
            case ConsoleKey.M: app.Execute(current!, Operation.Mute); return;
            case ConsoleKey.OemPlus or ConsoleKey.Add: app.Execute(current!, Operation.Up); return;
            case ConsoleKey.OemMinus or ConsoleKey.Subtract: app.Execute(current!, Operation.Down); return;
            case ConsoleKey.UpArrow: index = (index + Channels.Count - 1) % Channels.Count; return;
            case ConsoleKey.DownArrow: index = (index + 1) % Channels.Count; return;
        }
        if (input.KeyChar == '9') { app.Execute(current!, Operation.Step); return; }
        char command = track != null ? 't' : code == ConsoleKey.S || input.KeyChar is 'ы' or 'Ы' ? 's' : input.KeyChar;
        if (command is not ('s' or 't' or >= '1' and <= '8')) return;

        app.Keys.Clear();
        Console.CursorVisible = true;
        lastFrame = "";
        try
        {
            Console.WriteLine();
            switch (command)
            {
                case 't':
                    if (track is not { } direction ||
                        !RecordShortcut($"{T.Tracks}  /  {direction.Title()}", key => app.Config.BindTrack(direction, key)))
                        return;
                    break;
                case 's':
                    Console.WriteLine($"{current!.Name}  /  {T.VolumeSteps} (1–100%)");
                    Console.WriteLine(T.StepPrompt);
                    Console.Write($"{T.FirstStep} [{current.FirstStep}%]: ");
                    string? first = Console.ReadLine()?.Trim();
                    if (first is null or "/") return;
                    Console.Write($"{T.SecondStep} [{current.SecondStep}%]: ");
                    string? second = Console.ReadLine()?.Trim();
                    if (second is null or "/") return;
                    current.SetSteps(first == "" ? current.FirstStep.ToString() : first,
                        second == "" ? current.SecondStep.ToString() : second);
                    status = T.StepSaved(current.Step);
                    break;
                case '1' or '2':
                    bool add = input.KeyChar == '2';
                    if (app.Audio.Names.Any())
                        Console.WriteLine(T.InMixer + ": " + string.Join(", ", app.Audio.Names));
                    Console.Write(T.NamePrompt + ": ");
                    var text = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(text)) return;
                    string name = app.Config.CheckName(text, add ? null : current);
                    if (add)
                    {
                        Channels.Add(new Channel { Name = name });
                        index = Channels.Count - 1;
                    }
                    else current!.Name = name;
                    break;
                case '3':
                    Console.Write(T.NumberPrompt + ": ");
                    if (int.TryParse(Console.ReadLine(), out int n) && n > 0 && n <= Channels.Count) index = n - 1;
                    else status = T.BadNumber;
                    return;
                case '8':
                    Console.Write(T.ConfirmRemoval(current!.Name) + " ");
                    if (Console.ReadKey(true).Key != ConsoleKey.Enter) return;
                    Channels.RemoveAt(index);
                    index = Math.Max(0, Math.Min(index, Channels.Count - 1));
                    break;
                default:
                    var action = (Operation)(input.KeyChar - '4');
                    if (!RecordShortcut($"{current!.Name}  /  {action.Title()}", key => app.Assign(current, action, key)))
                        return;
                    break;
            }
            app.Save();
            if (status.Length == 0) status = T.Updated;
        }
        finally
        {
            Console.CursorVisible = false;
            if (!menuMode) app.Keys.Register(app.Config);
        }
    }

    private bool RecordShortcut(string title, Action<Shortcut?> assign)
    {
        Console.WriteLine(title);
        Console.WriteLine(T.CmdRecord);
        Console.WriteLine(T.CmdRelease);
        var shortcut = ReadShortcut();
        if (shortcut == new Shortcut(27)) return false;
        bool clear = shortcut == new Shortcut(46);
        assign(clear ? null : shortcut);
        status = clear ? T.Cleared : T.Assigned(shortcut);
        return true;
    }

    private static Shortcut ReadShortcut()
    {
        bool previous = Console.TreatControlCAsInput;
        try
        {
            Console.TreatControlCAsInput = true;
            var first = Shortcut.FromConsole(Console.ReadKey(true));
            HashSet<int> held = [first.Code];
            Mods mods = first.Modifiers;
            Console.Write("  " + first);
            // Some terminals deliver a complete tap after Windows reports key-up.
            // In that case include keys that arrived in the same input burst.
            bool physical = Hotkeys.IsDown(first.Code);
            long until = Environment.TickCount64 + 110;
            while (true)
            {
                if (Console.KeyAvailable)
                {
                    var next = Shortcut.FromConsole(Console.ReadKey(true));
                    mods |= next.Modifiers;
                    if (held.Add(next.Code)) Console.Write("\r  " + Shortcut.FromKeys(held, mods));
                }
                else if (physical ? !held.All(Hotkeys.IsDown) : Environment.TickCount64 >= until) break;
                else Thread.Sleep(5);
            }
            return Shortcut.FromKeys(held, mods);
        }
        finally { Console.TreatControlCAsInput = previous; }
    }

    private void DrawMixer(StringBuilder frame)
    {
        if (menuMode) frame.AppendLine("  " + T.CmdPaused);
        int visible = Math.Max(1, Console.WindowHeight - 25);
        int first = Math.Clamp(index - visible / 2, 0, Math.Max(0, Channels.Count - visible));
        if (Channels.Count > visible) frame.AppendLine($"  {T.Selected(index + 1, Channels.Count)}   [↑/↓]");
        for (int i = first; i < Math.Min(Channels.Count, first + visible); i++)
        {
            var c = Channels[i];
            var level = app.Audio.Read(c);
            var volume = !c.Enabled ? T.ControlOff : level is Level v
                ? $"{v.Percent,3}%  {(v.Muted ? T.Muted : "")}" : T.Waiting;
            frame.AppendLine($" {(i == index ? '>' : ' ')} {i + 1,2}. {c.Name,-26} {volume,-20}  {T.Step} {c.Step}%");
        }
        if (Current is { } current)
        {
            frame.AppendLine("\n  " + T.CmdShortcuts(current.Name, current.FirstStep, current.SecondStep));
            foreach (var action in Enum.GetValues<Operation>())
            {
                string key = current.Keys.TryGetValue(action, out var k) ? k.ToString() : T.Unassigned;
                frame.AppendLine($"  [{4 + (int)action}] {action.Title(),-17} {key}");
            }
        }
        else frame.AppendLine("  " + T.CmdEmpty);
        frame.AppendLine();
        foreach (var line in new[] { T.Menu1, T.Menu2, T.Menu3, T.Menu4, T.Menu5 })
            frame.AppendLine("  " + line);
        foreach (var track in Enum.GetValues<TrackAction>())
        {
            string key = app.Config.Tracks.TryGetValue(track, out var shortcut) ? shortcut.ToString() : T.Unassigned;
            string command = track switch
            {
                TrackAction.Previous => "P",
                TrackAction.Next => "N",
                TrackAction.PlayPause => T.SpaceKey,
                _ => throw new ArgumentOutOfRangeException(nameof(track))
            };
            frame.AppendLine($"  [{command}] {track.Title(),-19} {key}");
        }
        frame.AppendLine("\n  " + status);
        if (app.Warning != null) frame.AppendLine("  " + app.Warning);
    }

    private void Draw()
    {
        var frame = new StringBuilder();
        if (blocked || updates.Available != null)
        {
            string label = blocked ? T.UpdateRequired : T.UpdateAvailable(updates.Available?.Version);
            frame.AppendLine($"  {label}   [U] {(check == null ? T.Update : T.Checking)}");
            if (blocked) frame.AppendLine($"  {T.UpdateHint}   [0] {T.ExitApp}");
            if (updateLine.Length != 0) frame.AppendLine("  " + updateLine);
        }
        if (!blocked) DrawMixer(frame);
        string rendered = frame.ToString();
        if (rendered == lastFrame) return;
        lastFrame = rendered;
        Console.Clear();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"  VOLUME CHANGER   /   {T.Mixer.ToUpperInvariant()}\n");
        Console.ResetColor();
        Console.Write(rendered);
    }
}
