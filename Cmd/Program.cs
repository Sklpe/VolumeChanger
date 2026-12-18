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

    static int Main()
    {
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
        app.Activity += message => { status = message; Draw(); };
        Draw();
        long nextUpdate = Environment.TickCount64 + 500;
        int height = Console.WindowHeight;
        var input = GetStdHandle(-10); // STD_INPUT_HANDLE
        while (true)
        {
            app.Keys.PumpConsole();
            long now = Environment.TickCount64;
            if (now >= nextUpdate)
            {
                int newHeight = Console.WindowHeight;
                if (app.Audio.Update() || newHeight != height) Draw();
                height = newHeight;
                nextUpdate = now + 500;
            }
            if (!Console.KeyAvailable)
            {
                // Wake immediately on console input or WM_HOTKEY. Only multi-key
                // chords need frequent polling for overlapping key presses.
                uint wait = app.Keys.HasChords ? 8u : (uint)(nextUpdate - now);
                uint result = MsgWaitForMultipleObjectsEx(1, ref input, wait, 0x80, 4);
                if (result == uint.MaxValue || (result == 0 && !Console.KeyAvailable))
                    Thread.Sleep(app.Keys.HasChords ? 8 : 20);
                continue;
            }
            var key = Console.ReadKey(true);
            if (key.Key != ConsoleKey.Escape && app.Keys.PartOfChord(Shortcut.FromConsole(key).Code))
            {
                status = T.KeyInChord;
                Draw();
                continue;
            }
            if (key.KeyChar == '0' || key.Key is ConsoleKey.D0 or ConsoleKey.NumPad0) break;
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
        if (current == null && input.KeyChar != '2') { status = T.NeedProcess; return; }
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
        char command = code == ConsoleKey.S || input.KeyChar is 'ы' or 'Ы' ? 's' : input.KeyChar;
        if (command != 's' && command is < '1' or > '8') return;

        app.Keys.Clear();
        Console.CursorVisible = true;
        lastFrame = "";
        try
        {
            Console.WriteLine();
            switch (command)
            {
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
                    Console.WriteLine($"{current!.Name}  /  {action.Title()}");
                    Console.WriteLine(T.CmdRecord);
                    Console.WriteLine(T.CmdRelease);
                    var shortcut = ReadShortcut();
                    if (shortcut == new Shortcut(27)) return;
                    app.Assign(current, action, shortcut == new Shortcut(46) ? null : shortcut);
                    status = shortcut == new Shortcut(46) ? T.Cleared : T.Assigned(shortcut);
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

    private void Draw()
    {
        var frame = new StringBuilder();
        if (menuMode) frame.AppendLine("  " + T.CmdPaused);
        int visible = Math.Max(1, Console.WindowHeight - 22);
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
        frame.AppendLine("\n  " + status);
        if (app.Warning != null) frame.AppendLine("  " + app.Warning);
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
