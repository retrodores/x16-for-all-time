# Gopher diagnostics for Calypso

In **Servers**, pick **Calypso** and run the **Gopher fixture check** using
X16Emu R49 with overlay 0.3.0. The check uses raw TCP through the Calypso
card. A passing run reports 40 bytes and checksum 52,824 from the guest
and writes FIXTURE.LOG in its run folder.

For a physical X16, start the launcher listener on the PC's LAN IPv4
address. Export this kit and write FIXTURE.CFG using the active endpoint.
Keep CPROBE.PRG, NET.BIN, and FIXTURE.CFG in the same SD directory. From
that directory, enter `LOAD"CPROBE.PRG",8` and then `RUN`. Copy or rename
FIXTURE.LOG before rerunning if you want to keep the next result too.

NET.BIN is the unmodified Calypso driver from
[smrobtzz/x16-esp-fw release 9](https://codeberg.org/smrobtzz/x16-esp-fw/src/tag/9),
distributed under GPL-3.0-only. The archive net-bin-source.tar.gz contains
its corresponding source, build recipe, and license. Run
`make build/net.bin` in the archive's x16 directory with 64tass installed.
The launcher guest probe is built from Scripts/GopherProbe/probe.asm with
`64tass -B -D calypso=1 -o CPROBE.PRG probe.asm`.

## Native browser

Run GOPHER.PRG beside NET.BIN. Enter the fixture hostname or IPv4 address,
its TCP port, and /lab. This is the x16net Gopher browser using Andrew
Gillham’s libnet.p8 bindings and stock Calypso NET.BIN. Use D to view and
save a report in GOPHER.LOG. The upstream Prog8 bindings and license are
included for reference and rebuilding.
