using System.Diagnostics;
using System.IO.Compression;

namespace VolumeChanger.Core;

public static class UpdateInstaller
{
    private static readonly string[] Names = ["VolumeChanger.exe", "VolumeChanger.CMD.exe"];
    private static string Stage(string folder, Guid id) => Path.Combine(folder, $".VolumeChanger-update-{id:N}");
    private static string Ready(Guid id) => $@"Local\VolumeChanger.Ready.{id:N}";

    // Only the two known single-file executables can be replaced. No paths or
    // commands from the archive or remote policy are passed to Process.Start.
    internal static void Install(byte[] package, Version target)
    {
        string exe = Environment.ProcessPath!;
        if (!Names.Contains(Path.GetFileName(exe), StringComparer.OrdinalIgnoreCase) ||
            File.Exists(Path.ChangeExtension(exe, ".runtimeconfig.json")) || target <= Updates.Current)
            throw new InvalidOperationException("Use a portable release.");
        string folder = Path.GetDirectoryName(exe)!;
        Guid id = Guid.NewGuid();
        string stage = Stage(folder, id);
        Directory.CreateDirectory(stage);
        try
        {
            Extract(package, stage, target);
            var installed = Names.Where(name => File.Exists(Path.Combine(folder, name))).ToArray();
            foreach (var name in installed)
            {
                var old = BinaryVersion(Path.Combine(folder, name), name);
                if (old > target) throw new InvalidDataException("A newer executable is already installed.");
            }
            Swap(folder, stage, installed, () => StartReplacement(exe, id));
        }
        catch
        {
            // Failed rollbacks leave the corresponding backup for manual recovery.
            Clean(stage, backups: false);
            throw;
        }
    }

    private static Version BinaryVersion(string path, string name)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        if (info.OriginalFilename != Path.ChangeExtension(name, ".dll") ||
            info.ProductName != Path.GetFileNameWithoutExtension(name)) throw new InvalidDataException();
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
    }

    internal static void Extract(byte[] package, string stage, Version target)
    {
        using var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        foreach (var name in Names)
        {
            var entry = zip.Entries.Single(e => e.FullName == name);
            if (entry.Length is <= 0 or > 32 * 1024 * 1024) throw new InvalidDataException();
            string path = Path.Combine(stage, name);
            using (var input = entry.Open())
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[81920];
                int count;
                while ((count = input.Read(buffer)) > 0)
                {
                    if (output.Length + count > entry.Length) throw new InvalidDataException();
                    output.Write(buffer, 0, count);
                }
                if (output.Length != entry.Length) throw new InvalidDataException();
            }
            if (BinaryVersion(path, name) != target) throw new InvalidDataException("Unexpected file version.");
        }
    }

    internal static void Swap(string folder, string stage, string[] names, Action start)
    {
        var moved = new List<string>();
        try
        {
            foreach (var name in names)
            {
                string live = Path.Combine(folder, name);
                File.Move(live, Path.Combine(stage, name + ".old"));
                moved.Add(name);
                File.Move(Path.Combine(stage, name), live);
            }
            start();
        }
        catch
        {
            foreach (var name in moved.AsEnumerable().Reverse())
            {
                try
                {
                    string live = Path.Combine(folder, name);
                    if (File.Exists(live)) File.Move(live, Path.Combine(stage, name));
                    File.Move(Path.Combine(stage, name + ".old"), live);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            throw;
        }
    }

    // The old instance stays alive until the replacement has entered managed
    // code. A missing runtime or a launch failure therefore triggers rollback.
    private static void StartReplacement(string exe, Guid id)
    {
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Ready(id));
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            ArgumentList = { "--updated", Environment.ProcessId.ToString(), id.ToString("N") }
        };
        using var next = Process.Start(start) ?? throw new InvalidOperationException();
        for (int i = 0; i < 200; i++)
        {
            if (ready.WaitOne(100)) return;
            if (next.HasExited) break;
        }
        throw new InvalidOperationException("The update could not start.");
    }

    // Called before acquiring the single-instance mutex in either program.
    public static bool Complete(string[] args)
    {
        if (args is not ["--updated", var pid, var token]) return true;
        if (!int.TryParse(pid, out int parentId) || !Guid.TryParseExact(token, "N", out var id)) return false;
        try
        {
            using var parent = Process.GetProcessById(parentId);
            using var ready = EventWaitHandle.OpenExisting(Ready(id));
            if (!ready.Set() || !parent.WaitForExit(30000)) return false;
            Clean(Stage(AppContext.BaseDirectory, id), backups: true);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or WaitHandleCannotBeOpenedException
            or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static void Clean(string stage, bool backups)
    {
        try
        {
            if (!Directory.Exists(stage) || File.GetAttributes(stage).HasFlag(FileAttributes.ReparsePoint)) return;
            foreach (string name in Names)
            {
                File.Delete(Path.Combine(stage, name));
                if (backups) File.Delete(Path.Combine(stage, name + ".old"));
            }
            Directory.Delete(stage);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
