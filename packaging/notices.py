"""Collect notices for the exact packages selected by desktop publish."""

import json
import re
import shutil
from urllib.error import URLError
from urllib.request import urlopen
from xml.etree import ElementTree

import appimage_runtime
from github import read_api
from release_version import ROOT, version_from


def libraries(deps):
    for identity, info in sorted(deps["libraries"].items()):
        if info["type"] in ("package", "runtimepack"):
            name, version = identity.lower().removeprefix("runtimepack.").split("/")
            yield name, version


def fetch(url, destination):
    with urlopen(url, timeout=60) as response:
        destination.write_bytes(response.read())


def fetch_license(identity, url, destination):
    try:
        fetch(url, destination)
    except URLError as error:
        raise ValueError(f"{identity}: could not retrieve {destination.name} from {url}. {error}") from error


def sdl_submodule_revision(binding_revision):
    if not re.fullmatch(r"[0-9a-f]{40}", binding_revision):
        raise ValueError("The SDL3-CS package does not name an exact source commit.")
    url = f"https://api.github.com/repos/ppy/SDL3-CS/contents/External/SDL?ref={binding_revision}"
    submodule, _ = read_api(url)
    revision = submodule.get("sha", "")
    if (submodule.get("submodule_git_url") != "https://github.com/libsdl-org/SDL"
            or not re.fullmatch(r"[0-9a-f]{40}", revision)):
        raise ValueError(f"No SDL submodule commit in SDL3-CS at {binding_revision}.")
    return revision


def collect(publish, packages, destination, music=None, *, require_sources=False):
    deps = json.loads((publish / "OpenAoW.deps.json").read_text(encoding="utf-8"))
    destination.mkdir(parents=True)
    index = []
    sources = set()
    for name, version in libraries(deps):
        package = packages / name / version
        identity = f"{name} {version}"
        manifest_path = package / f"{name}.nuspec"
        if not manifest_path.is_file():
            raise ValueError(f"{identity}: missing NuGet manifest.")
        try:
            manifest = ElementTree.parse(manifest_path)
        except ElementTree.ParseError as error:
            raise ValueError(f"{identity}: invalid NuGet manifest. {error}") from error
        metadata = manifest.find("./{*}metadata")
        source = manifest.find("./{*}metadata/{*}repository")
        url = source.get("url", "") if source is not None else ""
        revision = source.get("commit", "") if source is not None else ""
        license_info = metadata.find("{*}license") if metadata is not None else None
        if license_info is None or not license_info.text:
            raise ValueError(f"{identity}: missing NuGet license declaration.")
        if url and revision:
            sources.add((url, revision))
        elif require_sources:
            raise ValueError(f"{identity}: missing source repository or exact source commit.")
        index.append(f"{identity} | {license_info.text}" + (f" | {url}/tree/{revision}" if url and revision else ""))
        output = destination / name
        output.mkdir()
        files = [path for path in package.iterdir() if path.is_file()
                 and path.name.lower().startswith(("license", "licence", "third-party-notices", "notice", "copying"))]
        for path in files:
            shutil.copyfile(path, output / path.name)
        if license_info.get("type") == "file":
            declared = package / license_info.text
            if not declared.resolve().is_relative_to(package.resolve()) or not declared.is_file():
                raise ValueError(f"{identity}: missing declared license file {license_info.text}.")
            shutil.copyfile(declared, output / declared.name)
        elif not any(path.name.lower().startswith(("license", "licence", "copying")) for path in files):
            if not revision:
                raise ValueError(f"{identity}: missing license text and source commit.")
            if name == "ppy.sdl3-cs":
                fetch_license(identity, f"https://raw.githubusercontent.com/ppy/SDL3-CS/{revision}/LICENCE",
                              output / "LICENCE")
            elif url == "https://github.com/dotnet/dotnet":
                fetch_license(identity, f"https://raw.githubusercontent.com/dotnet/dotnet/{revision}/LICENSE.TXT",
                              output / "LICENSE.TXT")
            else:
                raise ValueError(f"{identity}: missing license text.")
        if name == "ppy.sdl3-cs":
            try:
                sdl_revision = sdl_submodule_revision(revision)
            except (ValueError, URLError) as error:
                raise ValueError(f"{identity}: could not resolve the SDL source. {error}") from error
            fetch_license(identity, f"https://raw.githubusercontent.com/libsdl-org/SDL/{sdl_revision}/LICENSE.txt",
                          output / "SDL-LICENSE.txt")
            index.append(f"SDL3 | Zlib | https://github.com/libsdl-org/SDL/tree/{sdl_revision}")
            sources.add(("https://github.com/libsdl-org/SDL", sdl_revision))
    shutil.copyfile(ROOT / "LICENSE", destination / "OpenAoW-GPL-3.0.txt")
    finish(destination, index, music=music)
    return index, sorted(sources)


def finish(destination, index, *, music=None, appimage=False):
    index = list(index)
    if music is not None:
        shutil.copytree(music, destination / "music")
        baseline = json.loads((ROOT / "vcpkg.json").read_text(encoding="utf-8"))["builtin-baseline"]
        index.append("libopenmpt, libogg, libvorbis and zlib | license texts in music/ | "
                     f"https://github.com/microsoft/vcpkg/tree/{baseline}/ports")
        if (music / "GCC.txt").is_file():
            index.append("Debian GCC static runtime for Linux libopenmpt | notices and GCC Runtime Library Exception in music/")
            fetch_license("GCC 10.2.1",
                          "https://raw.githubusercontent.com/gcc-mirror/gcc/releases/gcc-10.2.0/COPYING.RUNTIME",
                          destination / "music/GCC-Runtime-Exception.txt")
    if appimage:
        output = destination / "appimage-runtime"
        output.mkdir()
        for name, url in appimage_runtime.LICENSES.items():
            fetch_license(f"AppImage runtime {appimage_runtime.VERSION}", url, output / name)
        index.append(f"AppImage type-2 runtime {appimage_runtime.VERSION} | "
                     f"{appimage_runtime.REPOSITORY}/tree/{appimage_runtime.REVISION}")
        index.append("Runtime components and license texts: libfuse, squashfuse, musl, zstd, zlib and mimalloc.")
    version = version_from(ROOT / "Directory.Build.props")
    index.append(f"Corresponding third-party sources: OpenAoW-{version}-third-party-sources.tar.gz")
    body = "\n".join(index)
    (destination / "components.txt").write_text(body + "\n", encoding="utf-8")
    (destination / "copyright").write_text(
        "OpenAoW contributors, GPL-3.0-only. See OpenAoW-GPL-3.0.txt.\n\n"
        "The shipped dependency notices are in the adjacent directories.\n\n" + body + "\n",
        encoding="utf-8")
