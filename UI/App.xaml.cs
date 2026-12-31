using static VolumeChanger.Core.Strings;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using VolumeChanger.Core;

namespace VolumeChanger.UI;

public partial class App : Application
{
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (!UpdateInstaller.Complete(e.Args)) { Shutdown(1); return; }
        // The mixer is mostly static. Avoid a dedicated Direct3D surface and
        // driver allocations for every window, even while minimized.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        instance = new Mutex(true, Controller.Instance, out var first);
        try
        {
            if (!first)
            {
                MessageBox.Show(Controller.AlreadyRunning, "VolumeChanger");
                Shutdown();
                return;
            }
            MainWindow = new MainWindow(new Controller(Settings.DefaultPath), new Updates());
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"{ex.Message}\n\n{T.SettingsFile}: {Settings.DefaultPath}", "VolumeChanger",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
