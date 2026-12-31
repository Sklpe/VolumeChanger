using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VolumeChanger.Core;
using VolumeChanger.UI;

namespace VolumeChanger.Tests;

internal static partial class Program
{
    private static void CheckTracks(string path)
    {
        var settings = new Settings();
        var chord = Shortcut.FromKeys(['K', 'L'], 0);
        settings.BindTrack(TrackAction.Previous, chord);
        settings.BindTrack(TrackAction.Next, new Shortcut('N', Mods.Ctrl));
        Check(Rejected(() => settings.BindTrack(TrackAction.Next, new Shortcut('K'))),
            "track shortcuts reject overlapping bindings");
        settings.Save(path);
        settings = Settings.Load(path);
        Check(settings.Channels.Count == 0 && settings.Tracks[TrackAction.Previous] == chord &&
            settings.Tracks[TrackAction.Next] == new Shortcut('N', Mods.Ctrl), "global shortcuts round trip without apps");
        using var keys = new Hotkeys();
        var actions = new List<TrackAction>();
        keys.TrackPressed += actions.Add;
        keys.Load(settings, _ => false);
        void Down(int key) => keys.Transition(key, true);
        void Up(int key) => keys.Transition(key, false);
        Down('L'); Down('K'); Down('K'); Down('L'); Up('K'); Up('L');
        Down('N'); Up('N'); Down(162); Down('N'); Down('N'); Up('N'); Up(162);
        Check(actions.SequenceEqual([TrackAction.Previous, TrackAction.Next]), "track keys fire once per press with exact modifiers");
        var app = new Channel { Name = "music.exe", Enabled = false };
        settings.Channels.Add(app);
        Check(Rejected(() => settings.Bind(app, Operation.Mute, new Shortcut('L'))), "app cannot take a track key");
        settings.Bind(app, Operation.Up, new Shortcut('F'));
        Check(Rejected(() => settings.BindTrack(TrackAction.Next, new Shortcut('F'))), "track cannot take an app key");
        keys.Load(settings, _ => false);
        Down('K'); Down('L'); Up('L'); Up('K');
        Check(actions.Count == 3 && !keys.UsesKey('F'), "disabled channel does not disable global controls");
        settings.BindTrack(TrackAction.Previous, null);
        settings.Save(path);
        keys.Load(Settings.Load(path), _ => false);
        Check(!keys.UsesKey('K') && keys.UsesKey('N'), "clearing one track shortcut keeps the other");
        Check(TrackControls.MediaKey(TrackAction.Previous) == 0xB1 && TrackControls.MediaKey(TrackAction.Next) == 0xB0,
            "map previous and next to Windows media keys");

        Check(!settings.Tracks.ContainsKey(TrackAction.PlayPause), "play/pause starts unassigned in older settings");
        Check(Rejected(() => settings.BindTrack(TrackAction.PlayPause, new Shortcut('N', Mods.Ctrl))),
            "play/pause cannot take the next track binding");
        settings.BindTrack(TrackAction.PlayPause, Shortcut.FromKeys(['J', 'M'], 0));
        settings.Save(path);
        keys.Load(Settings.Load(path), _ => false);
        actions.Clear();
        Down('J'); Down('M'); Down('M'); Down('J'); Up('M'); Up('J');
        Check(actions.SequenceEqual([TrackAction.PlayPause]), "holding a chord pauses only once");
        Down('M'); Down('J'); Up('M'); Up('J');
        Check(actions.SequenceEqual([TrackAction.PlayPause, TrackAction.PlayPause]) &&
            TrackControls.MediaKey(TrackAction.PlayPause) == 0xB3, "second tap sends the same Windows toggle to resume");
        Check(TrackControls.Send(TrackAction.PlayPause, new Shortcut(0xB3)),
            "physical play/pause key does not require another media command");
    }

    private static void CheckTrackEditor(MainWindow window, Controller controller, string path)
    {
        void Press(string button) => Click(Find<Button>(window, button));
        Press("TrackSettings");
        Check(Find<StackPanel>(window, "TrackEditor").IsVisible && !controller.Keys.UsesKey(0x7C),
            "track editor pauses hotkeys");
        Press("BindPrevious");
        Tap(window, Key.F13);
        Check(Find<TextBlock>(window, "DialogError").Text != "", "track editor shows app binding conflict");
        Tap(window, Key.F17);
        Press("BindNext");
        KeyEvent(window, Key.K, true);
        KeyEvent(window, Key.L, true);
        KeyEvent(window, Key.K, false);
        KeyEvent(window, Key.L, false);
        var saved = Settings.Load(path);
        Check(saved.Tracks[TrackAction.Previous].ToString() == "F17" && saved.Tracks[TrackAction.Next].ToString() == "K+L",
            "record a global function key and chord");
        Press("BindPlayPause");
        Tap(window, Key.F18);
        Check(Settings.Load(path).Tracks[TrackAction.PlayPause].ToString() == "F18" &&
            Find<TextBlock>(window, "PlayPauseLabel").Text == "F18", "save and display the play/pause shortcut");
        Snapshot(window, "tracks");
        Press("ClearPlayPause");
        Check(Settings.Load(path).Tracks.Count == 2 && !controller.Config.Tracks.ContainsKey(TrackAction.PlayPause),
            "clearing play/pause keeps the other two bindings");
        Press("BindNext");
        Tap(window, Key.Escape);
        Check(Find<TextBlock>(window, "NextLabel").Text == "K+L", "cancel returns to tracks without changing the bind");
        Press("ClearPrevious");
        Press("BindNext");
        Tap(window, Key.Delete);
        Press("Confirm");
        Check(Settings.Load(path).Tracks.Count == 0 && controller.Keys.UsesKey(0x7C),
            "clear via cross and Delete, then resume app shortcuts");
    }
}
