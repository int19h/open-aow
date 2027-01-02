"""Apply an AppImage delta from an HTTP server and compare the downloaded image."""

import argparse
import hashlib
import socket
import subprocess
import time
from pathlib import Path
from urllib.request import urlopen


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").digest()


def check(old, new, destination):
    with socket.socket() as address:
        address.bind(("127.0.0.1", 0))
        port = address.getsockname()[1]
    config = destination.parent / "zsync-nginx.conf"
    config.write_text(f"""worker_processes 1;
pid zsync-nginx.pid;
error_log stderr;
events {{ worker_connections 16; }}
http {{
    access_log off;
    client_body_temp_path zsync-body;
    proxy_temp_path zsync-proxy;
    fastcgi_temp_path zsync-fastcgi;
    uwsgi_temp_path zsync-uwsgi;
    scgi_temp_path zsync-scgi;
    server {{ listen 127.0.0.1:{port}; root "{new.resolve().parent}"; }}
}}
""", encoding="utf-8")
    server = subprocess.Popen(["nginx", "-p", str(destination.resolve().parent), "-c",
                               config.resolve(), "-g", "daemon off; master_process off;"])
    try:
        metadata = f"http://127.0.0.1:{port}/{new.name}.zsync"
        for attempt in range(30):
            try:
                with urlopen(metadata, timeout=2):
                    break
            except OSError:
                if attempt == 29 or server.poll() is not None:
                    raise
                time.sleep(0.1)
        subprocess.run(["zsync", "-i", old, "-o", destination, metadata], check=True)
    finally:
        if server.poll() is None:
            server.terminate()
        server.wait(timeout=10)
    if digest(destination) != digest(new):
        raise ValueError("The updated AppImage differs from the release image.")
    print("AppImage delta matches the new image.", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("old", type=Path)
    parser.add_argument("new", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    check(args.old, args.new, args.output)
