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
    common, apt, dnf = re.findall(r"```sh\n(.*?)```", setup, re.DOTALL)
    commands = common.replace("https://int19h.github.io/open-aow", server) + (apt if format_name == "deb" else dnf)
    run("sh", "-ec", "sudo() { yes | \"$@\"; }\n" + commands, cwd=work,
        env={**os.environ, "OPENAOW_REPOSITORY_FINGERPRINT": fingerprint, "DEBIAN_FRONTEND": "noninteractive"})


def check_apt(work, outputs, public, fingerprint):
    server = serve(work)
    for version, package in zip(VERSIONS, outputs, strict=True):
        root = work / version
        pool = root / "apt/pool"
        pool.mkdir(parents=True)
        shutil.copyfile(package, pool / package.name)
        apt_index(root / "apt")
        shutil.copyfile(public, root / "openaow.asc")
        client_configuration(root, f"{server}/{version}")
        if version == VERSIONS[0]:
            run_setup(work, f"{server}/{version}", fingerprint, "deb")
        else:
            source = Path("/etc/apt/sources.list.d/openaow.sources")
            source.write_text(source.read_text().replace(f"/{VERSIONS[0]}/", f"/{version}/"), encoding="utf-8")
            run("apt-get", "update")
            run("apt-get", "-y", "install", "--only-upgrade", "openaow")
        require_version(["dpkg-query", "-W", "-f=${Version}", "openaow"], f"{version}-1")


def check_dnf(work, outputs, public, fingerprint):
    index = work / "index"
    payload = work / "payload"
    index.mkdir()
    payload.mkdir()
    index_url = serve(index)
    payload_url = serve(payload)
    for version, package in zip(VERSIONS, outputs, strict=True):
        directory = payload / version
        directory.mkdir()
        shutil.copyfile(package, directory / package.name)
        root = index / version
        rpm_index(root / "rpm", directory, f"{payload_url}/{version}/")
        shutil.copyfile(public, root / "openaow.asc")
        client_configuration(root, f"{index_url}/{version}")
        if version == VERSIONS[0]:
            run_setup(work, f"{index_url}/{version}", fingerprint, "rpm")
        else:
            source = Path("/etc/yum.repos.d/openaow.repo")
            source.write_text(source.read_text().replace(f"/{VERSIONS[0]}/", f"/{version}/"), encoding="utf-8")
            run("dnf", "-y", "--refresh", "upgrade", "openaow")
        require_version(["rpm", "-q", "--qf", "%{VERSION}", "openaow"], version)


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
