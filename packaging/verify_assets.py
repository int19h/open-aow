"""Inspect the executables in the collected release files on Linux."""

import io
import struct
import subprocess
import sys
import tarfile
import tempfile
import zipfile
from pathlib import Path

import appimage_runtime
from release_version import ROOT, version_from


def architecture(header, kind, arch, name):
    valid = False
    if kind == "PE" and header.startswith(b"MZ") and len(header) >= 64:
        offset, = struct.unpack_from("<I", header, 60)
        machine = {"x64": b"\x64\x86", "arm64": b"\x64\xaa"}[arch]
        valid = header[offset:offset + 6] == b"PE\0\0" + machine
    elif kind == "ELF":
        machine = {"x64": b"\x3e\0", "arm64": b"\xb7\0"}[arch]
        valid = header.startswith(b"\x7fELF\x02\x01") and header[18:20] == machine
    elif kind == "Mach-O":
        valid = header[:8] == b"\xcf\xfa\xed\xfe\x0c\x00\x00\x01"
    if not valid:
        raise ValueError(f"{name}: expected an {arch} {kind} executable.")


def tar_program(archive, name):
    for member in archive:
        if member.isfile() and member.name.removeprefix("./") == name:
            return archive.extractfile(member).read(4_096)
    raise ValueError(f"{archive.name}: missing {name}.")


def command(*args, **options):
    return subprocess.check_output(args, **options)


def verify(directory, version):
    game = f"OpenAoW-{version}"
    program = "usr/lib/openaow/OpenAoW"
    for arch, linux, deb in (("x64", "x86_64", "amd64"), ("arm64", "aarch64", "arm64")):
        windows = f"{game}-win-{arch}"
        with (directory / f"{windows}.exe").open("rb") as executable:
            architecture(executable.read(4_096), "PE", arch, f"{windows}.exe")
        with zipfile.ZipFile(directory / f"{windows}.zip") as archive:
            with archive.open("OpenAoW/OpenAoW.exe") as executable:
                architecture(executable.read(4_096), "PE", arch, archive.filename)
        with zipfile.ZipFile(directory / f"{windows}-notices.zip") as archive:
            if archive.getinfo("OpenAoW-GPL-3.0.txt").file_size == 0:
                raise ValueError(f"{archive.filename}: empty OpenAoW license.")

        path = directory / f"{game}-linux-{arch}.tar.gz"
        with tarfile.open(path, "r|gz") as archive:
            architecture(tar_program(archive, "OpenAoW/OpenAoW"), "ELF", arch, path.name)
        path = directory / f"openaow_{version}-1_{deb}.deb"
        with tarfile.open(fileobj=io.BytesIO(command("dpkg-deb", "--fsys-tarfile", path))) as archive:
            architecture(tar_program(archive, program), "ELF", arch, path.name)
        path = directory / f"openaow-{version}-1.{linux}.rpm"
        executable = command("cpio", "-i", "--quiet", "--to-stdout", f"./{program}", program,
                             input=command("rpm2cpio", path))
        architecture(executable, "ELF", arch, path.name)

        path = directory / f"{game}-{linux}.AppImage"
        with path.open("rb") as image:
            header = image.read(64)
        architecture(header, "ELF", arch, path.name)
        section_offset, = struct.unpack_from("<Q", header, 40)
        section_size, section_count = struct.unpack_from("<HH", header, 58)
        offset = section_offset + section_size * section_count
        architecture(command("unsquashfs", "-offset", str(offset), "-cat", path, program),
                     "ELF", arch, path.name)

        path = directory / f"{game}-linux-{arch}.flatpak"
        with tempfile.TemporaryDirectory() as repo:
            command("ostree", f"--repo={repo}", "init", "--mode=archive")
            command("flatpak", "build-import-bundle", repo, path)
            ref = f"app/io.github.int19h.OpenAoW/{linux}/stable"
            architecture(command("ostree", f"--repo={repo}", "cat", ref, "/files/lib/openaow/OpenAoW"),
                         "ELF", arch, path.name)
        print(f"Final Windows and Linux {arch} payloads verified.", flush=True)

    with zipfile.ZipFile(directory / f"{game}-osx-arm64.zip") as archive:
        with archive.open("OpenAoW.app/Contents/MacOS/OpenAoW") as executable:
            architecture(executable.read(4_096), "Mach-O", "arm64", archive.filename)
    source = f"{game}-third-party-sources"
    with tarfile.open(directory / f"{source}.tar.gz", "r|gz") as archive:
        files = {entry.name for entry in archive if entry.isfile() and entry.size}
        expected = {f"{source}/SOURCES.txt", f"{source}/fuse-3.15.0.tar.xz",
                    f"{source}/type2-runtime-{appimage_runtime.REVISION}.tar.gz"}
        if files != expected:
            raise ValueError(f"{source}: wrong archive entries.")
    print("Final macOS and corresponding-source payloads verified.", flush=True)


if __name__ == "__main__":
    verify(Path(sys.argv[1]).resolve(), version_from(ROOT / "Directory.Build.props"))
