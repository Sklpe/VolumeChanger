using static VolumeChanger.Core.Strings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VolumeChanger.Core;

namespace VolumeChanger.UI;

public partial class ChannelCard : UserControl
{
    private readonly MainWindow host;
    private readonly Channel channel;
    private readonly Brush accent;
    private bool syncing;
    private Level? displayed;
    private int displayedStep;

    public ChannelCard(MainWindow host, Channel channel, int index)
    {
        InitializeComponent();
        this.host = host;
        this.channel = channel;
        accent = (index % 3) switch
        {
            0 => (Brush)FindResource("Mint"),
            1 => new SolidColorBrush(Color.FromRgb(181, 161, 255)),
            _ => new SolidColorBrush(Color.FromRgb(124, 191, 255))
        };
        ControlSwitch.IsChecked = channel.Enabled;
        ControlSwitch.ToolTip = channel.Enabled ? T.TurnOff : T.TurnOn;
        ProcessName.Text = channel.Name;
        ProcessName.ToolTip = channel.Name;
        First.Content = $"{channel.FirstStep}%";
        Second.Content = $"{channel.SecondStep}%";
        Fallback.Text = channel.Name[..1].ToUpperInvariant();
        Fallback.Foreground = accent;
        Logo.Source = ProcessList.Icon(channel.Name);
        if (Logo.Source != null) Fallback.Visibility = Visibility.Hidden;
        foreach (var action in Enum.GetValues<Operation>()) AddAction(action);
    }

    private void AddAction(Operation action)
    {
        var stack = new StackPanel { Margin = new Thickness(5, 0, 5, 0) };
        stack.Children.Add(new TextBlock
        {
            Text = action.Title(),
            Style = (Style)FindResource("Caption"),
            Margin = new Thickness(1, 0, 0, 7)
        });
        var field = new DockPanel { Background = Brushes.Transparent };
        bool set = channel.Keys.TryGetValue(action, out var key);
        if (set)
        {
            var clear = new Button
            {
                Style = (Style)FindResource("Icon"),
                Content = "\uE711",
                ToolTip = T.Clear,
                Width = 27,
                Height = 30,
                FontSize = 11
            };
            clear.Click += (_, _) => host.Unbind(channel, action);
            DockPanel.SetDock(clear, Dock.Right);
            field.Children.Add(clear);
        }
        var label = new TextBlock { Text = set ? key.ToString() : T.Assign, TextTrimming = TextTrimming.CharacterEllipsis };
        var bind = new Button
        {
            Content = label,
            Padding = new Thickness(3, 5, 3, 5),
            Height = 34,
            Background = Brushes.Transparent,
            FontSize = set ? 14 : 13,
            Foreground = (Brush)FindResource(!set ? "Secondary" : host.AppState.Keys.InputFailed && channel.Enabled ? "Coral" : "Ink"),
            ToolTip = set ? T.EditKey(key) : T.AssignKey
        };
        bind.Click += (_, _) => host.Record(channel, action);
        field.Children.Add(bind);
        stack.Children.Add(new Border
        {
            Background = (Brush)FindResource("Field"),
            CornerRadius = new CornerRadius(8),
            BorderBrush = (Brush)FindResource("Line"),
            BorderThickness = new Thickness(1),
            Child = field
        });
        Actions.Children.Add(stack);
    }

    public bool Refresh()
    {
        var level = host.AppState.Audio.Read(channel);
        bool missing = channel.Enabled && level == null;
        if (displayedStep == channel.Step && displayed == level && Volume.Value == (level?.Percent ?? 0))
            return missing;
        displayed = level;
        displayedStep = channel.Step;
        bool muted = level?.Muted == true;
        State.Text = !channel.Enabled ? T.ControlOff : level == null ? T.Waiting : muted ? T.Muted : T.Active;
        State.Foreground = level != null && !muted ? accent : (Brush)FindResource("Secondary");
        Sound.IsEnabled = Volume.IsEnabled = level != null;
        Sound.Content = muted ? "\uE74F" : level?.Percent switch
        {
            null or 0 => "\uE992",
            < 34 => "\uE993",
            < 67 => "\uE994",
            _ => "\uE995"
        };
        Sound.ToolTip = muted ? T.Unmute : T.MuteSound;
        Sound.Foreground = Volume.Foreground = muted ? (Brush)FindResource("Secondary") : accent;
        Percent.Text = level is Level v ? v.Percent + "%" : "—";
        syncing = true;
        if (!Volume.IsMouseCaptureWithin) Volume.Value = level?.Percent ?? 0;
        syncing = false;
        foreach (var button in new[] { First, Second })
        {
            bool chosen = (button == First) == (channel.Step == channel.FirstStep);
            button.Background = chosen ? (Brush)FindResource("Line") : Brushes.Transparent;
            button.Foreground = chosen ? accent : (Brush)FindResource("Secondary");
        }
        return missing;
    }

    private void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (syncing || !Volume.IsEnabled) return;
        int percent = (int)Math.Round(e.NewValue);
        displayed = null;
        if (host.AppState.Audio.Set(channel, percent)) Percent.Text = percent + "%";
    }

    private void StepClick(object sender, RoutedEventArgs e)
    {
        channel.SelectStep(sender == Second);
        host.AppState.Save();
        Refresh();
    }

    private void ControlClick(object sender, RoutedEventArgs e) =>
        host.SetControl(channel, ControlSwitch.IsChecked == true);

    private void EditStepsClick(object sender, RoutedEventArgs e) => host.EditSteps(channel);
    private void SoundClick(object sender, RoutedEventArgs e) => host.AppState.Execute(channel, Operation.Mute);
    private void EditClick(object sender, RoutedEventArgs e) => host.Edit(channel);
    private void RemoveClick(object sender, RoutedEventArgs e) => host.Remove(channel);
}
