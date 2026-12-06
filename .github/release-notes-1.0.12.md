X16 For All Time 1.0.12 brings the same Gopher diagnostic suites to TexElec and Calypso, through each card’s native driver or the portable sockets driver. Open **Servers** to run a quick probe, transfer diagnostics, the timing matrix, fixture comparison, or the bundled Gopher browser.

- **Compare cards** runs a selected suite on both cards. **Compare native and sockets on this card** runs that suite through both drivers for one card. Each comparison uses one listener, with separate run folders and History entries for each route.
- Results match shared test cases across routes and show the first difference, including bytes received, checksum, terminator, and receive status. TexElec-specific modem tests are reported separately.
- **History** can reopen a run folder or resume a timing run with its original fixture endpoint and journal. **SD export** can prepare both TexElec timing routes together for an 8 MHz hardware comparison.

Windows CI passed all 25 shared cases on each of the four routes with the R49 Serial/Network overlay 0.3.0. That includes 12 timing, 4 fixture comparison, and 9 transfer cases per route. CI also checked in-place upgrade, bundled file hashes, SD exports, History resume, and browser recovery from a short reply. Native TexElec passed all five AT&G comparison cases. Its six additional packet-mode transfer cases failed during modem setup on the emulator overlay. Physical-card validation remains pending.

The full installer upgrades the existing installation in place. Windows 10 or later and .NET Framework 4.8 or later are required. The SHA-256 checksum is attached alongside the installer.

[Matched x16net diagnostic kit source](https://github.com/retrodores/x16net/tree/e6e14baefa3b966bf919d1610cff0fd0a62176cf/diagnostics/gopher)
