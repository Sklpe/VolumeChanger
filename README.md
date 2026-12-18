# VolumeChanger

[Русская инструкция](README.ru.md)

Turn down your browser without touching your music, even when both are playing through the same speakers. VolumeChanger gives each Windows app its own volume shortcuts, mute button and two adjustable step sizes.

![VolumeChanger showing independent controls for Brave and Yandex Music](docs/mixer.png)

## Run it

On Windows x64, extract the release ZIP and open **VolumeChanger.exe** for the desktop mixer or **VolumeChanger.CMD.exe** for the console. Run one at a time. Both use the same settings.

You'll need the **[.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0)**. If you have the `with-runtime` archive, you can run the included Microsoft installer once. VolumeChanger never launches the installer automatically.

## Set up an app

1. Click **Add process**. Pick a running process or type its filename, such as `firefox.exe`.
2. Play audio in the app. The slider becomes available when the app appears in the Windows mixer.
3. Click a shortcut, hold the desired keys together and release. **Delete** clears the binding and **Esc** cancels.
4. Use the gear beside **Step** to change the two increments. For example, with 2% and 5% selected as your presets, you can make small adjustments or move from 50% to 55% in one press.

The switch on each card releases that app's shortcuts and disables its audio controls. Turning the switch off leaves playback and volume alone. Minimize the window to keep shortcuts active.

### First launch

| Process | Volume down | Volume up |
| --- | --- | --- |
| `brave.exe` | F13 | F14 |
| `Яндекс Музыка.exe` | F15 | F16 |

You can replace these defaults with keys on your keyboard. Try **Ctrl+Shift+K** or **K+L**. Windows reserves registered single keys for the mixer, so binding **K** alone can prevent you from typing it elsewhere. With **K+L**, both letters still reach the active app. Pressing them together also changes the volume.

## Console controls

| Key | Action |
| --- | --- |
| ↑ / ↓ or 3 | Select a process |
| 1 / 2 / 8 | Edit, add or remove a process |
| 4 / 5 / 6 / 7 | Record volume down, volume up, mute or step shortcuts |
| − / + / M | Change volume or toggle mute |
| 9 / S | Switch or edit step sizes |
| T / L | Toggle control of the selected app or switch language |
| Esc / 0 | Toggle menu mode or exit |

Press **Esc** in the main menu if you need a key that's already part of a shortcut. Press it again to resume shortcuts.

## Settings and audio sessions

Both interfaces save preferences in `%LOCALAPPDATA%\VolumeChanger\settings.json`. The app uses Windows audio sessions, so changing one process leaves the system volume alone. If several sessions share the same executable name, the slider shows one session, preferring one that's playing, and adjustments apply to all of them.

## Build and test

Use Windows x64, PowerShell 7 and the .NET 10 SDK. From the repository root, run

```powershell
dotnet build VolumeChanger.sln -c Release
dotnet run --project Tests -c Release --no-build
./publish.ps1
```

The script writes the release ZIP and SHA-256 checksums to `dist/`. For a second archive with an offline installer, pass `-RuntimeInstaller` and the path to Microsoft's signed `windowsdesktop-runtime-10.x.x-win-x64.exe`.

To exercise the window, hotkey registration and a silent audio session, close VolumeChanger and run `dotnet run --project Tests -c Release --no-build -- --desktop` on a machine with an audio output. These checks use a temporary settings file.

Audio support uses [NAudio](https://github.com/naudio/NAudio). See [third-party notices](THIRD-PARTY-NOTICES.txt).
