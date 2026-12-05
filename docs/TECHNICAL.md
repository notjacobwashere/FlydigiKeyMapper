# Flydigi Key Mapper

Map the **Flydigi Vader 5S** extra buttons **C, Z, LM, RM, M1 and M2** to keyboard or numpad keys, including while a game is focused. Normal controller mappings are left alone.

[Download the Windows installer](https://github.com/notjacobwashere/FlydigiKeyMapper/releases/latest) · [Report a problem](https://github.com/notjacobwashere/FlydigiKeyMapper/issues)

## Install

1. Run the [latest Windows x64 installer](https://github.com/notjacobwashere/FlydigiKeyMapper/releases/latest). It includes .NET and offers the signed USBPcap 1.5.4.0 filter when missing.
2. Restart Windows after a new USBPcap installation. Setup leaves the restart to you.
3. Connect one Vader 5S over USB-C and close any other mapper or capture tool using its USBPcap channel. Open Flydigi Key Mapper from Start and approve the administrator prompt.
4. Confirm **direct USB input active**. The mapper works without the Flydigi Space Station app or its component.

The app and installer are currently unsigned; their publisher is not verified by Windows.  USBPcap's original installer and driver retain their own signatures. Never disable Windows security or driver-signature checks to use this app.

## Map buttons

* Click **Listen** beside a row and press the keyboard/numpad key to assign, or use its dropdown. Listening captures one key; Cancel, switching away, or waiting 15 seconds stops listening.
* Buttons light green while detected. Select **Unassigned** to disable a mapping. New installations start with every key unassigned.
* Bind the selected keyboard keys in GTA or another game. Use **App rules** to allow mapping in your preferred apps. Allow Notepad for a mapping test.
* Enable **Start with Windows (in tray)** if wanted. It creates an elevated scheduled task for your account at sign-in. Closing the window leaves it running; use the tray menu's **Exit** to stop it.

Mappings are stored in `%LOCALAPPDATA%\FlydigiKeyMapper\settings.json`, separately from installation files, so upgrades preserve them. A portable build can migrate an adjacent `settings.json` on first launch. Uninstall keeps per-user mappings and the shared USBPcap driver; remove USBPcap separately through Windows Installed Apps if it is no longer needed.

## USB auto-detection

No channel or USB address is hardcoded. On connection and after a stream timeout, the app enumerates USBPcap channels and queries their USB hub trees for **VID `37D7`, PID `2801`**. It uses the device's actual USB address, including through external hubs, without relying on translated device names or confusing another Xbox controller with the Flydigi.

Only the matched physical controller is captured. Capture bytes are decoded in memory; the app does not save USB captures or capture keyboard USB devices. A stale stream releases mapped keys and triggers discovery again.

The isolated input worker uses the Windows Gaming Input custom GIP provider for the stream-start and heartbeat messages. USBPcap reads the resulting extra-button reports. This path uses the standard Windows Xbox controller driver. After a cable reconnect, the worker rediscovers the controller and may need a retry before input resumes.

## Updates

Open the **Updates** tab and select **Check for updates**, then **Download and install**. The mapper downloads the latest stable EXE directly, checks its byte count and GitHub-provided SHA-256 digest, and starts setup. It exits cleanly to release keys, capture and file handles; setup waits for that process to exit before replacing files. Setup preserves mappings and relaunches the mapper. Windows may request administrator approval. Failed verification or a cancelled approval leaves the current app running. Releases without a SHA-256 digest cannot install automatically. Version 0.1.2 introduces this flow; earlier installed versions need one manual upgrade.
## Compatibility and limits

* Windows x64, Vader 5S USB mode, one matching controller at a time. Other Flydigi models, wireless/Bluetooth connections and multiple Vader 5S controllers are not supported by this release.
* The observed firmware stream reports one active button identity. Simultaneous extra-button combinations are not guaranteed.
* USBPcap adds a system USB filter and needs a restart. It has been exercised on the developer's Windows Insider PC; broad compatibility across PCs is not established. This is an early community release.
* The original experimental private-driver reader was withdrawn after a watchdog crash. It is not included in this repository or installer.
* A game's support for mixed controller and simulated keyboard input can vary. Anti-cheat compatibility is not established.

If discovery fails, close competing mapper/capture processes, confirm USBPcap is installed, restart after installing it, and check the wired connection. Direct USB diagnostics are written to `%LOCALAPPDATA%\FlydigiKeyMapper\direct-usb.txt` when errors occur. The **Device report** button creates a local report; review it before sharing because it can contain device identifiers.

## Build and release

Requires Windows x64, **.NET 10 SDK**, Visual Studio C++ tools with a Windows SDK, **NSIS 3.x** and **7-Zip**. Proprietary Flydigi files are not needed to compile.

```powershell
./scripts/build.ps1 -Makensis 'C:\Program Files (x86)\NSIS\makensis.exe'
```

The script runs offline parser/updater tests, publishes a self-contained runtime, compiles the minimal native bridge, validates pinned dependency hashes and the USBPcap installer signature, includes matching USBPcap source/licenses, and creates the installer and checksums in `artifacts/`. It generates an exact uninstall file manifest instead of recursively deleting the install directory.

The GitHub workflow builds pull requests and `main`, and publishes an installer when a matching `v*` tag is pushed. Change the project version before tagging. A signing certificate is not configured; do not claim a signed app release until one is configured and verified.

## License

Our code is [MIT licensed](../LICENSE). [Third-party notices](../THIRD-PARTY-NOTICES.md) cover USBPcap, the Microsoft runtime files. Each installer includes USBPcap's complete matching source archive and license texts.
