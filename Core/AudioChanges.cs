using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace VolumeChanger.Core;

// Core Audio can call these on a different thread. Coalesce changes and leave
// all session enumeration, COM disposal and UI work to the owning thread.
internal sealed class AudioChanges : IMMNotificationClient, IAudioSessionEventsHandler
{
    [Flags]
    internal enum Change { None = 0, Volume = 1, Sessions = 2, Devices = 4 }
    private int pending;

    internal Change Take() => (Change)Interlocked.Exchange(ref pending, 0);
    private void Mark(Change change) => Interlocked.Or(ref pending, (int)change);

    public void OnDeviceStateChanged(string id, DeviceState state) => Mark(Change.Devices);
    public void OnDeviceAdded(string id) => Mark(Change.Devices);
    public void OnDeviceRemoved(string id) => Mark(Change.Devices);
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string id) => Mark(Change.Devices);
    public void OnPropertyValueChanged(string id, PropertyKey key) { }

    public void OnCreated(object sender, IAudioSessionControl control) => Mark(Change.Sessions);
    public void OnStateChanged(AudioSessionState state) => Mark(Change.Sessions);
    public void OnSessionDisconnected(AudioSessionDisconnectReason reason) => Mark(Change.Sessions);
    public void OnVolumeChanged(float volume, bool muted) => Mark(Change.Volume);
    public void OnDisplayNameChanged(string name) { }
    public void OnIconPathChanged(string path) { }
    public void OnChannelVolumeChanged(uint count, IntPtr volumes, uint channel) { }
    public void OnGroupingParamChanged(ref Guid groupingId) { }
}
