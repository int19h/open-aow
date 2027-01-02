"""Read the desktop release version from the shared MSBuild props."""

import re
import sys
from pathlib import Path
from xml.etree import ElementTree


ROOT = Path(__file__).resolve().parent.parent
VERSION_PATTERN = r"(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)\.(?:0|[1-9][0-9]*)"


def version_from(props, tag=None):
    versions = ElementTree.parse(props).findall("./PropertyGroup/Version")
    if len(versions) != 1 or not re.fullmatch(VERSION_PATTERN, versions[0].text or ""):
        raise ValueError("Set one numeric desktop release version in Directory.Build.props.")
    version = versions[0].text
    if tag is not None and tag != f"v{version}":
        raise ValueError(f"Release tag must be v{version}, found {tag}.")
    return version


if __name__ == "__main__":
    print(version_from(ROOT / "Directory.Build.props", sys.argv[1] if len(sys.argv) > 1 else None))
