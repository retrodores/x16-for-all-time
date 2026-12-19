# Run emu and Meatloaf URL startup

- **Run emu…**, next to **Run once…**, boots the selected emulator with a named profile or customized System, Network and IEC options. No startup program is required.
- Remembers its own emulator, settings, working folder and Meatloaf startup action across restarts and updates. Does not change Run once or Favorites settings. Default session folder is Runs/Emulator sessions.
- Under IEC, choose **Mount only**, **Load and run**, or **List directory** for an initial Meatloaf HTTP(S) URL. The launcher passes the exact URL to the native Meatloaf device and generates an ASCII BASIC bootstrap with the selected device ID. Default Mount only adds no startup script.
- History records standalone launches and can replay them using recorded settings and the original working folder, without a PRG.
- Includes the verified R49 serial/network + IEC overlay 0.5.0; no emulator binary change.

The installer is gated on the Windows in-place upgrade, Run emu and loopback URL guest checks, Gopher regressions, and checksum verification.
