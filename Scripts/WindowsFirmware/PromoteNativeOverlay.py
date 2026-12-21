"""Promote the exact verified Windows native executable/DLLs, changing only release metadata."""
import hashlib
import sys
import zipfile
from pathlib import Path
source, destination, notes = map(Path, sys.argv[1:])
archive_hash = '95c95f6e359c4e49f9e0cfa89180d050c1c2b97e77bcd353abe65d42aa520992'
exe_hash = 'c295c2ef6d5e075d41acd26709677b058ff2e5a45de1fce26a0ed791e8a069b7'
if hashlib.sha256(source.read_bytes()).hexdigest() != archive_hash:
    raise SystemExit('Verified preview archive digest mismatch')
destination.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(source) as old, zipfile.ZipFile(destination, 'w') as new:
    if hashlib.sha256(old.read('x16emu.exe')).hexdigest() != exe_hash:
        raise SystemExit('Verified preview executable digest mismatch')
    for member in old.infolist():
        if member.filename not in ('BUILD-PROVENANCE.txt', 'RELEASE-NOTES.md'):
            new.writestr(member, old.read(member))
    new.writestr('BUILD-PROVENANCE.txt',
        'Native R49 Serial/Network overlay 0.6.0\n'
        'Stable source tag: serial-network-v0.6.0 (11da01fe974136a4ad5bf8cc9f5dd3817556d94a)\n'
        'Native executable and runtime files byte-identical to the verified 0.6.0-preview.3 package.\n'
        'Build source 26dcefbb81bafe600631a3296dc80dba133bd9c4; only release notes changed in stable source.\n'
        'Windows validation: https://github.com/retrodores/x16-for-all-time/actions/runs/50597709143\n'
        f'Original zip SHA256 {archive_hash}\nExecutable SHA256 {exe_hash}\n')
    new.writestr('RELEASE-NOTES.md', notes.read_bytes())
with zipfile.ZipFile(source) as old, zipfile.ZipFile(destination) as new:
    for name in old.namelist():
        if name not in ('BUILD-PROVENANCE.txt','RELEASE-NOTES.md'):
            if old.read(name) != new.read(name):
                raise SystemExit(f'Unexpected payload change: {name}')
print('Promoted verified native overlay; all executable and dependency bytes unchanged')
