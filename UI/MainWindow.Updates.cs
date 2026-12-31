using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using VolumeChanger.Core;
using static VolumeChanger.Core.Strings;

namespace VolumeChanger.UI;

public partial class MainWindow
{
    private readonly DispatcherTimer updateTimer = new();
    private Updates? updates;
    private bool checking, installing, updateError, paused, closed;

    private void SetupUpdates(Updates? source)
    {
        if (source == null) return;
        updates = source;
        Title = $"VolumeChanger {Updates.Current}";
        UpdateBannerState();
        Loaded += async (_, _) => await CheckUpdates();
        updateTimer.Tick += async (_, _) => await CheckUpdates();
        Closing += (_, e) => { if (installing) e.Cancel = true; };
        Closed += (_, _) => { closed = true; updateTimer.Stop(); };
    }

    private async Task CheckUpdates()
    {
        if (updates == null || checking || installing || closed) return;
        checking = true;
        updateTimer.Stop();
        UpdateBannerState();
        await updates.CheckAsync();
        checking = false;
        if (closed) return;
        UpdateBannerState();
        updateTimer.Interval = updates.NextCheck;
        updateTimer.Start();
    }

    private void UpdateBannerState()
    {
        if (updates == null) return;
        bool block = updates.Required || installing;
        if (block != paused)
        {
            paused = block;
            if (block && page != Page.Home) Finish(false);
            TrackSettings.IsEnabled = Add.IsEnabled = Scroll.IsEnabled = !block;
            if (block) AppState.Keys.Clear();
            else AppState.Keys.Register(AppState.Config);
        }
        UpdateBanner.Visibility = block || updates.Available != null ? Visibility.Visible : Visibility.Collapsed;
        UpdateTitle.Text = updates.Required ? T.UpdateRequired : T.UpdateAvailable(updates.Available?.Version);
        UpdateText.Text = installing ? T.Updating : updateError ? T.UpdateError : T.UpdateHint;
        UpdateButton.Content = installing ? T.Updating : checking ? T.Checking :
            updates.Available == null || updateError ? T.RetryUpdate : T.Update;
        UpdateButton.IsEnabled = !installing && !checking;
        ManualButton.Visibility = updateError && !installing ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void InstallUpdate(object sender, RoutedEventArgs e)
    {
        if (updates == null || installing || checking) return;
        installing = true;
        updateTimer.Stop();
        UpdateBannerState();
        try
        {
            if (await updates.InstallAsync())
            {
                installing = false;
                Close();
                return;
            }
        }
        catch (Exception) { /* Show a retry and the official release page below. */ }
        installing = false;
        updateError = true;
        UpdateBannerState();
        updateTimer.Start();
    }

    private void ManualUpdate(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(Updates.Releases + "/latest") { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this, Updates.Releases + "/latest"); }
    }
}
