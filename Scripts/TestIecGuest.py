"""Exercise the installed Windows emulator with both drive ROMs on a throwaway D64."""
import ctypes
from ctypes import wintypes
import hashlib
import os
from pathlib import Path
import subprocess
import sys
import time
from urllib.request import urlretrieve

VICE_REV = "24875d3bab6a6d610ccc38d82214e2718cd29ede"
ROMS = {
    "1541": ("dos1541-325302-01%2B901229-05.bin",
             "d1d45afb46fd4e2b48d93ca367b889d75654a3b7acf73044e51f6d880c09369e"),
    "1541-II": ("dos1541ii-251968-03.bin",
                "326c289c38753323d7e8167897447cf61ef35189d82eb8d75210ece949adda7c"),
}


def blank_d64():
    sectors = [21] * 17 + [19] * 7 + [18] * 6 + [17] * 5
    image = bytearray(sum(sectors) * 256)
    bam = memoryview(image)[sum(sectors[:17]) * 256:]
    bam[0:4] = bytes((18, 1, 65, 0))
    for track, count in enumerate(sectors, 1):
        free = (1 << count) - 1
        reserved = 3 if track == 18 else 0
        bam[4 * track:4 * track + 4] = bytes((count - reserved.bit_count(),)) + (free ^ reserved).to_bytes(3, "little")
    bam[0x90:0xAB] = b"IEC ACCEPTANCE".ljust(18, b"\xa0") + b"AA\xa02A\xa0\xa0\xa0\xa0"
    bam[256:258] = b"\x00\xff"
    return image


def close_window(pid):
    user = ctypes.windll.user32
    callback_type = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)

    @callback_type
    def close(handle, _):
        owner = wintypes.DWORD()
        user.GetWindowThreadProcessId(handle, ctypes.byref(owner))
        if owner.value == pid and user.IsWindowVisible(handle):
            user.PostMessageW(handle, 0x10, 0, 0)
        return True

    user.EnumWindows(close, 0)


def run(executable, work, args, commands, expected):
    script = work / "check.bas"
    script.write_bytes(commands.encode("ascii"))
    log = work / "guest.log"
    with log.open("wb") as stream:
        child = subprocess.Popen([str(executable), "-rom", str(executable.with_name("rom.bin")),
                                  "-mhz", "2", "-warp", "-echo", "raw", "-sound", "none",
                                  "-bas", str(script), *args], cwd=work, stdout=stream,
                                 stderr=subprocess.STDOUT, env=dict(os.environ, SDL_AUDIODRIVER="dummy"))
    try:
        for _ in range(400):
            if all(value in log.read_bytes() for value in expected):
                close_window(child.pid)
                if child.wait(timeout=10) != 0:
                    raise RuntimeError("Emulator did not close normally.")
                return
            if child.poll() is not None:
                break
            time.sleep(0.1)
        raise RuntimeError("Expected guest output was missing.")
    finally:
        if child.poll() is None:
            child.kill()
            child.wait()
        print(log.read_bytes().decode("ascii", "backslashreplace"), flush=True)


def main():
    executable, base = map(Path, sys.argv[1:])
    warm = "FOR I=1 TO 18000:NEXT\n"
    for model, (filename, checksum) in ROMS.items():
        work = base / model
        work.mkdir()
        rom = work / "drive.rom"
        urlretrieve(f"https://raw.githubusercontent.com/VICE-Team/svn-mirror/{VICE_REV}/vice/data/DRIVES/{filename}", rom)
        if hashlib.sha256(rom.read_bytes()).hexdigest() != checksum:
            raise RuntimeError(f"Unexpected {model} test ROM.")
        original, output = work / "source.d64", work / "copy.d64"
        source = blank_d64()
        original.write_bytes(source)
        drive = ["-iec", "9", model, str(rom)]
        run(executable, work, drive + [str(original), "-iec-writeback", str(output)],
            warm + '10 PRINT"IEC-"+"MARKER"\nSAVE"MARKER",9\nPRINT 7811+2\n', [b" 7813"])
        if not output.exists() or output.read_bytes() == source or original.read_bytes() != source:
            raise RuntimeError(f"{model} writeback did not create a changed copy while preserving the original.")
        run(executable, work, drive + [str(output)],
            warm + 'LOAD"MARKER",9\nRUN\n', [b"IEC-MARKER"])
        print(f"{model}: saved, closed normally, and reloaded the saved BASIC marker.", flush=True)


if __name__ == "__main__":
    main()
