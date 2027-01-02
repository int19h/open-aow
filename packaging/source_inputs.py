"""Assemble the single corresponding-source archive for the desktop release."""

import argparse
import hashlib
import json
import re
import shutil
import tarfile
from pathlib import Path
from urllib.parse import urlsplit
from urllib.request import urlopen

import appimage_runtime
from native_music import DEBIAN_GCC_VERSION, PORTS, TRIPLETS, check_baseline, prepare_overlay
from release_version import ROOT, version_from


GCC_SOURCES = {
    "gcc-10_10.2.1.orig.tar.xz":
        "ea3c05faa381486e6b859c047dc14977418bf1ccda4567064e016493fd6fffec",
    f"gcc-10_{DEBIAN_GCC_VERSION}.debian.tar.xz":
        "a95d6b9da2be83f9751850b002021281411ff1003d9feb77298b131da47820b3",
    f"gcc-10_{DEBIAN_GCC_VERSION}.dsc":
        "24024c1e225ca968f37ce39047ff5f1058219976db9e88a807173c2f07fa6029",
}


def fetch(root, name, url, provenance, *, digest_type="sha256", expected=None):
    path = root / name
    path.parent.mkdir(parents=True, exist_ok=True)
    print(f"Collecting {name}", flush=True)
    with urlopen(url, timeout=180) as response, path.open("xb") as output:
        shutil.copyfileobj(response, output)
    with path.open("rb") as stream:
        digest = hashlib.file_digest(stream, digest_type).hexdigest()
    if expected is not None and digest != expected:
        raise ValueError(f"{name} from {url} has an unexpected {digest_type} digest.")
    provenance.append(f"{name}\n  {url}\n  {digest_type}: {digest}")


def port_source(port):
    text = (port / "portfile.cmake").read_text(encoding="utf-8")
    call = re.search(r"(?m)^vcpkg_from_github\(\s*([^)]*)\)", text)
    fields = dict(re.findall(r"(?m)^\s*(REPO|REF|SHA512)\s+(\"[^\"]+\"|[^\s]+)", call[1])) if call else {}
    if set(fields) != {"REPO", "REF", "SHA512"} or not re.fullmatch("[0-9a-f]{128}", fields["SHA512"]):
        raise ValueError(f"{port.name}: missing pinned vcpkg source URL or SHA512.")
    version = json.loads((port / "vcpkg.json").read_text(encoding="utf-8"))["version"]
    revision = fields["REF"].strip('"').replace("${VERSION}", version)
    return f"{fields['REPO']}/archive/{revision}.tar.gz", fields["SHA512"]


def managed_sources(manifests):
    sources = set()
    for rid in TRIPLETS:
        files = list(manifests.rglob(f"source-revisions-{rid}.json"))
        if len(files) != 1:
            raise ValueError(f"Expected one source manifest for {rid}, found {len(files)}.")
        path = files[0]
        for url, revision in json.loads(path.read_text(encoding="utf-8")):
            repo = urlsplit(url.removesuffix(".git"))
            if (repo.scheme != "https" or repo.netloc != "github.com"
                    or not re.fullmatch(r"/[\w.-]+/[\w.-]+", repo.path)
                    or not re.fullmatch("[0-9a-f]{40}", revision)):
                raise ValueError(f"Unsupported source for {rid}: {url} at {revision}.")
            sources.add((repo.path, revision))
    return sorted(sources)


def assemble(vcpkg, manifests, work, output):
    baseline = check_baseline(vcpkg)
    version = version_from(ROOT / "Directory.Build.props")
    name = f"OpenAoW-{version}-third-party-sources"
    root = work / name
    root.mkdir(parents=True)
    output.mkdir(parents=True, exist_ok=True)
    provenance = []
    for port in PORTS:
        path, digest = port_source(vcpkg / "ports" / port)
        fetch(root, f"music/{port}/{path.split('/')[-1]}", f"https://github.com/{path}",
              provenance, digest_type="sha512", expected=digest)
    for port in (*PORTS, "vcpkg-cmake", "vcpkg-cmake-config"):
        shutil.copytree(vcpkg / "ports" / port, root / "vcpkg/ports" / port)
    prepare_overlay(vcpkg, root / "overlay")
    (root / "packaging").mkdir()
    for path in ("vcpkg.json", "packaging/native_music.py", "packaging/release_version.py"):
        shutil.copyfile(ROOT / path, root / path)
    for filename, expected in GCC_SOURCES.items():
        fetch(root, f"music/debian-gcc/{filename}", f"https://deb.debian.org/debian/pool/main/g/gcc-10/{filename}",
              provenance, expected=expected)
    for name_in_archive, url in appimage_runtime.SOURCES.items():
        fetch(root, f"appimage/{name_in_archive}", url, provenance,
              expected=appimage_runtime.SOURCE_SHA256.get(name_in_archive))
    for repo, revision in managed_sources(manifests):
        fetch(root, f"nuget{repo}/{revision}.tar.gz", f"https://codeload.github.com{repo}/tar.gz/{revision}",
              provenance)
    (root / "SOURCES.txt").write_text(
        f"vcpkg baseline: https://github.com/microsoft/vcpkg/tree/{baseline}\n"
        "To recreate the codec-free build, bootstrap that vcpkg checkout and run\n"
        "  python3 -B packaging/native_music.py /path/to/vcpkg linux-x64 ./music-build\n"
        f"The Linux music library links the static GCC libraries from Debian gcc-10 {DEBIAN_GCC_VERSION}.\n"
        "Use the AppImage runtime source's src/runtime/Makefile and scripts/common/install-dependencies.sh "
        "to rebuild the runtime, including its libfuse patch. The Alpine aports snapshot contains "
        "the build recipes and patches for the Alpine dependencies. Pass the rebuilt runtime to "
        "appimagetool --runtime-file to assemble a new AppImage.\n\n"
        + "\n\n".join(provenance) + "\n", encoding="utf-8", newline="\n")
    with tarfile.open(output / f"{name}.tar.gz", "x:gz", compresslevel=1) as archive:
        archive.add(root, arcname=name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for argument in ("vcpkg", "manifests", "work", "output"):
        parser.add_argument(argument, type=Path)
    args = parser.parse_args()
    assemble(args.vcpkg, args.manifests, args.work, args.output)
