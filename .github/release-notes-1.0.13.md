Install **X16ForAllTime-1.0.13-Setup.exe** on Windows. In **Emulators → Install or update**, select **R49 Win64** and check the extension box for TexElec Serial, Calypso and IEC. The setup program already contains the extension. **Start emulator** boots straight into BASIC.

The **IEC disk drive** tab mounts a standard 35- or 40-track D64 with one emulated 1541 or 1541-II. Supply a compatible 16 KiB drive ROM on first use. For reads and saves, use **2 MHz, device 9** with stock R49. A writable session saves to a separate D64 on normal exit. History can reopen that copy. Older R49 network overlays remain recognized.

Windows automation verified an in-place launcher upgrade, both network backends through the bundled loopback probe, and BASIC save, close, remount and reload at 2 MHz with both drive models. The interactive IEC History walkthrough remains pending. An 8 MHz save could appear successful even when no file was created.

The separately downloadable **R49-IEC-Overlay.zip** is the exact archive included in the installer. It contains the emulator extension and dependencies from [emulator source 1bacc27](https://github.com/oodler577/x16-emulator/tree/1bacc278600440bef77c4624e6dfbb420fdbab8e). The launcher downloads stock R49 separately. **SHA256SUMS.txt** covers both release assets.
