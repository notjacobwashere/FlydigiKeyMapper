This experimental Windows x64 installer upgrades the installed mapper and preserves its existing settings. It uses Microsoft GameInput to send the Vader 5S stream commands and USBPcap to read the reports. It does not install or load Flydigi Space Station. The Microsoft GameInput redistributable and USBPcap are included.

1. Exit the mapper from the system tray and run the installer. Restart Windows if prompted. Leave the controller firmware and Xbox driver as they are.
2. Connect one Vader 5S by USB-C. With Space Station absent or closed, map an extra button to a letter and try it in Notepad with App Rules allowing output. Repeat after 30 seconds idle and after unplugging and reconnecting.
3. If mapping fails, share the mapper’s controller status and any relevant lines from `%LOCALAPPDATA%\FlydigiKeyMapper\direct-usb.txt`. For worker crashes, check `vendor-worker-errors.txt` in the same directory. Reinstall v0.2.3 or v0.2.4-beta.1 to roll back.

The Windows build and automated tests do not exercise the physical controller or prove that GameInput exposes this vendor message on the target PC. The test build reports the failing operation and HRESULT if Windows rejects it.
