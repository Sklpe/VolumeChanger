using static VolumeChanger.Core.Strings;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using Change = VolumeChanger.Core.AudioChanges.Change;

namespace VolumeChanger.Core;

public readonly record struct Level(int Percent, bool Muted);

// Keep controls between scans so dragging a slider doesn't enumerate every endpoint.
public sealed class Mixer : IDisposable
{
    private readonly Dictionary<string, List<AudioSessionControl>> sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly AudioChanges changes = new();
    private readonly List<MMDevice> devices = [];
    private MMDeviceEnumerator? enumerator;
    private long nextCheck;
    private long lastScan;
    private bool fallback;
    internal int ScanCount { get; private set; }
    public IEnumerable<string> Names => sessions.Keys;
    public string? Error { get; private set; }

    // Called on the main thread. The infrequent safety scan covers missed
    // notifications (e.g. after sleep); unreliable drivers get a shorter retry.
    public bool Update()
    {
        var pending = changes.Take();
        if ((pending & Change.Devices) != 0 || Environment.TickCount64 >= nextCheck)
            Scan();
        else if ((pending & Change.Sessions) != 0)
            RefreshSessions();
        else return (pending & Change.Volume) != 0;
        return true;
    }

    public void Scan()
    {
        ScanCount++;
        ReleaseDevices();
        fallback = false;
        Error = null;
        try
        {
            enumerator = new MMDeviceEnumerator();
            try { fallback = enumerator.RegisterEndpointNotificationCallback(changes) < 0; }
            catch (Exception ex) when (Unavailable(ex)) { fallback = true; }
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                devices.Add(device);
                try
                {
                    var manager = device.AudioSessionManager;
                    manager.OnSessionCreated += changes.OnCreated;
                    AddSessions(manager.Sessions);
                }
                catch (Exception ex) when (Unavailable(ex)) { Error = T.DeviceUnavailable; }
            }
            if (devices.Count == 0) Error = T.NoDevices;
        }
        catch (Exception ex) when (Unavailable(ex)) { Error = T.NoMixer; }
        lastScan = Environment.TickCount64;
        nextCheck = lastScan + (fallback || Error != null ? 3000 : 60000);
    }

    private void RefreshSessions()
    {
        ScanCount++;
        ReleaseSessions();
        foreach (var device in devices)
        {
            try
            {
                var manager = device.AudioSessionManager;
                manager.RefreshSessions();
                AddSessions(manager.Sessions);
            }
            catch (Exception ex) when (Unavailable(ex)) { Error = T.DeviceUnavailable; }
        }
        lastScan = Environment.TickCount64;
        if (fallback || Error != null) nextCheck = Math.Min(nextCheck, lastScan + 3000);
    }

    private void AddSessions(SessionCollection all)
    {
        int count = all.Count;
        for (int i = 0; i < count; i++)
        {
            AudioSessionControl? session = null;
            try
            {
                session = all[i];
                var pid = (int)session.GetProcessID;
                if (pid <= 0) continue;
                var state = session.State;
                if (state == AudioSessionState.AudioSessionStateExpired) continue;
                using var process = Process.GetProcessById(pid);
                string name = process.ProcessName + ".exe";
                if (!sessions.TryGetValue(name, out var group)) sessions[name] = group = [];
                try { session.RegisterEventClient(changes); }
                catch (Exception ex) when (Unavailable(ex)) { fallback = true; }
                if (state == AudioSessionState.AudioSessionStateActive) group.Insert(0, session);
                else group.Add(session);
                session = null;
            }
            catch (Exception ex) when (Unavailable(ex)) { /* Process already exited. */ }
            finally { if (session != null) Release(session); }
        }
    }

    private static bool Unavailable(Exception ex) => ex is COMException or InvalidOperationException
        or ArgumentException or System.ComponentModel.Win32Exception or UnauthorizedAccessException
        or InvalidCastException or NotSupportedException;

    public Level? Read(Channel channel)
    {
        if (channel.Enabled && sessions.TryGetValue(channel.Name, out var group))
            foreach (var session in group)
                try
                {
                    var volume = session.SimpleAudioVolume;
                    if (volume != null) return new Level((int)Math.Round(volume.Volume * 100), volume.Mute);
                }
                catch (Exception ex) when (Unavailable(ex)) { }
        return null;
    }

    public bool Set(Channel channel, int? percent = null, bool? mute = null)
    {
        if (!channel.Enabled || !sessions.TryGetValue(channel.Name, out var group)) return false;
        bool success = false;
        foreach (var session in group)
            try
            {
                var volume = session.SimpleAudioVolume;
                if (volume == null) continue;
                if (percent is int value) volume.Volume = Math.Clamp(value, 0, 100) / 100f;
                if (mute is bool state) volume.Mute = state;
                success = true;
            }
            catch (Exception ex) when (Unavailable(ex)) { }
        return success;
    }

    public bool Execute(Channel channel, Operation action)
    {
        if (!channel.Enabled) return false;
        if (action == Operation.Step)
        {
            channel.SwitchStep();
            return true;
        }
        // A minimized window does not run its UI timer. Resolve new sessions
        // before handling the first key, including apps started in the meantime.
        Update();
        var level = Read(channel);
        if (level == null && Environment.TickCount64 - lastScan > 750)
        {
            RefreshSessions();
            level = Read(channel);
        }
        if (level == null) return false;
        return action == Operation.Mute
            ? Set(channel, mute: !level.Value.Muted)
            : Set(channel, level.Value.Percent + (action == Operation.Up ? channel.Step : -channel.Step));
    }

    private static void Release(IDisposable item)
    {
        try { item.Dispose(); }
        catch (Exception ex) when (Unavailable(ex)) { /* Device disconnected. */ }
    }

    private void ReleaseSessions()
    {
        foreach (var group in sessions.Values)
            foreach (var control in group) Release(control);
        sessions.Clear();
    }

    private void ReleaseDevices()
    {
        ReleaseSessions();
        foreach (var device in devices) Release(device);
        devices.Clear();
        if (enumerator == null) return;
        try { enumerator.UnregisterEndpointNotificationCallback(changes); }
        catch (Exception ex) when (Unavailable(ex)) { }
        Release(enumerator);
        enumerator = null;
    }

    public void Dispose() => ReleaseDevices();
}
