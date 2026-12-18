using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VolumeChanger.UI;

internal static class ProcessList
{
    public static IEnumerable<string> Names()
    {
        using var self = Process.GetCurrentProcess();
        int session = self.SessionId;
        foreach (var process in Process.GetProcesses())
        {
            string? name = null;
            using (process)
            {
                try
                {
                    if (process.SessionId == session && process.Id != Environment.ProcessId)
                        name = process.ProcessName + ".exe";
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
            if (name != null) yield return name;
        }
    }

    public static ImageSource? Icon(string name)
    {
        var processes = Process.GetProcessesByName(name[..^4]);
        string? path = null;
        foreach (var process in processes)
        {
            using (process)
            {
                try { path ??= process.MainModule?.FileName; }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                    or NotSupportedException)
                { }
            }
        }
        if (path == null && name.Equals("Яндекс Музыка.exe", StringComparison.OrdinalIgnoreCase))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "YandexMusic", name);
        if (path == null || !File.Exists(path)) return null;
        ExtractIconExW(path, 0, out nint icon, 0, 1);
        if (icon == 0) return null;
        try { return Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
        finally { DestroyIcon(icon); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string file, int index, out nint large, nint small, uint count);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);
}
