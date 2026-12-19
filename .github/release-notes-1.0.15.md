X16 For All Time 1.0.15 installs and verifies the official R49 overlay 0.5.0,
retaining the 0.4.0 serial and Calypso networking updates.

- Three launch settings tabs: System, Network and IEC.
- Optional serial-card hexadecimal I/O address and port B TCP or host
  COM-device settings; independent Calypso selection.
- Experimental 1541/1541-II and native Meatloaf IEC controls, configurable
  device IDs, local root and HTTP(S) URL, read-only mode, trace CSV and
  separate 2 MHz D64 writeback. Conflicts are caught before launch.
- PETSGI conference, Santa and Guestbook endpoint presets; use the BASIC
  bootstraps from the [connection guide](http://89.40.31.51/x16/meatloaf/).
- Native Meatloaf is a firmware-compatibility implementation, not actual
  ESP32 firmware execution. Physical hardware remains unverified. The
  1541 must have a locally supplied DOS ROM and D64 image.

Existing profiles and old recognized overlays remain supported. From
**Emulators → Install or update**, choose R49 Win64 and the overlay option.
Overwrite an existing managed installation to preserve the registration.
See [overlay 0.5.0](https://github.com/oodler577/x16-emulator/releases/tag/serial-network-v0.5.0)
and [IEC details](https://github.com/oodler577/x16-emulator/blob/serial-network/IEC.md).

The installer is gated on Windows upgrade, overlay checksum, network
and diagnostic tests.
