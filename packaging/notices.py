"""Collect notices for the exact packages selected by desktop publish."""

import json
import re
import shutil
from urllib.request import urlopen
from xml.etree import ElementTree

from release_version import ROOT


def libraries(deps):
    for identity, info in sorted(deps["libraries"].items()):
        if info["type"] in ("package", "runtimepack"):
            name, version = identity.lower().removeprefix("runtimepack.").split("/")
            yield name, version


def fetch(url, destination):
    with urlopen(url, timeout=60) as response:
        destination.write_bytes(response.read())


def sdl_submodule_revision(binding_revision):
    if not re.fullmatch(r"[0-9a-f]{40}", binding_revision):
        raise ValueError("The SDL3-CS package does not name an exact source commit.")
    url = f"https://api.github.com/repos/ppy/SDL3-CS/contents/External/SDL?ref={binding_revision}"
    with urlopen(url, timeout=60) as response:
        submodule = json.load(response)
    revision = submodule.get("sha", "")
    if (submodule.get("submodule_git_url") != "https://github.com/libsdl-org/SDL"
            or not re.fullmatch(r"[0-9a-f]{40}", revision)):
        raise ValueError(f"No SDL submodule commit in SDL3-CS at {binding_revision}.")
    return revision


def collect(publish, packages, destination, music=None):
    deps = json.loads((publish / "OpenAoW.deps.json").read_text(encoding="utf-8"))
    destination.mkdir(parents=True)
    index = []
    for name, version in libraries(deps):
        package = packages / name / version
        manifest = ElementTree.parse(package / f"{name}.nuspec")
        metadata = manifest.find("./{*}metadata")
        license_info = metadata.find("{*}license")
        repository = metadata.find("{*}repository")
        source = repository.attrib
        url = source["url"]
        revision = source["commit"]
        index.append(f"{name} {version} | {license_info.text} | {url}/tree/{revision}")
        output = destination / name
        output.mkdir()
        files = [path for path in package.iterdir() if path.is_file()
                 and path.name.lower().startswith(("license", "licence", "third-party-notices", "notice", "copying"))]
        for path in files:
            shutil.copyfile(path, output / path.name)
        if not any(path.name.lower().startswith(("license", "licence", "copying")) for path in files):
            if name == "ppy.sdl3-cs":
                fetch(f"https://raw.githubusercontent.com/ppy/SDL3-CS/{revision}/LICENCE", output / "LICENCE")
            elif url == "https://github.com/dotnet/dotnet":
                fetch(f"https://raw.githubusercontent.com/dotnet/dotnet/{revision}/LICENSE.TXT", output / "LICENSE.TXT")
            else:
                raise ValueError(f"No license text found for {name} {version}.")
        if name == "ppy.sdl3-cs":
            sdl_revision = sdl_submodule_revision(revision)
            fetch(f"https://raw.githubusercontent.com/libsdl-org/SDL/{sdl_revision}/LICENSE.txt", output / "SDL-LICENSE.txt")
            index.append(f"SDL3 | Zlib | https://github.com/libsdl-org/SDL/tree/{sdl_revision}")
    if music is not None:
        shutil.copytree(music, destination / "music")
        baseline = json.loads((ROOT / "vcpkg.json").read_text(encoding="utf-8"))["builtin-baseline"]
        index.append(f"Native music ports | exact notices in music/ | https://github.com/microsoft/vcpkg/tree/{baseline}/ports")
    shutil.copyfile(ROOT / "LICENSE", destination / "OpenAoW-GPL-3.0.txt")
    body = "\n".join(index)
    (destination / "components.txt").write_text(body + "\n", encoding="utf-8")
    (destination / "copyright").write_text(
        "OpenAoW contributors, GPL-3.0-only. See OpenAoW-GPL-3.0.txt.\n\n"
        "The shipped dependency notices are in the adjacent directories.\n\n" + body + "\n",
        encoding="utf-8")
