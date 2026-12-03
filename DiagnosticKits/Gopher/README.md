# Gopher diagnostic kit

These are paired builds of GDIAG, GCOMPARE, GTIMING and GOPHER, with their
matching x16net library and fixture definition. See [run instructions](START-HERE.md).

The Servers tab should load [fixture.json](fixture.json) for these programs.
[source.json](source.json) pins upstream x16net source and file hashes. Update the
PRGs, library, manifest, and reference tools together using the ZIP from
`make gopher-kit` in that source tree. To rebuild the browser refresh from the
pinned base, apply `source_patch` first, then `browser_source_patch` from
`source.json`. The second patch updates only the browser sources. The Perl script in this folder is the
standalone server for the kit.

Use one writable run directory for all the programs and companion files.
A program can then resume its journal after an emulator restart and the
server transcript can be collected with the guest logs.
