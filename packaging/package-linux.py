"""Build a desktop package from a clean self-contained Linux publish and its notices."""

import argparse
import os
import re
import shutil
import subprocess
from pathlib import Path

from appimage_runtime import verify


HERE = Path(__file__).resolve().parent
APP_ID = "org.int19h.OpenAoW"
ELF_MACHINES = {"x64": 62, "arm64": 183}
DEB_ARCHES = {"x64": "amd64", "arm64": "arm64"}
RPM_ARCHES = {"x64": "x86_64", "arm64": "aarch64"}


def install_file(source, target, mode=0o644):
    target.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(source, target)
    target.chmod(mode)


def stage(args, root, prefix):
    share = root / prefix / "share"
    library = root / prefix / "lib/openaow"
    shutil.copytree(args.publish, library, symlinks=True,
                    ignore=lambda directory, _: (f"{APP_ID}.desktop", f"{APP_ID}.xml", "README-linux.txt", "icons")
                    if Path(directory) == args.publish else ())
    if args.music:
        for item in sorted(args.music.glob("*.so*")):
            target = library / item.name
            if target.exists():
                raise ValueError(f"Duplicate library {item.name}")
            install_file(item, target)
    binary = root / prefix / "bin/OpenAoW"
    binary.parent.mkdir(parents=True)
    binary.symlink_to("../lib/openaow/OpenAoW")
    install_file(args.publish / f"{APP_ID}.desktop", share / "applications" / f"{APP_ID}.desktop")
    install_file(args.publish / f"{APP_ID}.xml", share / "mime/packages" / f"{APP_ID}.xml")
    install_file(HERE / f"{APP_ID}.metainfo.xml", share / "metainfo" / f"{APP_ID}.metainfo.xml")
    # Flatpak exports PNG icons up to 512 pixels.
    ignore = shutil.ignore_patterns("1024x1024") if args.format == "flatpak" else None
    shutil.copytree(args.publish / "icons", share / "icons", ignore=ignore)
    notices = share / "doc/openaow"
    shutil.copytree(args.notices, notices)
    if not (notices / "OpenAoW-GPL-3.0.txt").is_file():
        install_file(HERE.parent / "LICENSE", notices / "OpenAoW-GPL-3.0.txt")


def build_deb(args, root):
    control = root / "DEBIAN/control"
    control.parent.mkdir()
    control.write_text(f"""Package: openaow
Version: {args.version}-1
Architecture: {DEB_ARCHES[args.arch]}
Maintainer: {args.maintainer}
Section: games
Priority: optional
Depends: libc6, libgcc-s1, libstdc++6, zlib1g, libssl3t64 | libssl3, libx11-6, libxext6, libxrandr2, libwayland-client0, libxkbcommon0, libgl1, libopenmpt0t64 | libopenmpt0
Recommends: libasound2t64 | libasound2
Description: Source port of Age of Wonders
 OpenAoW requires the original Age of Wonders game files.
""", encoding="utf-8")
    subprocess.run(["dpkg-deb", "--root-owner-group", "--build", root, args.out], check=True)


def build_rpm(args, root):
    top = args.out / "rpmbuild"
    top.mkdir()
    spec = top / "openaow.spec"
    spec.write_text(f"""Name: openaow
Version: {args.version}
Release: 1%{{?dist}}
Summary: Source port of Age of Wonders
License: GPL-3.0-only
URL: https://github.com/int19h/open-aow
Requires: glibc, libgcc, libstdc++, zlib-ng-compat, openssl-libs, libX11, libXext, libXrandr, libwayland-client, libxkbcommon, libglvnd-glx, libopenmpt
Recommends: alsa-lib
AutoReqProv: no
%global debug_package %{{nil}}
%global __os_install_post %{{nil}}

%description
OpenAoW requires the original Age of Wonders game files.

%install
mkdir -p "%{{buildroot}}"
cp -a "{root}/." "%{{buildroot}}/"

%files
/usr/bin/OpenAoW
/usr/lib/openaow
/usr/share/applications/{APP_ID}.desktop
/usr/share/metainfo/{APP_ID}.metainfo.xml
/usr/share/mime/packages/{APP_ID}.xml
/usr/share/icons/hicolor/*/apps/{APP_ID}.png
/usr/share/icons/hicolor/*/mimetypes/{APP_ID}.document.png
%license /usr/share/doc/openaow
""", encoding="utf-8")
    subprocess.run(["rpmbuild", "-bb", "--target", RPM_ARCHES[args.arch],
                    "--define", f"_topdir {top}", spec], check=True)


def build_appimage(args, root):
    install_file(HERE / "AppRun", root / "AppRun", 0o755)
    (root / f"{APP_ID}.desktop").symlink_to(f"usr/share/applications/{APP_ID}.desktop")
    icon = f"usr/share/icons/hicolor/256x256/apps/{APP_ID}.png"
    (root / f"{APP_ID}.png").symlink_to(icon)
    (root / ".DirIcon").symlink_to(icon)
    arch = RPM_ARCHES[args.arch]
    verify(args.runtime_file, arch)
    output = args.out / f"OpenAoW-{args.version}-{arch}.AppImage"
    tool = str(Path(args.appimagetool).resolve()) if "/" in args.appimagetool else args.appimagetool
    subprocess.run([tool, "--runtime-file", args.runtime_file.resolve(), "-u",
                    f"gh-releases-zsync|int19h|open-aow|latest|OpenAoW-*-{arch}.AppImage.zsync",
                    root, output.name], cwd=args.out,
                   env={**os.environ, "ARCH": arch, "VERSION": args.version, "APPIMAGE_EXTRACT_AND_RUN": "1"},
                   check=True)
    if not output.with_suffix(".AppImage.zsync").is_file():
        raise FileNotFoundError(f"No zsync metadata for {output.name}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("format", choices=("deb", "rpm", "appimage", "flatpak"))
    parser.add_argument("--publish", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--notices", type=Path, required=True)
    parser.add_argument("--arch", choices=ELF_MACHINES, required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--maintainer", default="OpenAoW project <https://github.com/int19h/open-aow>")
    parser.add_argument("--music", type=Path, help="Portable native libraries and codec dependencies")
    parser.add_argument("--appimagetool", default="appimagetool")
    parser.add_argument("--runtime-file", type=Path)
    args = parser.parse_args()
    args.out = args.out.resolve()
    args.publish = args.publish.resolve()
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", args.version):
        parser.error("Use a numeric major.minor.patch version.")
    if "\n" in args.maintainer or "\r" in args.maintainer:
        parser.error("The maintainer must be one line.")
    if args.music and args.format in ("deb", "rpm"):
        parser.error("Debian and RPM packages load music from distribution packages.")
    if args.format == "appimage" and args.runtime_file is None:
        parser.error("An AppImage needs the pinned runtime. Fetch it with appimage_runtime.py.")
    if args.format in ("deb", "rpm") and any(args.publish.glob("libopenmpt.so*")):
        parser.error("Republish without vcpkg for the Debian and RPM packages.")
    if not (args.publish / "libcoreclr.so").is_file() or not (args.publish / "libSDL3.so").is_file():
        parser.error("Use a self-contained, non-bundled publish.")
    for name in ("OpenAoW", "libSDL3.so"):
        with (args.publish / name).open("rb") as stream:
            header = stream.read(20)
        if header[:6] != b"\x7fELF\x02\x01" or int.from_bytes(header[18:20], "little") != ELF_MACHINES[args.arch]:
            parser.error(f"{name} is not a Linux {args.arch} executable.")
    if not args.notices.is_dir() or not any(args.notices.iterdir()):
        parser.error("Provide the notices for the bundled libraries.")
    args.out.mkdir(parents=True, exist_ok=False)
    root = args.out / ("payload" if args.format == "flatpak" else "staging")
    stage(args, root, "app" if args.format == "flatpak" else "usr")
    if args.format == "flatpak":
        install_file(HERE / "flatpak" / f"{APP_ID}.yml", args.out / f"{APP_ID}.yml")
        return
    {"deb": build_deb, "rpm": build_rpm, "appimage": build_appimage}[args.format](args, root)


if __name__ == "__main__":
    main()
