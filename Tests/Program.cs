using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VolumeChanger.Core;
using VolumeChanger.UI;
using NAudio.Wave;

namespace VolumeChanger.Tests;

internal static class Program
{
    static void Check(bool success, string description)
    {
        if (!success) throw new Exception(description);
        Console.WriteLine("OK  " + description);
    }

    static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (ArgumentException) { return true; }
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessageW(uint thread, uint message, nint wParam, nint lParam);

    private static void PostFirstKey() =>
        Check(PostThreadMessageW(GetCurrentThreadId(), Hotkeys.Message, 1, 0x7C0000), "queue test hotkey");

    [STAThread]
    static void Main(string[] args)
    {
        var path = Path.Combine(Path.GetTempPath(), $"vc-test-{Guid.NewGuid():N}.json");
        try
        {
            var config = Settings.Load(path);
            Channel a = config.Channels[0], b = config.Channels[1];
            Check(config.CheckName(" game.test ") == "game.test.exe", "normalize exe");
            Check(Rejected(() => config.CheckName("BRAVE.EXE")), "duplicate process");
            Check(Rejected(() => config.CheckName(@"C:\bad.exe")), "reject path");
            Check(Rejected(() => config.Bind(b, Operation.Mute, a.Keys[Operation.Up])), "duplicate key");
            Check(a.Keys[Operation.Down].ToString() == "F13" && b.Keys[Operation.Up].ToString() == "F16", "defaults");
            Check(Shortcut.FromConsole(new ConsoleKeyInfo('x', 0, false, false, false)).ToString() == "X",
                "pseudo-console letter capture");
            Check(Shortcut.FromConsole(new ConsoleKeyInfo('\u000b', 0, true, true, true)).ToString() == "Ctrl+Alt+Shift+K",
                "pseudo-console modifier combination");
            var pair = Shortcut.FromKeys(['L', 'K', 'K'], 0);
            Check(pair.ToString() == "K+L" && pair == Shortcut.FromKeys(['K', 'L'], 0), "unordered ordinary keys");
            config.Bind(a, Operation.Mute, pair);
            Check(Rejected(() => config.Bind(b, Operation.Mute, new Shortcut('K'))), "prevent ambiguous single key");
            Check(Rejected(() => config.Bind(b, Operation.Mute, Shortcut.FromKeys(['K', 'L'], 0))), "reject reversed duplicate");
            config.Bind(b, Operation.Up, null);
            config.Bind(a, Operation.Step, new Shortcut(0x87, Mods.Ctrl | Mods.Shift));
            a.SwitchStep();
            config.Save(path);
            var next = Settings.Load(path);
            Check(next.Channels[0].Keys[Operation.Mute] == pair, "persist ordinary key combination");
            CheckChords(pair);
            Check(next.Channels[0].Step == 10 && next.Channels[0].Keys[Operation.Step].ToString() == "Ctrl+Shift+F24"
                && !next.Channels[1].Keys.ContainsKey(Operation.Up), "settings round trip, unbind and per-app step");
            next.Channels.Clear();
            next.Save(path);
            Check(Settings.Load(path).Channels.Count == 0, "empty list persists");
            CheckSteps(path);
            File.Delete(path);
            if (args.Contains("--desktop")) Desktop(path);
        }
        finally { File.Delete(path); }
    }

    static void CheckSteps(string path)
    {
        File.WriteAllText(path, """{"Channels":[{"Name":"old.exe","Step":10},{"Name":"other.exe","Step":1}]}""");
        var settings = Settings.Load(path);
        var a = settings.Channels[0];
        var b = settings.Channels[1];
        Check(settings.Language == "en" && a.Enabled && b.Enabled, "old settings default to English with control enabled");
        Check(a.FirstStep == 1 && a.SecondStep == 10 && a.Step == 10 && b.Step == 1,
            "legacy settings preserve selected step");
        a.SetSteps("1", "5%");
        b.SetSteps("2", "10");
        Check(a.Step == 5 && b.Step == 2, "independent active steps after editing");
        Check(Rejected(() => a.SetSteps("0", "7")) && Rejected(() => a.SetSteps("2", "101")) &&
            Rejected(() => a.SetSteps("3", "3")) && Rejected(() => a.SetSteps("2", "bad")) &&
            a.FirstStep == 1 && a.SecondStep == 5 && a.Step == 5, "invalid edits leave both values unchanged");
        settings.Save(path);
        var loaded = Settings.Load(path);
        a = loaded.Channels[0];
        b = loaded.Channels[1];
        Check(a.Step == 5 && b.Step == 2, "custom steps survive restart");
        a.SwitchStep();
        b.SwitchStep();
        Check(a.Step == 1 && b.Step == 10, "switch between saved steps");
        a.SetSteps("100", "1");
        Check(a.Step == 100, "boundary and reversed values");
    }

    static void CheckChords(Shortcut pair)
    {
        HashSet<int> down = [];
        using var keys = new Hotkeys(down.Contains);
        var channel = new Channel { Name = "test.exe" };
        channel.Keys[Operation.Mute] = pair;
        channel.Keys[Operation.Up] = Shortcut.FromKeys(['K', 'L', '7'], Mods.Ctrl);
        List<Operation> actions = [];
        keys.Pressed += (_, action) => actions.Add(action);
        keys.Register(new Settings { Channels = [channel] });
        void Poll(params int[] pressed)
        {
            down.Clear();
            down.UnionWith(pressed);
            keys.PollChords();
        }
        Poll('K'); Poll(); Poll('L');
        Check(actions.Count == 0, "individual letters do not trigger the chord");
        Poll('L', 'K'); Poll('K', 'L'); Poll('L'); Poll();
        Check(actions.SequenceEqual([Operation.Mute]), "reverse order and no repeat on mute");
        Poll('K'); Poll('K', 'L'); Poll();
        Check(actions.Count == 2, "re-arm after release");
        Poll(17, 'L', 'K'); Poll(17, 'K', 'L', '7'); Poll('K', 'L'); Poll();
        Check(actions.Count == 3 && actions.Last() == Operation.Up, "Ctrl+7+K+L without triggering K+L");
        var other = new Channel { Name = "other.exe" };
        other.Keys[Operation.Step] = Shortcut.FromKeys(['H', 'I'], 0);
        channel.Enabled = false;
        keys.Register(new Settings { Channels = [channel, other] });
        Poll('K', 'L'); Poll(); Poll('H', 'I'); Poll();
        Check(!keys.PartOfChord('K') && actions.Count == 4 && actions.Last() == Operation.Step,
            "disabling one process leaves the other chord active");
        keys.Clear();
        Poll('H', 'I');
        Check(actions.Count == 4, "menu mode stops combinations");
    }

    static void KeyEvent(MainWindow window, Key key, bool pressed)
    {
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window),
            Environment.TickCount, key)
        { RoutedEvent = pressed ? Keyboard.PreviewKeyDownEvent : Keyboard.PreviewKeyUpEvent });
    }

    static void Tap(MainWindow window, Key key)
    {
        KeyEvent(window, key, true);
        KeyEvent(window, key, false);
    }

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static void ToggleControl(StackPanel cards, int index)
    {
        var toggle = Find<ToggleButton>((ChannelCard)cards.Children[index], "ControlSwitch");
        toggle.IsChecked = !toggle.IsChecked;
        toggle.RaiseEvent(new RoutedEventArgs(ToggleButton.ClickEvent));
    }
    static T Find<T>(FrameworkElement owner, string name) where T : FrameworkElement => (T)owner.FindName(name);

    static void Snapshot(MainWindow window, string name)
    {
        window.UpdateLayout();
        var content = (FrameworkElement)window.Content;
        int w = (int)Math.Ceiling(content.ActualWidth), h = (int)Math.Ceiling(content.ActualHeight);
        var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        var bg = new DrawingVisual();
        using (var dc = bg.RenderOpen()) dc.DrawRectangle(window.Background, null, new Rect(0, 0, w, h));
        target.Render(bg);
        target.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using var output = File.Create(Path.Combine(AppContext.BaseDirectory, name + ".png"));
        encoder.Save(output);
    }

    static void Desktop(string path)
    {
        using (var keys = new Hotkeys())
        {
            var sample = Settings.Load(path);
            keys.Register(sample);
            bool received = false;
            keys.Pressed += (channel, action) => received = channel == sample.Channels[0] && action == Operation.Down;
            PostFirstKey();
            keys.PumpConsole();
            Check(received, "CMD hotkey dispatch");
        }
        using var controller = new Controller(path);
        using var player = new WasapiOut();
        player.Init(new SilenceProvider(new WaveFormat(44100, 2)));
        player.Play();
        Check(controller.Keys.Failed.Count == 0, "Windows registered F13 through F16");
        var test = new Channel { Name = System.Diagnostics.Process.GetCurrentProcess().ProcessName + ".exe" };
        var mixer = controller.Audio;
        bool WaitUntil(Func<bool> ready)
        {
            long until = Environment.TickCount64 + 3000;
            do
            {
                Thread.Sleep(30);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                if (ready()) return true;
            } while (Environment.TickCount64 < until);
            return false;
        }
        Check(WaitUntil(() => mixer.Update() && mixer.Read(test) != null), "new session notification after startup");
        var original = mixer.Read(test);
        Check(original != null, "silent WASAPI session");
        try
        {
            using (var external = new Mixer())
            {
                external.Scan();
                external.Set(test, original!.Value.Percent == 63 ? 61 : 63);
                Check(WaitUntil(mixer.Update), "volume notification from a separate mixer");
            }
            mixer.Set(test, 94, false);
            mixer.Execute(test, Operation.Up);
            Check(mixer.Read(test) == new Level(95, false), "volume up");
            Thread.Sleep(150);
            mixer.Update();
            int scans = mixer.ScanCount;
            for (int i = 0; i < 100; ++i) mixer.Update();
            Check(mixer.ScanCount == scans, "idle checks reuse audio sessions");
            mixer.Execute(test, Operation.Step);
            mixer.Execute(test, Operation.Up);
            Check(mixer.Read(test)?.Percent == 100, "clamp at 100");
            mixer.Execute(test, Operation.Down);
            mixer.Execute(test, Operation.Mute);
            mixer.Scan();
            Check(mixer.Read(test) == new Level(90, true), "mute and rescan");
            mixer.Set(test, 2, false);
            mixer.Execute(test, Operation.Down);
            Check(mixer.Read(test) == new Level(0, false), "clamp at zero");

            var app = new Application();
            app.Resources.Source = new Uri("/VolumeChanger;component/Styles.xaml", UriKind.Relative);
            var window = new MainWindow(controller)
            {
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -16000,
                Top = -16000
            };
            window.Show();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Snapshot(window, "home");
            var first = controller.Config.Channels[0];
            var oldName = first.Name;
            first.Name = test.Name;
            mixer.Set(test, 54);
            window.WindowState = WindowState.Minimized;
            PostFirstKey();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(mixer.Read(test)?.Percent == 53, "WPF hotkey dispatch while minimized");
            window.WindowState = WindowState.Normal;
            first.Name = oldName;
            var cards = Find<StackPanel>(window, "Cards");
            Check(Find<TextBlock>(window, "MixerTitle").Text == "Mixer", "English title by default");
            Click(Find<Button>(window, "Russian"));
            ToggleControl(cards, 1);
            Snapshot(window, "russian");
            var saved = Settings.Load(path);
            Check(saved.Language == "ru" && Find<TextBlock>(window, "MixerTitle").Text == "Микшер" &&
                Find<TextBlock>((ChannelCard)cards.Children[1], "State").Text == "Управление отключено",
                "Russian title and disabled state without restart");
            Check(saved.Channels[0].Enabled && !saved.Channels[1].Enabled && saved.Channels[1].Keys.Count == 2,
                "save toggle separately without losing assignments");
            Check(controller.Keys.Available(new Shortcut(0x7E)) && !controller.Keys.Available(new Shortcut(0x7C)),
                "only disabled process releases its Windows hotkeys");
            ToggleControl(cards, 1);
            Check(!controller.Keys.Available(new Shortcut(0x7E)), "reenable restores Windows shortcut");
            Click(Find<Button>(window, "English"));
            Check(Settings.Load(path).Language == "en" && Find<TextBlock>(window, "MixerTitle").Text == "Mixer",
                "switch back to English");
            Click(Find<Button>(window, "Add"));
            var box = Find<TextBox>(window, "NameBox");
            var suggestions = Find<ListBox>(window, "Suggestions");
            suggestions.SelectedItem = test.Name;
            Check(box.Text == test.Name, "choose process from suggestions");
            Snapshot(window, "editor");
            Click(Find<Button>(window, "Confirm"));
            Check(cards.Children.Count == 3, "add process");
            var card = (ChannelCard)cards.Children[2];
            var slider = Find<Slider>(card, "Volume");
            slider.Value = 42;
            Check(mixer.Read(test)?.Percent == 42, "WPF slider writes to session");
            Click(Find<Button>(card, "Second"));
            Click(Find<Button>(card, "EditSteps"));
            var firstBox = Find<TextBox>(window, "FirstBox");
            var secondBox = Find<TextBox>(window, "SecondBox");
            secondBox.Text = "0";
            Click(Find<Button>(window, "Confirm"));
            Check(Find<TextBlock>(window, "DialogError").Text.Length > 0 &&
                Settings.Load(path).Channels[2].Step == 10, "invalid step stays in dialog");
            secondBox.Text = "5";
            Check(Find<TextBlock>(window, "DialogError").Text.Length == 0, "editing clears old step error");
            Snapshot(window, "steps");
            Click(Find<Button>(window, "Confirm"));
            var edited = controller.Config.Channels[2];
            Check(Settings.Load(path).Channels[2].Step == 5 && mixer.Read(test)?.Percent == 42,
                "second step updated without touching volume");
            controller.Execute(edited, Operation.Up);
            Check(mixer.Read(test)?.Percent == 47, "increase by five");
            controller.Execute(edited, Operation.Step);
            controller.Execute(edited, Operation.Down);
            Check(mixer.Read(test)?.Percent == 46, "switch and decrease by one");
            card = (ChannelCard)cards.Children[2];
            Click(Find<Button>(card, "EditSteps"));
            Click(Find<Button>(window, "ResetSteps"));
            Check(firstBox.Text == "1" && secondBox.Text == "10", "restore default fields");
            firstBox.Text = "2";
            Click(Find<Button>(window, "Confirm"));
            controller.Execute(edited, Operation.Down);
            Check(mixer.Read(test)?.Percent == 44 && Settings.Load(path).Channels[2].Step == 2, "decrease by two");
            card = (ChannelCard)cards.Children[2];
            Click(Find<Button>(card, "EditSteps"));
            firstBox.Text = "7";
            Click(Find<Button>(window, "Cancel"));
            Check(edited.Step == 2 && edited.SecondStep == 10, "cancel step changes");
            card = (ChannelCard)cards.Children[2];
            var controls = Find<UniformGrid>(card, "Actions");
            var stack = (StackPanel)controls.Children[0];
            var dock = (DockPanel)((Border)stack.Children[1]).Child;
            Click((Button)dock.Children[0]);
            Snapshot(window, "binding");
            Tap(window, Key.F13);
            Check(Find<TextBlock>(window, "DialogError").Text.Length > 0, "show key collision");
            Tap(window, Key.F19);
            Check(Settings.Load(path).Channels[2].Keys[Operation.Down].ToString() == "F19", "save F19");
            Snapshot(window, "volume");
            card = (ChannelCard)cards.Children[2];
            controls = Find<UniformGrid>(card, "Actions");
            stack = (StackPanel)controls.Children[0];
            dock = (DockPanel)((Border)stack.Children[1]).Child;
            Click((Button)dock.Children[0]);
            Check(Settings.Load(path).Channels[2].Keys.Count == 0, "clear binding");
            card = (ChannelCard)cards.Children[2];
            controls = Find<UniformGrid>(card, "Actions");
            stack = (StackPanel)controls.Children[1];
            dock = (DockPanel)((Border)stack.Children[1]).Child;
            Click((Button)dock.Children[0]);
            Tap(window, Key.F20);
            Check(Settings.Load(path).Channels[2].Keys[Operation.Up].Code == 131, "record keyboard press");
            void EditUp()
            {
                var target = (ChannelCard)cards.Children[2];
                var actions = Find<UniformGrid>(target, "Actions");
                var row = (StackPanel)actions.Children[1];
                var field = (DockPanel)((Border)row.Children[1]).Child;
                Click((Button)field.Children[field.Children.Count - 1]);
            }
            string SavedUp() => Settings.Load(path).Channels[2].Keys[Operation.Up].ToString();
            EditUp();
            Tap(window, Key.D7);
            Check(SavedUp() == "7", "single number");
            EditUp();
            Tap(window, Key.J);
            Check(SavedUp() == "J", "single letter");
            EditUp();
            KeyEvent(window, Key.LeftCtrl, true);
            KeyEvent(window, Key.LeftShift, true);
            Tap(window, Key.K);
            Check(SavedUp() == "Ctrl+Shift+K", "modifier combination");
            EditUp();
            KeyEvent(window, Key.L, true);
            Check(SavedUp() == "Ctrl+Shift+K", "wait for release before saving");
            KeyEvent(window, Key.K, true);
            Check(Find<TextBlock>(window, "Preview").Text == "K+L", "live preview");
            Snapshot(window, "chord");
            KeyEvent(window, Key.L, false);
            KeyEvent(window, Key.K, false);
            Check(SavedUp() == "K+L" && controller.Keys.HasChords, "activate ordinary key combination");
            ToggleControl(cards, 2);
            card = (ChannelCard)cards.Children[2];
            Check(!controller.Keys.HasChords && !Find<Slider>(card, "Volume").IsEnabled &&
                !Find<Button>(card, "Sound").IsEnabled, "disable slider, mute button and chords");
            Check(!mixer.Set(edited, 5, true) && !mixer.Execute(edited, Operation.Mute) &&
                !mixer.Execute(edited, Operation.Up) && mixer.Read(test) == new Level(44, false),
                "disabled process keeps playing at its original level");
            ToggleControl(cards, 2);
            Check(controller.Keys.HasChords && SavedUp() == "K+L" && edited.Step == 2 &&
                mixer.Read(edited) == new Level(44, false), "restore control with saved steps and keys");
            EditUp();
            Tap(window, Key.Escape);
            Check(SavedUp() == "K+L", "cancel preserves combination");
            EditUp();
            Tap(window, Key.Delete);
            Check(!Settings.Load(path).Channels[2].Keys.ContainsKey(Operation.Up), "delete clears combination");
            window.Close();
            app.Shutdown();
        }
        finally
        {
            mixer.Scan();
            mixer.Set(test, original!.Value.Percent, original.Value.Muted);
        }
    }
}
