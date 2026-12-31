# VolumeChanger for Windows x64

For instructions in Russian, open README.ru.md.

1. Extract the archive. If .NET 10 Desktop Runtime x64 is missing, install it from [Microsoft](https://dotnet.microsoft.com/download/dotnet/10.0) or use the included installer if present.
2. Open VolumeChanger.exe or VolumeChanger.CMD.exe. Both use the same settings. Only one can run at a time.
3. Click **Add process**, select an app and start playback. If the slider stays gray, check the executable name in Task Manager under **Details**.
4. Click a shortcut and press the keys together. Release to save. Delete clears the shortcut and Esc cancels recording.

The initial shortcuts are F13/F14 for Brave and F15/F16 for Yandex Music. Use the gear next to the step sizes to set your own increments. Turn off a card to pause its shortcuts without interrupting playback.

Shortcuts still work in other apps. If you bind D to mute, typing D in a chat also toggles sound. Hold D to type more letters without toggling sound again.

In the console, use the arrow keys to select a process. Press 2 to add one, 4–7 to record keys, S to edit the steps, T to toggle control, L to switch language or 0 to exit.

From 3.5.0 on, click **Update** or press **U** in the console when a release is available. If U is bound, press Esc first. The app verifies the ZIP, updates the installed EXEs and restarts. Keep the files in a writable folder with their original names. An unsupported version pauses controls until updated. [How updates work](https://github.com/Sklpe/VolumeChanger/blob/main/docs/updates.md)

Settings are stored in `%LOCALAPPDATA%\VolumeChanger\settings.json`.

Open **Tracks** in the mixer. In the console, press **P** to bind previous track, **N** for next track or **Space** for play/pause. The same shortcut pauses and resumes playback. All three are unassigned by default and work without adding a process. These shortcuts control the same player as the Windows media keys.
