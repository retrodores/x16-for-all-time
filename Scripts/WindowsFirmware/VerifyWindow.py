#!/usr/bin/env python3
"""Run actual installed interactive supervisor, wait for SDL, close cleanly."""
import argparse, ctypes, ctypes.wintypes as w, os, subprocess, time
from pathlib import Path
def windows():
    u=ctypes.windll.user32
    found={}
    callback_type=ctypes.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
    @callback_type
    def cb(hwnd,param):
        if u.IsWindowVisible(hwnd):
            buf=ctypes.create_unicode_buffer(512);u.GetWindowTextW(hwnd,buf,512)
            if buf.value:found[hwnd]=buf.value
        return True
    u.EnumWindows(cb,0);return found
def main():
    p=argparse.ArgumentParser();p.add_argument("runtime",type=Path);p.add_argument("rom",type=Path);p.add_argument("output",type=Path);p.add_argument("--mhz",required=True,choices=["2","8"]);a=p.parse_args()
    r=a.runtime.resolve(); rom=a.rom.resolve();a.output.parent.mkdir(exist_ok=True,parents=True)
    before=set(windows());env=dict(os.environ);env.pop("SDL_VIDEODRIVER",None);env["SDL_AUDIODRIVER"]="dummy"
    cmd=[str(r/"node.exe"),str(r/"firmware_session.mjs"),"--rom",str(rom),"--mhz",a.mhz,"--scale","2","--burst","--network"]
    if a.mhz=="2":cmd.append("--calibrate-2mhz")
    with a.output.open("wb") as log:
        proc=subprocess.Popen(cmd,cwd=r,env=env,stdout=log,stderr=subprocess.STDOUT)
        try:
            hwnd=None
            end=time.monotonic()+150
            while time.monotonic()<end:
                if proc.poll() is not None:raise RuntimeError(f"Firmware supervisor exited {proc.returncode}")
                data=a.output.read_bytes()
                candidates=[h for h,t in windows().items() if h not in before and "X16" in t.upper()]
                if b"FIRMWARE-SESSION-READY" in data and candidates:
                    hwnd=candidates[0];break
                time.sleep(.25)
            if hwnd is None:raise RuntimeError("No visible X16 SDL window after actual firmware boot")
            print("Windows real SDL window:",windows()[hwnd],flush=True)
            ctypes.windll.user32.PostMessageW(hwnd,0x10,0,0) # WM_CLOSE, normal user action
            if proc.wait(45)!=0:raise RuntimeError("Firmware session returned error")
            data=a.output.read_bytes()
            if b"Original firmware Wi-Fi association confirmed" not in data or b"Final heartbeat audit" not in data:raise AssertionError("No verified firmware association/clean audit")
            print(f"Installed interactive actual firmware and network at {a.mhz} MHz: PASS",flush=True)
        finally:
            if proc.poll() is None:
                subprocess.run(["taskkill","/PID",str(proc.pid),"/T","/F"],capture_output=True,check=False)
                proc.wait(10)
if __name__=="__main__":main()
