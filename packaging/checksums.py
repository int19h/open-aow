"""Write a SHA-256 manifest for a directory of release assets."""

import hashlib
import sys
from pathlib import Path

from release_version import ROOT, version_from


def expected_assets(version):
    game = f"OpenAoW-{version}"
    names = {f"{game}-osx-arm64.zip", f"{game}-third-party-sources.tar.gz"}
    for arch in ("x64", "arm64"):
        windows = f"{game}-win-{arch}"
        names.update((f"{windows}.exe", f"{windows}.zip", f"{windows}-notices.zip"))
        deb, linux = ("amd64", "x86_64") if arch == "x64" else ("arm64", "aarch64")
        image = f"{game}-{linux}.AppImage"
        names.update((f"{game}-linux-{arch}.tar.gz", f"{game}-linux-{arch}.flatpak",
                      image, f"{image}.zsync", f"openaow_{version}-1_{deb}.deb",
                      f"openaow-{version}-1.{linux}.rpm"))
    return names


def write_checksums(directory, version):
    expected = expected_assets(version)
    actual = {path.name for path in directory.iterdir() if path.is_file()}
    if actual != expected:
        raise ValueError(f"Wrong release assets. Missing: {sorted(expected - actual)}. Extra: {sorted(actual - expected)}.")
    empty = sorted(name for name in expected if (directory / name).stat().st_size == 0)
    if empty:
        raise ValueError(f"Empty release assets: {', '.join(empty)}.")
    sums = directory / "SHA256SUMS"
    with sums.open("x", encoding="utf-8", newline="\n") as output:
        for name in sorted(expected):
            with (directory / name).open("rb") as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            output.write(f"{digest}  {name}\n")


if __name__ == "__main__":
    write_checksums(Path(sys.argv[1]), version_from(ROOT / "Directory.Build.props"))
