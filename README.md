# Flydigi Key Mapper

Map your **Vader 5S** extra buttons to keyboard and numpad keys, including in the background.

## [Download installer for Windows](https://github.com/notjacobwashere/FlydigiKeyMapper/releases/latest)

## [Experimental v0.2.4-beta.2](https://github.com/notjacobwashere/FlydigiKeyMapper/releases/tag/v0.2.4-beta.2)

1. Download and run the beta Setup EXE. Setup includes .NET, Microsoft GameInput and USBPcap. Space Station is not required to install this beta.
2. Restart Windows if USBPcap was newly installed or GameInput requires a restart. Connect one Vader 5S by USB and close other controller capture tools.
3. Click **Listen** beside a button and press the keyboard key you want. Bind that key in your game.

The beta attempts direct USB first, with an installed Space Station component as a fallback for qualifying failures. Standalone controller operation is experimental and pending physical hardware validation. USBPcap remains required. See [clean-install hardware testing](docs/HARDWARE-TESTING.md).

## Stable release instructions

Earlier stable releases may still require Flydigi Space Station.

1. Download and run the **Setup EXE**. Setup includes .NET and the USBPcap driver, and gets the required Flydigi app from Microsoft Store if missing. Store approval or sign-in may be needed.
2. Restart Windows if setup installs the USB driver. Connect one Vader 5S by USB and close Flydigi's app.
3. Click **Listen** beside a button and press the keyboard key you want. Bind that key in your game.

In **App rules**, choose what happens by default and add exceptions for individual Windows apps. Pick a running app, browse to its executable, or type its executable name. Choose **Pause unless a rule enables** to limit mappings to selected apps. The mapper follows the foreground window.

Use **Settings** to choose an appearance, accent color, startup behavior, tray notifications, and input logging. Use the **Mapper on** button or the tray menu to pause mapping immediately.

Use **Download and install** on the **Updates** page to upgrade automatically. Windows may ask for administrator approval. Setup opens the mapper when finished and upgrades preserve your mappings.

Windows 10/11 x64. Administrator approval is required. The mapper installer is unsigned. Wireless connections and simultaneous extra-button combinations are not supported reliably.

[Report a problem](https://github.com/notjacobwashere/FlydigiKeyMapper/issues) · [Technical details and building](docs/TECHNICAL.md) · [License](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md)
