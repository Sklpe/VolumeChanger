# Updates

VolumeChanger 3.5.0 and later check GitHub at startup and every six hours. Both apps use the same release. Click **Update** in the mixer or press **U** in the console. If you assigned U to a shortcut, press Esc first. The app downloads the small ZIP, checks its SHA-256 against the GitHub release metadata and verifies both executable versions. It replaces only the installed EXEs, restarts the same app and removes the backups after the handoff. Settings stay in your Windows profile.

For 3.4.1 and earlier, close the app and extract the [latest release](https://github.com/Sklpe/VolumeChanger/releases/latest) manually. Do the same if you renamed the EXEs or installed them in a read-only folder.

## Publishing a release

1. Set the three-part version in `Directory.Build.props` and run `./publish.ps1`.
2. Publish the stable GitHub release as `vX.Y.Z` and mark it latest. Attach `VolumeChanger-X.Y.Z-win-x64.zip` and the checksum file. The updater skips the larger archive with the runtime installer.
3. Leave [update-policy.json](../update-policy.json) unchanged for optional updates. To require a published version, set `minimumVersion` on `main` to its version without the v, for example `"3.5.1"` after releasing 3.5.1. Set it back to `"0.0.0"` to withdraw the requirement.

Only clients below the confirmed minimum pause their shortcuts and mixer controls. An unavailable or malformed release cannot introduce a new restriction. Clients remember an existing restriction offline, retry every ten minutes and unlock when updated or when a lower minimum is confirmed. Older builds without the updater cannot enforce a minimum.
