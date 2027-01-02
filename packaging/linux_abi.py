"""Check versioned system-library imports of every ELF file shipped on Linux."""

import argparse
import os
import re
import subprocess
from pathlib import Path


# Highest imports from the x64 and ARM64 portable payloads.
LIMITS = {"GLIBC": (2, 34), "GLIBCXX": (3, 4, 22), "CXXABI": (1, 3, 9), "GCC": (4, 2, 0)}


def imports(output):
    for section in output.split("\n\n"):
        if section.lstrip().startswith("Version needs section"):
            yield from re.findall(r"Name: (GLIBCXX|GLIBC|CXXABI|GCC)_(\S+)", section)


def verify(inputs):
    highest = {}
    count = 0
    for root in inputs:
        paths = sorted(root.rglob("*")) if root.is_dir() else (root,)
        for path in paths:
            if not path.is_file():
                continue
            with path.open("rb") as stream:
                if stream.read(4) != b"\x7fELF":
                    continue
            count += 1
            output = subprocess.check_output(["readelf", "--version-info", "--wide", path],
                                             env=dict(os.environ, LC_ALL="C"), text=True)
            for family, version in imports(output):
                if re.fullmatch(r"\d+(?:\.\d+)*", version):
                    selected = tuple(map(int, version.split(".")))
                    if selected <= LIMITS[family]:
                        if family not in highest or selected > highest[family][0]:
                            highest[family] = selected, path.name
                        continue
                ceiling = ".".join(map(str, LIMITS[family]))
                raise ValueError(f"{path}: needs {family}_{version}, above {family}_{ceiling}.")
    if not count:
        raise ValueError("No Linux ELF files were checked.")
    for family, (version, file) in sorted(highest.items()):
        print(f"{family}_{'.'.join(map(str, version))} ({file})", flush=True)
    print(f"ABI check passed for {count} ELF files.", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths", nargs="+", type=Path)
    verify(parser.parse_args().paths)
