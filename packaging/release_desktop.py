"""Build and exercise one release payload on its native runner."""

import argparse
import ctypes
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

from native_music import TRIPLETS
from notices import collect, finish
from linux_abi import verify as verify_linux_abi
from release_version import ROOT, version_from


def run(*args, **options):
    subprocess.run(args, check=True, **options)


def smoke(executable, work, *, bundled_music=False):
    work.mkdir(parents=True)
    environment = dict(os.environ, DOTNET_BUNDLE_EXTRACT_BASE_DIR=str(work / "bundle"),
                       SDL_VIDEODRIVER="dummy", SDL_AUDIODRIVER="dummy", SDL_RENDER_DRIVER="software")
    environment.pop("AOW_GAME_ROOT", None)
    if bundled_music:
        environment["AOW_VERIFY_BUNDLED_MUSIC"] = "1"
    run(executable, "--help", "--mute", "--user-data", work, env=environment)
    run(executable, "--verify-sdl", "--mute", "--out", work, env=environment)
    return work / "bundle"


def check_music(path):
    # Load the exact distributed library and verify the entry point the tracker calls.
    if not path.is_file():
        raise FileNotFoundError(path)
    music = ctypes.CDLL(str(path))
    getattr(music, "openmpt_module_create_from_memory2")
    print(f"Music loaded: {path}", flush=True)


def publish(rid, destination, assets, *flags):
    run("dotnet", "publish", ROOT / "src/Aow", "-c", "Release", "-r", rid,
        "--self-contained", "-p:DebugType=embedded", f"-p:ArtifactsPath={assets}", "-o", destination,
        *flags, cwd=ROOT)


def archive(format_name, source, notices, work, output):
    name = output.name.removesuffix(".zip").removesuffix(".tar.gz")
    folder = work / name
    run(sys.executable, "-B", ROOT / "packaging/archive.py", format_name, source, notices, folder)
    shutil.move(folder / output.name, output)


def linux_packages(rid, folder, notices, music, portable_notices, image_notices, work, output,
                   version, image_tool, image_runtime):
    arch = rid.removeprefix("linux-")
    for format_name in ("deb", "rpm", "appimage", "flatpak"):
        target = work / format_name
        portable = format_name in ("appimage", "flatpak")
        extra = ("--music", music.parent) if portable else ()
        package_notices = portable_notices if portable else notices
        if format_name == "appimage":
            package_notices = image_notices
            extra += ("--runtime-file", image_runtime)
        run(sys.executable, "-B", ROOT / "packaging/package-linux.py", format_name, "--arch", arch,
            "--version", version, "--publish", folder, "--notices", package_notices,
            "--out", target, "--appimagetool", image_tool, *extra)
        if format_name == "deb":
            shutil.move(next(target.glob("*.deb")), output)
        elif format_name == "rpm":
            shutil.move(next((target / "rpmbuild/RPMS").glob("*/*.rpm")), output)
        elif format_name == "appimage":
            image = next(target.glob("*.AppImage"))
            metadata = image.with_suffix(".AppImage.zsync")
            smoke_appimage(image, work)
            shutil.move(image, output)
            shutil.move(metadata, output)
        else:
            run("bash", ROOT / "packaging/flatpak/build.sh", target,
                output / f"OpenAoW-{version}-{rid}.flatpak")


def smoke_appimage(image, work):
    environment = dict(os.environ, SDL_VIDEODRIVER="dummy", SDL_AUDIODRIVER="dummy",
                       SDL_RENDER_DRIVER="software", AOW_VERIFY_BUNDLED_MUSIC="1")
    environment.pop("APPIMAGE_EXTRACT_AND_RUN", None)
    logs = work / "appimage-check"
    logs.mkdir()
    for options in ((), ("--appimage-extract-and-run",)):
        run(image, *options, "--verify-sdl", "--mute", "--out", logs, env=environment)
    member = "usr/lib/openaow/libopenmpt.so"
    run(image, "--appimage-extract", member, cwd=logs)
    check_music(logs / "squashfs-root" / member)


def build(rid, work, output, native, packages, image_tool, image_runtime):
    version = version_from(ROOT / "Directory.Build.props")
    executable_name = "OpenAoW.exe" if rid.startswith("win-") else "OpenAoW"
    _, _, native_binary = TRIPLETS[rid]
    music_runtime = native / "runtime"
    music = music_runtime / native_binary
    check_music(music)
    work.mkdir(parents=True, exist_ok=False)
    output.mkdir(parents=True, exist_ok=False)
    folder = work / "folder"
    assets = work / "artifacts"
    name = f"OpenAoW-{version}-{rid}"
    native_property = f"-p:AowVcpkgInstalled={music_runtime.as_posix()}/"
    linux = rid.startswith("linux-")
    publish(rid, folder, assets, "-p:AowVcpkgTriplet=none" if linux else native_property)
    notices = work / "notices"
    index, sources = collect(folder, packages, notices, None if linux else native / "notices",
                             require_sources=True)
    (work / f"source-revisions-{rid}.json").write_text(json.dumps(sources) + "\n", encoding="utf-8")
    if rid.startswith("osx-"):
        bundle = folder / "OpenAoW.app"
        shutil.copytree(notices, bundle / "Contents/Resources/Licenses")
        run("codesign", "--force", "--deep", "--sign", "-", bundle)
        run("codesign", "--verify", "--deep", "--strict", bundle)
        check_music(bundle / "Contents/MacOS" / music.name)
        smoke(bundle / "Contents/MacOS" / executable_name, work / "bundle-smoke", bundled_music=True)
        run("ditto", "-c", "-k", "--keepParent", bundle, output / f"{name}.zip")
    elif linux:
        verify_linux_abi([folder, music, image_runtime])
        portable_notices = work / "portable-notices"
        image_notices = work / "appimage-notices"
        for destination in (portable_notices, image_notices):
            shutil.copytree(notices, destination, ignore=shutil.ignore_patterns("components.txt", "copyright"))
            finish(destination, index, music=native / "notices", appimage=destination == image_notices)
        smoke(folder / executable_name, work / "folder-smoke")
        linux_packages(rid, folder, notices, music, portable_notices, image_notices, work, output,
                       version, image_tool, image_runtime)
        portable = work / "portable"
        shutil.copytree(folder, portable)
        shutil.copyfile(music, portable / music.name)
        check_music(portable / music.name)
        archive("gztar", portable, portable_notices, work, output / f"{name}.tar.gz")
    else:
        check_music(folder / music.name)
        smoke(folder / executable_name, work / "folder-smoke", bundled_music=True)
        archive("zip", folder, notices, work, output / f"{name}.zip")
        single = work / "single"
        publish(rid, single, assets, native_property, "-p:PublishSingleFile=true",
                "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:EnableCompressionInSingleFile=true",
                "-p:PublishReadyToRun=true")
        if sorted(path.name for path in single.iterdir()) != [executable_name]:
            raise ValueError("The Windows single-file publish contains extra files.")
        standalone = output / f"{name}.exe"
        shutil.copyfile(single / executable_name, standalone)
        extraction = smoke(standalone, work / "single-smoke")
        check_music(next(extraction.rglob(music.name)))
        shutil.make_archive(str(output / f"{name}-notices"), "zip", notices)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("rid", choices=TRIPLETS)
    parser.add_argument("work", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("native", type=Path)
    parser.add_argument("nuget", type=Path)
    parser.add_argument("--appimagetool", default="appimagetool")
    parser.add_argument("--runtime-file", type=Path)
    args = parser.parse_args()
    if args.rid.startswith("linux-") and args.runtime_file is None:
        parser.error("--runtime-file is required for Linux.")
    if os.name == "nt":
        ctypes.windll.kernel32.SetErrorMode(0x8003)
    build(args.rid, args.work.resolve(), args.output.resolve(), args.native.resolve(),
          args.nuget.resolve(), args.appimagetool, args.runtime_file)
