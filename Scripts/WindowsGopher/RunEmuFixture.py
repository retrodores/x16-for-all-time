"""Case-sensitive loopback HTTP fixture for the launcher startup regression."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import struct
import sys

root = Path(sys.argv[1])
text = b"RUN-EMU-URL-PASS"
line = bytes((0x99, 34)) + text + bytes((34, 0))
prg = struct.pack("<HHH", 0x0801, 0x0805 + len(line), 10) + line + b"\0\0"


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        with (root / "requests.log").open("a", encoding="ascii") as f:
            f.write(self.path + "\n")
        if self.path != "/Mixed/Hello.PRG?Id=CaseSensitive":
            self.send_error(404)
            return
        self.send_response(200)
        self.send_header("Content-Length", str(len(prg)))
        self.end_headers()
        self.wfile.write(prg)


server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
(root / "port.txt").write_text(str(server.server_port), encoding="ascii")
server.serve_forever()
