"""Archive the source needed to rebuild the AppImage runtime with libfuse."""

import argparse
import hashlib
import shutil
import tarfile
from pathlib import Path
from urllib.request import urlopen

import appimage_runtime
from release_version import ROOT, version_from


def assemble(work, output):
    version = version_from(ROOT / "Directory.Build.props")
    name = f"OpenAoW-{version}-third-party-sources"
    root = work / name
    root.mkdir(parents=True)
    output.mkdir(parents=True, exist_ok=True)
    provenance = []
    runtime = f"type2-runtime-{appimage_runtime.REVISION}.tar.gz"
    for filename, license_name, reason, url, expected in (
        ("fuse-3.15.0.tar.xz", "LGPL-2.1", "Source for the statically linked libfuse.",
         "https://github.com/libfuse/libfuse/releases/download/fuse-3.15.0/fuse-3.15.0.tar.xz",
         "70589cfd5e1cff7ccd6ac91c86c01be340b227285c5e200baa284e401eea2ca0"),
        (runtime, "MIT", "Complete runtime source, build scripts and libfuse patch for relinking.",
         f"{appimage_runtime.REPOSITORY}/archive/{appimage_runtime.REVISION}.tar.gz", None),
    ):
        print(f"Collecting {filename}", flush=True)
        path = root / filename
        with urlopen(url, timeout=180) as response, path.open("xb") as target:
            shutil.copyfileobj(response, target)
        with path.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        if expected and expected != digest:
            raise ValueError(f"{filename} has an unexpected SHA-256.")
        provenance.append(f"{filename} | {license_name} | {reason}\n  {url}\n  SHA-256 {digest}")

    (root / "SOURCES.txt").write_text(
        "\n\n".join(provenance)
        + "\n\nSOURCES.txt | GPL-3.0-only | Build and relinking instructions from OpenAoW.\n"
        "The matching OpenAoW tag supplies the GPL-3.0-only game source and packaging scripts.\n"
        "Shipped permissive components and the GCC runtime carry their notices in the packages.\n\n"
        "Add your change to patches/libfuse in the unpacked runtime source and apply it after "
        "mount.c.diff before Meson in scripts/common/install-dependencies.sh. From that runtime "
        "directory build its Alpine 3.21 container, build the runtime in it, and repack the AppDir.\n"
        "  docker build -f scripts/docker/Dockerfile -t openaow-runtime .\n"
        '  docker run --rm -v "$PWD:/source" -w /source openaow-runtime bash scripts/build-runtime.sh\n'
        "  appimagetool --runtime-file out/runtime-x86_64 APPDIR OpenAoW-modified.AppImage\n"
        "Use runtime-aarch64 for ARM64. The upstream build script verifies the stock libfuse "
        "download before applying patches. The included libfuse archive has the same SHA-256.\n",
        encoding="utf-8", newline="\n")
    archive_path = output / f"{name}.tar.gz"
    with tarfile.open(archive_path, "x:gz", compresslevel=1) as archive:
        archive.add(root, arcname=name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    assemble(args.work, args.output)
