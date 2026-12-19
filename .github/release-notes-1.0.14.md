X16 For All Time 1.0.14 is the networking-only successor to 1.0.12; it does not include the experimental IEC functionality from 1.0.13.

From **Emulators → Install or update**, select R49 Win64 and the Serial/Network overlay option to install overlay 0.4.0. Existing registered managed overlays can be upgraded in place with Overwrite existing installation. Older recognized serial/network overlays still work.

Thanks to Andrew Gillham for the updated ZiModem command-mode networking (up to eight connections, ATT payload collection and packet reception) and Calypso refused-connection and POSIX SIGPIPE fixes. Existing ATD stream mode and the bundled x16net Gopher diagnostics remain supported.

The Windows installer upgrades the launcher in place. Publication is gated on Windows installation, network overlay detection, Gopher diagnostic parity, History, and SD export checks. Hardware validation remains pending.

[Overlay 0.4.0 release](https://github.com/oodler577/x16-emulator/releases/tag/serial-network-v0.4.0)
