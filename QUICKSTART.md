# VolumeChanger for Windows x64

For instructions in Russian, open README.ru.md.

1. Extract the archive. If .NET 10 Desktop Runtime x64 is missing, install it from [Microsoft](https://dotnet.microsoft.com/download/dotnet/10.0) or use the included installer if present.
2. Open VolumeChanger.exe or VolumeChanger.CMD.exe. Both use the same settings. Only one can run at a time.
3. Click **Add process**, select an app and start playback. If the slider stays gray, check the executable name in Task Manager under **Details**.
4. Click a shortcut and press the keys together. Release to save. Delete clears the shortcut and Esc cancels recording.

The initial shortcuts are F13/F14 for Brave and F15/F16 for Yandex Music. Use the gear next to the step sizes to set your own increments. Turn off a card to pause its shortcuts without interrupting playback.

Shortcuts still work in other apps. If you bind D to mute, typing D in a chat also toggles sound. Hold D to type more letters without toggling sound again.

In the console, use the arrow keys to select a process. Press 2 to add one, 4–7 to record keys, S to edit the steps, T to toggle control, L to switch language or 0 to exit.

Settings are stored in `%LOCALAPPDATA%\VolumeChanger\settings.json`.
