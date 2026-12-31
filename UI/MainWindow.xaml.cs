using static VolumeChanger.Core.Strings;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using VolumeChanger.Core;

namespace VolumeChanger.UI;

public partial class MainWindow : Window
{
    internal Controller AppState { get; }
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly HashSet<int> held = [];
    private Mods modifiers;
    private enum Page { Home, NameEntry, Binding, Steps, Delete, Tracks }
    private Page page;
    private Channel? target;
    private Operation recording;
    private TrackAction? trackRecording;
    private string[] processes = [];
    private long statusUntil;
    private string activity = "";

    public MainWindow(Controller controller, Updates? updates = null)
    {
        AppState = controller;
        InitializeComponent();
        ApplyLanguage();
        SourceInitialized += (_, _) =>
        {
            int dark = 1;
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, 4);
        };
        ComponentDispatcher.ThreadFilterMessage += FilterMessage;
        Deactivated += (_, _) => { if (page == Page.Binding) Finish(false); };
        Closed += (_, _) =>
        {
            timer.Stop();
            ComponentDispatcher.ThreadFilterMessage -= FilterMessage;
            AppState.Dispose();
        };
        AppState.Activity += message =>
        {
            if (WindowState == WindowState.Minimized) return;
            activity = message;
            statusUntil = Environment.TickCount64 + 2300;
            Refresh();
        };
        BuildCards();
        timer.Tick += (_, _) =>
        {
            bool expired = statusUntil != 0 && Environment.TickCount64 >= statusUntil;
            if (expired) statusUntil = 0;
            if (AppState.Audio.Update() || expired) Refresh();
        };
        StateChanged += (_, _) =>
        {
            timer.IsEnabled = WindowState != WindowState.Minimized;
            if (!timer.IsEnabled) return;
            AppState.Audio.Update();
            Refresh();
        };
        timer.Start();
        SetupUpdates(updates);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    private void FilterMessage(ref MSG msg, ref bool handled)
    {
        AppState.Keys.ProcessMessage(msg.hwnd, msg.message, msg.lParam);
    }

    private void Refresh()
    {
        bool missing = false;
        foreach (ChannelCard card in Cards.Children) missing |= card.Refresh();
        var warning = AppState.Warning;
        Status.Foreground = (Brush)FindResource(warning == null ? "Secondary" : "Coral");
        var channels = AppState.Config.Channels;
        Status.Text = warning ?? (Environment.TickCount64 < statusUntil ? activity :
            !channels.Any(c => c.Enabled) && channels.Count > 0 ? T.ControlHint :
            missing ? T.NoAudioHint : T.SavedHint);
    }

    private void BuildCards()
    {
        Cards.Children.Clear();
        foreach (var channel in AppState.Config.Channels)
            Cards.Children.Add(new ChannelCard(this, channel, Cards.Children.Count));
        Empty.Visibility = Cards.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Refresh();
    }

    private void ApplyLanguage()
    {
        DataContext = T;
        foreach (var button in new[] { English, Russian })
        {
            bool selected = (button == Russian) == T.Russian;
            button.Background = selected ? (Brush)FindResource("Line") : Brushes.Transparent;
            button.Foreground = (Brush)FindResource(selected ? "Mint" : "Secondary");
        }
        statusUntil = 0;
    }

    private void LanguageClick(object sender, RoutedEventArgs e)
    {
        AppState.ChangeLanguage(sender == Russian ? "ru" : "en");
        ApplyLanguage();
        UpdateBannerState();
        BuildCards();
    }

    internal void SetControl(Channel channel, bool enabled)
    {
        AppState.SetEnabled(channel, enabled);
        activity = $"{channel.Name}  •  {(enabled ? T.ControlOn : T.ControlOff)}";
        statusUntil = Environment.TickCount64 + 2300;
        BuildCards();
    }

    private void Open(Page next, Channel? channel, string title, string hint)
    {
        page = next;
        target = channel;
        AppState.Keys.Clear();
        Home.IsEnabled = false;
        Shade.Visibility = Visibility.Visible;
        TrackEditor.Visibility = next == Page.Tracks ? Visibility.Visible : Visibility.Collapsed;
        Cancel.Visibility = next == Page.Tracks ? Visibility.Collapsed : Visibility.Visible;
        Editor.Visibility = next == Page.NameEntry ? Visibility.Visible : Visibility.Collapsed;
        StepEditor.Visibility = ResetSteps.Visibility = next == Page.Steps ? Visibility.Visible : Visibility.Collapsed;
        Recorder.Visibility = next == Page.Binding ? Visibility.Visible : Visibility.Collapsed;
        DialogTitle.Text = title;
        Hint.Text = hint;
        DialogError.Text = "";
        Confirm.Content = next == Page.Tracks ? T.Close : next == Page.Delete ? T.Remove : next == Page.Binding ? T.Clear :
            channel == null ? T.Add : T.Save;
        Confirm.Background = (Brush)FindResource(next == Page.Delete ? "Coral" : "Mint");
        Confirm.Visibility = next != Page.Binding || (trackRecording is { } track
            ? AppState.Config.Tracks.ContainsKey(track) : channel!.Keys.ContainsKey(recording))
            ? Visibility.Visible : Visibility.Collapsed;
        if (next == Page.Binding) Recorder.Focus();
        else Cancel.Focus();
    }

    private void Finish(bool save)
    {
        bool added = page == Page.NameEntry && target == null && save;
        page = Page.Home;
        trackRecording = null;
        Shade.Visibility = Visibility.Collapsed;
        Home.IsEnabled = true;
        if (processes.Length != 0)
        {
            Suggestions.ItemsSource = null;
            processes = [];
        }
        if (save) AppState.Save();
        AppState.Keys.Register(AppState.Config);
        BuildCards();
        if (added) Scroll.ScrollToEnd();
    }

    private void AddClick(object sender, RoutedEventArgs e) => Edit(null);

    internal void Edit(Channel? channel)
    {
        Open(Page.NameEntry, channel, channel == null ? T.AddProcess : T.EditProcess,
            T.ProcessHint);
        processes = AppState.Audio.Names.Concat(ProcessList.Names().Order(StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        NameBox.Text = channel?.Name ?? "";
        FilterNames();
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void Filter(object sender, TextChangedEventArgs e) => FilterNames();

    private void FilterNames()
    {
        Suggestions.ItemsSource = processes.Where(p => p.Contains(NameBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void SelectName(object sender, SelectionChangedEventArgs e)
    {
        if (Suggestions.SelectedItem is not string name) return;
        NameBox.Text = name;
        NameBox.CaretIndex = name.Length;
    }

    internal void Remove(Channel channel) => Open(Page.Delete, channel, T.RemoveTitle,
        T.RemoveHint(channel.Name));

    internal void EditSteps(Channel channel)
    {
        Open(Page.Steps, channel, T.VolumeSteps,
            $"{channel.Name}\n{T.StepsHint}");
        FirstBox.Text = channel.FirstStep.ToString();
        SecondBox.Text = channel.SecondStep.ToString();
        FirstBox.Focus();
    }

    private void SelectStepText(object sender, KeyboardFocusChangedEventArgs e) => ((TextBox)sender).SelectAll();

    private void StepTextChanged(object sender, TextChangedEventArgs e) => DialogError.Text = "";

    private void ResetStepsClick(object sender, RoutedEventArgs e)
    {
        FirstBox.Text = Channel.DefaultFirst.ToString();
        SecondBox.Text = Channel.DefaultSecond.ToString();
        DialogError.Text = "";
    }

    internal void Unbind(Channel channel, Operation action)
    {
        AppState.Config.Bind(channel, action, null);
        Finish(true);
    }

    private void TracksClick(object sender, RoutedEventArgs e) => ShowTracks();

    private void ShowTracks()
    {
        trackRecording = null;
        Open(Page.Tracks, null, T.Tracks, T.TrackHint);
        ShowKey(TrackAction.Previous, PreviousLabel, BindPrevious, ClearPrevious);
        ShowKey(TrackAction.Next, NextLabel, BindNext, ClearNext);
        ShowKey(TrackAction.PlayPause, PlayPauseLabel, BindPlayPause, ClearPlayPause);
        BindPrevious.Focus();

        void ShowKey(TrackAction action, TextBlock label, Button edit, Button clear)
        {
            edit.Tag = clear.Tag = action;
            bool set = AppState.Config.Tracks.TryGetValue(action, out var key);
            label.Text = set ? key.ToString() : T.Assign;
            label.Foreground = (Brush)FindResource(set ? "Mint" : "Ink");
            edit.ToolTip = set ? T.EditKey(key) : T.AssignKey;
            clear.Visibility = set ? Visibility.Visible : Visibility.Hidden;
        }
    }

    private void RecordTrack(object sender, RoutedEventArgs e)
    {
        trackRecording = (TrackAction)((Button)sender).Tag;
        ResetRecording();
        Open(Page.Binding, null, T.RecordTitle, trackRecording.Value.Title());
    }

    private void ClearTrack(object sender, RoutedEventArgs e) =>
        SaveTrack((TrackAction)((Button)sender).Tag, null);

    private void SaveTrack(TrackAction action, Shortcut? key)
    {
        AppState.Config.BindTrack(action, key);
        AppState.Save();
        ShowTracks();
        DialogError.Text = AppState.SaveError ?? "";
    }

    private void CancelEditor()
    {
        if (page == Page.Binding && trackRecording != null) ShowTracks();
        else Finish(false);
    }

    internal void Record(Channel channel, Operation action)
    {
        recording = action;
        ResetRecording();
        Open(Page.Binding, channel, T.RecordTitle, $"{channel.Name}   /   {action.Title()}");
    }

    private void ResetRecording()
    {
        held.Clear();
        modifiers = 0;
        Preview.Text = T.WaitingKey;
    }

    private void Assign(Shortcut? key)
    {
        try
        {
            if (trackRecording is { } track) { SaveTrack(track, key); return; }
            AppState.Assign(target!, recording, key);
            activity = $"{target!.Name}  •  {recording.Title()}  •  {key?.ToString() ?? T.Cleared}";
            statusUntil = Environment.TickCount64 + 3000;
            Finish(true);
        }
        catch (ArgumentException ex) { ResetRecording(); DialogError.Text = ex.Message; }
    }

    private void CancelClick(object sender, RoutedEventArgs e) => CancelEditor();

    private void ConfirmClick(object sender, RoutedEventArgs e)
    {
        if (page == Page.Tracks) { Finish(false); return; }
        if (page == Page.Binding) { Assign(null); return; }
        if (page == Page.Delete) AppState.Config.Channels.Remove(target!);
        else if (page == Page.Steps)
        {
            try { target!.SetSteps(FirstBox.Text, SecondBox.Text); }
            catch (ArgumentException ex) { DialogError.Text = ex.Message; return; }
        }
        else if (page == Page.NameEntry)
        {
            try
            {
                string name = AppState.Config.CheckName(NameBox.Text, target);
                if (target == null) AppState.Config.Channels.Add(new Channel { Name = name });
                else target.Name = name;
            }
            catch (ArgumentException ex) { DialogError.Text = ex.Message; return; }
        }
        else return;
        Finish(true);
    }

    private static Key ActualKey(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key
    };

    private static Mods Modifier(Key key) => key switch
    {
        Key.LeftCtrl or Key.RightCtrl => Mods.Ctrl,
        Key.LeftAlt or Key.RightAlt => Mods.Alt,
        Key.LeftShift or Key.RightShift => Mods.Shift,
        _ => 0
    };

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (page == Page.Home) return;
        Key key = ActualKey(e);
        if (page == Page.Binding)
        {
            e.Handled = true;
            if (e.IsRepeat) return;
            if (key is Key.LWin or Key.RWin || Keyboard.Modifiers.HasFlag(ModifierKeys.Windows))
            {
                ResetRecording();
                DialogError.Text = T.NoWin;
                return;
            }
            DialogError.Text = "";
            modifiers |= (Mods)Keyboard.Modifiers | Modifier(key);
            if (Modifier(key) == 0) held.Add(KeyInterop.VirtualKeyFromKey(key));
            Preview.Text = held.Count == 0 ? Shortcut.Prefix(modifiers) + "…" :
                Shortcut.FromKeys(held, modifiers).ToString();
        }
        else if (key == Key.Escape) { e.Handled = true; Finish(false); }
        else if (key == Key.Enter && ((page == Page.NameEntry && !Cancel.IsKeyboardFocused) ||
                 (page == Page.Steps && StepEditor.IsKeyboardFocusWithin)))
        {
            e.Handled = true;
            ConfirmClick(sender, e);
        }
    }

    private void KeyReleased(object sender, KeyEventArgs e)
    {
        if (page != Page.Binding) return;
        e.Handled = true;
        var key = ActualKey(e);
        if (held.Count == 0)
        {
            modifiers &= ~Modifier(key);
            Preview.Text = modifiers == 0 ? T.WaitingKey : Shortcut.Prefix(modifiers) + "…";
            return;
        }
        if (!held.Contains(KeyInterop.VirtualKeyFromKey(key)) && (modifiers & Modifier(key)) == 0) return;
        var shortcut = Shortcut.FromKeys(held, modifiers);
        if (shortcut == new Shortcut(27)) { CancelEditor(); return; }
        Assign(shortcut == new Shortcut(46) ? null : shortcut);
    }
}
