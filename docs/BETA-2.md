This Windows x64 prerelease supersedes v0.2.4-beta.1 for Vader 5S USB testing. It combines the crash-isolated USB worker with a direct Microsoft GameInput command path. Setup includes Microsoft's GameInput runtime and USBPcap. It leaves an existing Space Station installation alone.

The mapper tries direct USB first. If GameInput cannot start the extra-button stream, the isolated worker tries the compatible x64 Space Station for Xbox 1.1.8 component if it is already installed. Check the controller status to see which reader is active.

1. Exit the mapper from the system tray. Run the installer and restart Windows if setup indicates a restart is needed. Existing mappings are preserved.
2. Connect a single Vader 5S by USB-C. Map an extra button to a letter, try it in Notepad, and repeat after 30 seconds idle and after reconnecting USB-C.
3. If anything fails, note the controller status and check `%LOCALAPPDATA%\FlydigiKeyMapper\direct-usb.txt`, `vendor-worker-errors.txt`, and `poll-errors.txt` if present.

Windows compilation and automated tests are required before this installer is published. Physical validation of direct USB input is still pending. v0.2.3 remains the stable release, and v0.2.4-beta.1 remains available for rollback.
