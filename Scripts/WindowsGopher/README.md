# Windows Gopher smoke fixtures

`ReceiveTrace.prg` is the x16net portable socket probe with guest receive
status, elapsed jiffy counts and close status added to GOPHER.LOG. It is
used by the Windows acceptance workflow. The installer ships the
original SPROBE.PRG from the kit manifest.

Build with x16net at fe4e9e491bdec6149018edcfdc8d649bcc379f1c.
Apply receive-trace.patch at the repository root and run Prog8 14.0-BETA3
with 64tass 1.59.3120 available.

    prog8c -target cx16 -out build -srcdirs prog8 examples/socket_probe.p8

The result is build/socket_probe.prg. SHA-256
b9b5ad0bcd84c1a1f89a9065e61db83558ea1ff858977117aef6e84184c522bc.
