# Clean-install hardware validation — v0.2.4-beta.2

Status: installer and input selection verified by source inspection only. Compiled installer execution and physical controller behavior are pending.

## Test environment

Developer's Windows 11 x64 PC: Intel Core i7-13700KF, RTX 4070 Ti SUPER, ASUS Z790 Gaming WiFi 7, 32 GB DDR5. Connect one Vader 5S directly by USB using a data-capable cable. Record Windows build, controller firmware, USB port and beta version.

## 1. Clean environment

- Back up mapper settings (%LOCALAPPDATA%\FlydigiKeyMapper) and controller profiles.
- Exit the mapper using its tray menu, uninstall it and uninstall Space Station through Windows Installed Apps.
- If safe for other applications, uninstall USBPcap separately to test fresh driver installation. Otherwise record that it was already installed.
- Rename the backed-up per-user mapper data directory to isolate settings and logs. Verify no old mapper installation or VendorRuntimeCache remains. Do not manually delete WindowsApps files.
- Restart Windows. Do not remove shared Microsoft GameInput or disable security/driver-signature checks.

## 2. Install

- Download the [beta.2 installer](https://github.com/notjacobwashere/FlydigiKeyMapper/releases/tag/v0.2.4-beta.2); verify the release checksum if provided.
- Run setup, select USBPcap, and record any GameInput or USBPcap errors. Uncheck Launch Flydigi Key Mapper before finishing.
- Restart Windows, verify GameInput and USBPcap are installed, and confirm Space Station remains absent. Connect one wired Vader 5S and launch the mapper with administrator approval.

## 3. Validate direct USB

- Press an extra button and confirm the status shows `Vader 5S • direct USB input active`.
- Assign distinct keys to C, Z, LM, RM, M1 and M2. With mapping enabled and app rules allowing Notepad, test each button independently; verify key release and normal controller input.
- Exercise all buttons for at least 60 seconds, then idle for 60 seconds and resume. Check for crashes, freezes, mapping dropouts and stuck keys.
- Unplug/reconnect, test background mapping, pause/resume, and exit/relaunch the mapper.
- Record the backend, results, timestamps and errors. Issues [#1](https://github.com/notjacobwashere/FlydigiKeyMapper/issues/1) and [#2](https://github.com/notjacobwashere/FlydigiKeyMapper/issues/2) particularly require checking for crashes after three seconds and mapping loss after eight seconds.

## 4. Fallback and results

- Record direct USB results before installing Space Station. If direct USB fails, verify GameInput and USBPcap, then install the official Space Station for Xbox Store app, close it, restart the mapper and repeat the tests.
- Record whether the status shows direct USB or Space Station USB input active. Installing Space Station alone does not prove fallback was exercised.
- Collect direct-usb.txt from %LOCALAPPDATA%\FlydigiKeyMapper if present, and the Device report. Review identifiers before sharing.
- Standalone pass: all six buttons map correctly without Space Station, with no crashes, stuck keys or dropouts in the tests above, and reconnection works. Record fallback separately as pass, fail or not exercised.
- Restore backed-up settings if needed. Keep shared dependencies installed if other applications use them.

No physical test results are claimed until this checklist is actually executed.
