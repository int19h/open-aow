"""Exercise updates against two signed snapshots in a disposable distro container."""

import argparse
import ctypes
import functools
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from repository import apt_index, client_configuration, public_key, rpm_index, run
from release_version import ROOT


VERSIONS = ("0.0.1", "0.0.2")


def serve(path):
    handler = functools.partial(SimpleHTTPRequestHandler, directory=path)
    server = ThreadingHTTPServer(("127.0.0.1", 0), handler)
    Thread(target=server.serve_forever, daemon=True).start()
    return f"http://127.0.0.1:{server.server_port}"


def require_version(query, version):
    output = subprocess.check_output(query, text=True).strip()
    if output != version:
        raise RuntimeError(f"Expected {version}, installed {output}.")
    print(f"Installed version {output}", flush=True)


def run_setup(work, server, fingerprint, format_name):
    text = (ROOT / "docs/specs/packaging.md").read_text(encoding="utf-8")
    setup = text.split("### Player setup", 1)[1].split("### Maintainer setup", 1)[0]
    commands = re.findall(r"```sh\n(.*?)```", setup, re.DOTALL)[0]
    sudo = 'sudo() { case "$1" in apt-get|dnf) tool=$1; shift; "$tool" -y "$@";; *) "$@";; esac; }\n'
    script = work / "setup.sh"
    script.write_text(commands.replace("https://int19h.github.io/open-aow", server)
                      .replace("sh -eu <<'OPENAOW_SETUP'\n", "sh -eu <<'OPENAOW_SETUP'\n" + sudo), encoding="utf-8")
    manager = "apt" if format_name == "deb" else "dnf"
    answer = " ".join(fingerprint[i:i+4] for i in range(0, len(fingerprint), 4)) if manager == "apt" else fingerprint
    run("script", "-qec", "sh setup.sh", "/dev/null", cwd=work, text=True,
        input=f"{manager}\n{answer}\n", env={**os.environ, "DEBIAN_FRONTEND": "noninteractive"})


def publish_snapshot(work, root):
    # Keep the requested URL and source file fixed as the server replaces its site.
    new = work / "incoming"
    new.symlink_to(root, target_is_directory=True)
    new.replace(work / "live")


def check_apt(work, outputs, public, fingerprint):
    server = serve(work) + "/live"
    for version, package in zip(VERSIONS, outputs, strict=True):
        root = work / version
        pool = root / "apt/pool"
        pool.mkdir(parents=True)
        shutil.copyfile(package, pool / package.name)
        apt_index(root / "apt")
        shutil.copyfile(public, root / "openaow.asc")
        client_configuration(root, server)
        publish_snapshot(work, root)
        if version == VERSIONS[0]:
            run_setup(work, server, fingerprint, "deb")
            time.sleep(1.1)
        else:
            run("apt-get", "update")
            run("apt-get", "-y", "install", "--only-upgrade", "openaow")
        require_version(["dpkg-query", "-W", "-f=${Version}", "openaow"], f"{version}-1")
    time.sleep(1.1)
    empty = work / "withdrawn"
    (empty / "apt/pool").mkdir(parents=True)
    apt_index(empty / "apt")
    publish_snapshot(work, empty)
    run("apt-get", "update", "--error-on=any")
    require_version(["dpkg-query", "-W", "-f=${Version}", "openaow"], f"{VERSIONS[-1]}-1")
    print("APT refreshed signed empty indexes at the same URL.", flush=True)


def check_dnf(work, outputs, public, fingerprint):
    index = work / "index"
    payload = work / "payload"
    index.mkdir()
    payload.mkdir()
    index_url = serve(index) + "/live"
    payload_url = serve(payload)
    for version, package in zip(VERSIONS, outputs, strict=True):
        directory = payload / version
        directory.mkdir()
        shutil.copyfile(package, directory / package.name)
        root = index / version
        rpm_index(root / "rpm", directory, f"{payload_url}/{version}/")
        shutil.copyfile(public, root / "openaow.asc")
        client_configuration(root, index_url)
        publish_snapshot(index, root)
        if version == VERSIONS[0]:
            run_setup(work, index_url, fingerprint, "rpm")
        else:
            run("dnf", "-y", "--refresh", "upgrade", "openaow")
        require_version(["rpm", "-q", "--qf", "%{VERSION}", "openaow"], version)
    empty = index / "withdrawn"
    (payload / "withdrawn").mkdir()
    rpm_index(empty / "rpm", payload / "withdrawn", None)
    publish_snapshot(index, empty)
    run("dnf", "-y", "--refresh", "makecache")
    require_version(["rpm", "-q", "--qf", "%{VERSION}", "openaow"], VERSIONS[-1])
    print("DNF refreshed signed empty indexes at the same URL.", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("format", choices=("deb", "rpm"))
    parser.add_argument("publish", type=Path)
    parser.add_argument("notices", type=Path)
    parser.add_argument("--arch", choices=("x64", "arm64"), default="x64")
    args = parser.parse_args()
    work = Path(tempfile.mkdtemp(prefix="openaow-repository-"))
    work.chmod(0o755)
    home = work / "gnupg"
    home.mkdir(mode=0o700)
    os.environ["GNUPGHOME"] = str(home)
    run("gpg", "--batch", "--pinentry-mode", "loopback", "--passphrase", "",
        "--quick-generate-key", "OpenAoW disposable repository probe", "ed25519", "sign", "1d")
    public = work / "public.asc"
    public_key(public)
    key_records = subprocess.check_output(["gpg", "--batch", "--with-colons", "--fingerprint"], text=True)
    fingerprint = next(line.split(":")[9] for line in key_records.splitlines() if line.startswith("fpr:"))
    outputs = []
    for version in VERSIONS:
        target = work / f"build-{version}"
        run(sys.executable, "-B", ROOT / "packaging/package-linux.py", args.format, "--arch", args.arch,
            "--version", version, "--publish", args.publish, "--notices", args.notices, "--out", target)
        outputs.append(next(target.rglob(f"*.{args.format}")))
    check = check_apt if args.format == "deb" else check_dnf
    check(work, outputs, public, fingerprint)
    music = ctypes.CDLL("libopenmpt.so.0")
    getattr(music, "openmpt_module_create_from_memory2")
    run("OpenAoW", "--verify-sdl", "--mute", "--out", work,
        env={**os.environ, "SDL_VIDEODRIVER": "dummy", "SDL_AUDIODRIVER": "dummy",
             "SDL_RENDER_DRIVER": "software"})
    print(f"{args.format} signed install and upgrade passed.", flush=True)


if __name__ == "__main__":
    main()
