"""Pinned type-2 AppImage runtime and its linked source inputs."""

import hashlib
import sys
from pathlib import Path
from urllib.request import urlopen


VERSION = "20251108"
REVISION = "dd6cebedcbddde9c82f89b011e8e1d40b6e43868"
REPOSITORY = "https://github.com/AppImage/type2-runtime"
HASHES = {
    "x86_64": "2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d",
    "aarch64": "00cbdfcf917cc6c0ff6d3347d59e0ca1f7f45a6df1a428a0d6d8a78664d87444",
}
APORTS = "590fd1489813473277cf110fd88b1c3888d19367"
SOURCE_SHA256 = {
    "fuse-3.15.0.tar.xz": "70589cfd5e1cff7ccd6ac91c86c01be340b227285c5e200baa284e401eea2ca0",
    "squashfuse-0.5.2.tar.gz": "db0238c5981dabbd80ee09ae15387f390091668ca060a7bc38047912491443d3",
}
SOURCES = {
    f"type2-runtime-{REVISION}.tar.gz": f"{REPOSITORY}/archive/{REVISION}.tar.gz",
    "fuse-3.15.0.tar.xz": "https://github.com/libfuse/libfuse/releases/download/fuse-3.15.0/fuse-3.15.0.tar.xz",
    "squashfuse-0.5.2.tar.gz": "https://github.com/vasi/squashfuse/archive/0.5.2.tar.gz",
    "musl-1.2.5.tar.gz": "https://musl.libc.org/releases/musl-1.2.5.tar.gz",
    "zstd-1.5.6.tar.gz": "https://github.com/facebook/zstd/archive/v1.5.6.tar.gz",
    "zlib-1.3.1.tar.gz": "https://zlib.net/fossils/zlib-1.3.1.tar.gz",
    "mimalloc-2.1.7.tar.gz": "https://github.com/microsoft/mimalloc/archive/v2.1.7.tar.gz",
    f"alpine-aports-{APORTS}.tar.gz": f"https://github.com/alpinelinux/aports/archive/{APORTS}.tar.gz",
}
LICENSES = {
    "type2-runtime.txt": f"https://raw.githubusercontent.com/AppImage/type2-runtime/{REVISION}/LICENSE",
    "libfuse.txt": "https://raw.githubusercontent.com/libfuse/libfuse/fuse-3.15.0/LGPL2.txt",
    "squashfuse.txt": "https://raw.githubusercontent.com/vasi/squashfuse/0.5.2/LICENSE",
    "musl.txt": "https://raw.githubusercontent.com/ifduyue/musl/v1.2.5/COPYRIGHT",
    "zstd.txt": "https://raw.githubusercontent.com/facebook/zstd/v1.5.6/LICENSE",
    "zlib.txt": "https://raw.githubusercontent.com/madler/zlib/v1.3.1/LICENSE",
    "mimalloc.txt": "https://raw.githubusercontent.com/microsoft/mimalloc/v2.1.7/LICENSE",
}


def verify(path, arch):
    with path.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    if digest != HASHES[arch]:
        raise ValueError(f"AppImage runtime {VERSION} for {arch} has an unexpected SHA-256.")


def download(arch, path):
    with urlopen(f"{REPOSITORY}/releases/download/{VERSION}/runtime-{arch}", timeout=120) as response:
        path.write_bytes(response.read())
    verify(path, arch)


if __name__ == "__main__":
    download(sys.argv[1], Path(sys.argv[2]))
