"""Build libopenmpt with the vcpkg baseline and without the MPEG codec."""

import argparse
import json
import os
import shutil
import subprocess
from pathlib import Path

from release_version import ROOT


TRIPLETS = {
    "win-x64": ("x64", "Windows", "bin/openmpt.dll"),
    "win-arm64": ("arm64", "Windows", "bin/openmpt.dll"),
    "linux-x64": ("x64", "Linux", "lib/libopenmpt.so"),
    "linux-arm64": ("arm64", "Linux", "lib/libopenmpt.so"),
    "osx-arm64": ("arm64", "Darwin", "lib/libopenmpt.dylib"),
}
PORTS = ("libopenmpt", "libogg", "libvorbis", "zlib")
DEBIAN_GCC_VERSION = "10.2.1-6"


def codec_free_cmake(source):
    for token in ("find_package(mpg123 CONFIG REQUIRED)\n", "-DMPT_WITH_MPG123 ",
                  "    MPG123::libmpg123\n", " libmpg123", "find_dependency(mpg123 CONFIG)\n"):
        if source.count(token) != 1:
            raise ValueError(f"The pinned libopenmpt port changed near {token.strip()}.")
        source = source.replace(token, "")
    return source


def check_baseline(vcpkg):
    baseline = json.loads((ROOT / "vcpkg.json").read_text(encoding="utf-8"))["builtin-baseline"]
    checkout = subprocess.check_output(["git", "-C", vcpkg, "rev-parse", "HEAD"], text=True).strip()
    if checkout != baseline:
        raise ValueError(f"Use the vcpkg checkout at {baseline}.")
    return baseline


def prepare_overlay(vcpkg, work):
    port = work / "ports/libopenmpt"
    shutil.copytree(vcpkg / "ports/libopenmpt", port)
    manifest = port / "vcpkg.json"
    package = json.loads(manifest.read_text(encoding="utf-8"))
    package["dependencies"].remove("mpg123")
    manifest.write_text(json.dumps(package, indent=2) + "\n", encoding="utf-8")
    cmake = port / "CMakeLists.txt"
    cmake.write_text(codec_free_cmake(cmake.read_text(encoding="utf-8")), encoding="utf-8")
    return port.parent


def build(vcpkg, rid, work):
    architecture, system, binary = TRIPLETS[rid]
    check_baseline(vcpkg)
    work.mkdir(parents=True, exist_ok=False)
    ports = prepare_overlay(vcpkg, work)
    triplet = work / "triplets" / f"aow-{rid}.cmake"
    triplet.parent.mkdir()
    cmake_system = "" if system == "Windows" else f"set(VCPKG_CMAKE_SYSTEM_NAME {system})\n"
    crt = "static" if system == "Windows" else "dynamic"
    linker_flags = ""
    if system == "Linux":
        versions = subprocess.check_output(
            ["dpkg-query", "--show", "--showformat=${source:Version}\n", "libstdc++-10-dev", "libgcc-10-dev"],
            text=True).splitlines()
        if versions != [DEBIAN_GCC_VERSION, DEBIAN_GCC_VERSION]:
            raise ValueError(f"Linux music needs the Debian GCC source version {DEBIAN_GCC_VERSION}. Found {versions}.")
        linker_flags = ('    set(VCPKG_LINKER_FLAGS "-static-libstdc++ -static-libgcc '
                        '-Wl,--exclude-libs,libstdc++.a:libgcc.a:libgcc_eh.a")\n')
    triplet.write_text(f"""set(VCPKG_TARGET_ARCHITECTURE {architecture})
{cmake_system}set(VCPKG_CRT_LINKAGE {crt})
set(VCPKG_BUILD_TYPE release)
set(VCPKG_CMAKE_CONFIGURE_OPTIONS "-DCMAKE_POSITION_INDEPENDENT_CODE=ON")
set(VCPKG_LIBRARY_LINKAGE static)
if(PORT STREQUAL "libopenmpt")
{linker_flags}    set(VCPKG_LIBRARY_LINKAGE dynamic)
endif()
""", encoding="utf-8")
    installed = work / "installed"
    executable = vcpkg / ("vcpkg.exe" if os.name == "nt" else "vcpkg")
    try:
        subprocess.run([executable, "install", f"--triplet={triplet.stem}",
                        f"--overlay-ports={ports}", f"--overlay-triplets={triplet.parent}",
                        f"--x-manifest-root={ROOT}", f"--x-install-root={installed}",
                        f"--x-buildtrees-root={work / 'buildtrees'}",
                        f"--x-packages-root={work / 'packages'}"],
                       env={"VCPKG_MAX_CONCURRENCY": "3", **os.environ}, check=True)
    except subprocess.CalledProcessError:
        for log in sorted((work / "buildtrees/libopenmpt").glob("*-out.log")):
            print(f"{log.name}\n" + "\n".join(log.read_text(errors="replace").splitlines()[-20:]), flush=True)
        raise
    source = installed / triplet.stem
    target = work / "runtime" / binary
    target.parent.mkdir(parents=True)
    shutil.copyfile(source / binary, target)
    notices = work / "notices"
    notices.mkdir()
    for name in PORTS:
        shutil.copyfile(source / "share" / name / "copyright", notices / f"{name}.txt")
    if system == "Linux":
        shutil.copyfile("/usr/share/doc/gcc-10-base/copyright", notices / "GCC.txt")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("vcpkg", type=Path)
    parser.add_argument("rid", choices=TRIPLETS)
    parser.add_argument("work", type=Path)
    options = parser.parse_args()
    build(options.vcpkg.resolve(), options.rid, options.work.resolve())
