# Vader 5S hardware verification

1. Install the latest Windows x64 release and restart Windows if USBPcap was newly installed.
2. With one Vader 5S connected over USB-C, confirm **direct USB input active** in the mapper.
3. Map **C** to a letter. In Notepad, tap and release C and confirm one letter appears.
4. Wait at least 30 seconds, then repeat. Disconnect and reconnect USB-C, wait for **direct USB input active**, then test the mapping again with no toggle. Recovery may take several seconds if the stream restarts on a retry.

On one local wired Vader 5S (USB VID 37D7, PID 2801), the direct backend produced one letter on each tap, including after 41 seconds idle and after reconnect. The first reconnect attempt timed out and the mapper recovered automatically. Space Station was installed and closed during testing. The direct build contains no Space Station fallback.

For a failure, capture the current controller status and the relevant lines from %LOCALAPPDATA%\FlydigiKeyMapper\direct-usb.txt and vendor-worker-errors.txt. Review logs before sharing device information.
