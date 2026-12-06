X16 For All Time 1.0.11 bundles three builds of the same x16net Gopher browser. They share the same navigation, incomplete-response recovery, and Diagnostics report.

- **TexElec native** uses `x16net.bin`. Its kit includes the Prog8 binding and the native serial probes.
- **Calypso native** uses Andrew Gillham’s `libnet.p8` with the stock Calypso release-9 `NET.BIN`. The kit includes the library sources, driver source archive, and licenses.
- **Portable sockets** uses one browser and probe with either card. The kit includes `sockets.bin`, the Prog8 binding, and the two backend drivers.

On **Servers**, select the access method, program, and run target. **Compare cards** runs each probe against the same listener and records separate History entries and run folders. Open the folder from History to find the guest’s `GOPHER.LOG`. SD export offers the appropriate companion files and can write the selected card and LAN fixture address.

The Gopher listener now handles fixture timing on a dedicated thread. On Windows, the portable probe verifies the 40-byte reconnect requests and the delayed 4,867-byte response against the original fixture checksums.

The installer upgrades an existing Windows installation in place. Windows CI exercised the browsers’ short-response recovery and saved reports, the portable probe matrix using emulator overlay 0.3.0, History folder opening, and installed and exported kit files. Physical X16 card validation is pending.

Requires Windows 10 or later and .NET Framework 4.8 or later. Networking programs in the emulator use the R49 Serial/Network overlay. The installer’s SHA-256 checksum is included as a release asset.

[Browser source and provenance](https://github.com/retrodores/x16net/tree/fe4e9e491bdec6149018edcfdc8d649bcc379f1c)
