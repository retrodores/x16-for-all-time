"""Reproduce the user's exact public short-code and HTTP LOAD commands
against the published native overlay, outside any MSYS2 environment. Do not RUN."""
from pathlib import Path
import hashlib, io, os, subprocess, tempfile, time, urllib.request, zipfile
def fetch(url,sha):
    data=urllib.request.urlopen(url,timeout=45).read()
    assert hashlib.sha256(data).hexdigest()==sha
    return zipfile.ZipFile(io.BytesIO(data))
out=Path("native-live-evidence").resolve()
out.mkdir()
with tempfile.TemporaryDirectory(prefix="native-live-") as td:
    root=Path(td)
    exe=root/"overlay"/"x16emu.exe"
    fetch("https://github.com/oodler577/x16-emulator/releases/download/serial-network-v0.6.0-preview.2/x16emu-serial-network-windows-x86_64.zip","c751331d9c46f6f04e60ac3f87d586d2dfdf8c727662301935817ae28bc6a633").extractall(exe.parent)
    assert hashlib.sha256(exe.read_bytes()).hexdigest()=="0ee01a894382195c867e5d1b1c6e6943405d06aa43987f81e02002a31ec55087"
    rom=root/"rom.bin"
    rom.write_bytes(fetch("https://github.com/X16Community/x16-emulator/releases/download/r49/x16emu_linux-x86_64-r49.zip","efb2d4ad36ae4244370004891aa67bdf85d2ec01b42b7f12f97b48b62aff009d").read("rom.bin"))
    env=dict(os.environ,SDL_VIDEODRIVER="dummy",SDL_AUDIODRIVER="dummy")
    for name in ("X16EMU_MEATLOAF_RESOLVER","CURL_CA_BUNDLE","SSL_CERT_FILE","SSL_CERT_DIR","X16_SERIAL_CA_FILE"):
        env.pop(name,None)
    env["PATH"]=str(Path(os.environ["SystemRoot"])/"System32")+os.pathsep+os.environ["SystemRoot"]
    failures=[]
    for mhz in (2,8):
        for name,url in (("http","HTTP://X16FILES.COM/ML/RNBWTEXT.PRG"),("https","HTTPS://X16FILES.COM/ML/RNBWTEXT.PRG"),("ml","ML:X16RAINBOWTEXT")):
            d=root/f"run-{mhz}-{name}";d.mkdir()
            script=d/"test.bas";script.write_bytes(f'LOAD"{url}",10\nPRINT"TEST-";"DONE"\n'.encode())
            log=out/f"{mhz}-{name}.log"
            with log.open("wb") as f:
                p=subprocess.Popen([str(exe),"-rom",str(rom),"-mhz",str(mhz),"-warp","-echo","raw","-sound","none","-bas",str(script),"-meatloaf"],cwd=d,env=env,stdout=f,stderr=subprocess.STDOUT)
                try:
                    until=time.monotonic()+35
                    while p.poll() is None and time.monotonic()<until and b"TEST-DONE" not in log.read_bytes():
                        time.sleep(.05)
                finally:
                    if p.poll() is None:p.kill()
                    p.wait()
            s=log.read_bytes()
            passed=b"LOADING FROM" in s and b"TEST-DONE" in s and b"ERROR" not in s
            print(mhz,name,"PASS" if passed else "FAIL",s[-600:].decode("ascii","replace").replace("\r","\n"))
            if not passed:failures.append((mhz,name))
    if failures:raise SystemExit(f"Failures: {failures}")
