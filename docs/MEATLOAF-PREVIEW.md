# Meatloaf preview for X16 For All Time

This experimental Windows installer upgrades the launcher in place. Existing
emulator installations and saved settings are retained. Select Install or
update X16Emu, R49 Win64, and the Meatloaf / SRQ preview overlay to install
the separately verified 0.6.0-preview.2 emulator in a distinct folder by
default. The stable overlay and original firmware remain separate.

- Emu only and normal program launch share the same validated settings.
- The IEC tab enables native Meatloaf on newly configured compatible
  profiles, keeps unavailable fields visible and disabled, and provides a
  full-width URL or ML: short-code field. Device ownership is validated.
- With **Mount only**, the launcher shows the BASIC LOAD command using
  the selected device. **Copy BASIC** copies that command or the explicitly
  selected startup script. Use LIST for a directory or RUN for a program.
  After a directory load, use relative filenames (for example
  `LOAD"NOW.PRG",10`, RUN, then `LOAD"HELLO.PRG",10`). A one-off absolute
  URL or ML: LOAD leaves the mounted directory unchanged; use the command
  channel's CD: command to change the mount.
- For the live X16 Files directory, use the **X16FILES (ML:)** preset
  or the URL `https://x16files.com/ml/`. Commas in absolute URLs are
  preserved. The current `/ml/L,.php` page does not return a valid CBM
  directory stream (the lowercase route emits a PHP warning after the
  directory header). Do not silently rewrite user-supplied URLs.
- Optional IEC network device 16, connected TCP/basic Telnet/UDP and SRQ.
- X16 terminal preset starts bundled PTERM-X16.PRG; it does not discard the
  selected startup directory. It is an X16-native application, not the C64
  PTERM binary.
- Actual ESP32 firmware is not a usable or supported emulator backend.
  The isolated Linux research build has completed a full root directory
  LOAD/LIST and byte-verified PRG LOAD through stock R49 at 8 MHz. A
  private, hash-pinned four-operand R49 IEC-timing copy passes at 2 MHz;
  the research supervisor now selects it automatically, but an
  unmodified 2 MHz ROM still stalls. The new in-process Linux
  architecture has reduced wall time substantially (8 MHz full root
  guest bridge about 23 seconds rather than 139), but is not interactive.
  A live ML:X16DEMO64 listing and PTERM-X16 loopback receive via original
  firmware device 16 have passed, including real SRQ notification in the
  terminal at 8 MHz and calibrated 2 MHz.
  Actual burst serial, continuous reset/persistence, and Windows runtime
  validation remain incomplete. The firmware and 1571 burst controls
  remain unavailable; no ROM is silently retimed by the launcher.
  [Research notes](https://github.com/oodler577/x16-emulator/blob/research/meatloaf-firmware-runtime/docs/MEATLOAF-FIRMWARE.md).

Use with trusted programs. Native Meatloaf read-only protects file and HTTP
writes only, not socket sends. No ROM or original firmware is bundled.

[Emulator preview](https://github.com/oodler577/x16-emulator/releases/tag/serial-network-v0.6.0-preview.2).
