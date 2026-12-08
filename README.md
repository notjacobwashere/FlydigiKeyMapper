# Flydigi Key Mapper

Map your **Vader 5S** extra buttons to keyboard and numpad keys, including in the background.

## [Download installer for Windows](https://github.com/notjacobwashere/FlydigiKeyMapper/releases/latest)

## Install and map buttons

1. Run the latest **Windows x64 Setup EXE**. It includes .NET and offers the signed USBPcap driver if needed. Flydigi Space Station is optional and the mapper can run without it installed.
2. Restart Windows if setup installs USBPcap. Plug in one Vader 5S by USB-C, close other controller capture tools, then launch Flydigi Key Mapper and approve the administrator prompt.
3. Confirm **direct USB input active**. Click **Listen** next to an extra button and press the keyboard key you want. Focus Notepad to try the mapping, or bind the same key in your game. The mapper retries automatically after a cable reconnect, which can take several seconds.

In **App rules**, choose what happens by default and add exceptions for individual Windows apps. Pick a running app, browse to its executable, or type its executable name. Choose **Pause unless a rule enables** to limit mappings to selected apps. The mapper follows the foreground window.

Use **Settings** to choose an appearance, accent color, startup behavior, tray notifications, and input logging. Use the **Mapper on** button or the tray menu to pause mapping immediately.

Use **Download and install** on the **Updates** page to upgrade automatically. Windows may ask for administrator approval. Setup opens the mapper when finished and upgrades preserve your mappings.

Use the [Flydigi OBS Overlay](https://github.com/notjacobwashere/OBS) to display standard controller input and the Vader 5S extra buttons in OBS Studio. It also supports optional mouse and keyboard handoff with [InputUI For OBS](https://github.com/notjacobwashere/InputUI-For-OBS).

Windows 10/11 x64. Administrator approval is required. The mapper installer is unsigned. Wireless connections and simultaneous extra-button combinations are not supported reliably.

[Report a problem](https://github.com/notjacobwashere/FlydigiKeyMapper/issues) · [Technical details and building](docs/TECHNICAL.md) · [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md)
