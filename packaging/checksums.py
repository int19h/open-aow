"""Write a SHA-256 manifest for a directory of release assets."""

import hashlib
import sys
from pathlib import Path


def write_checksums(directory):
    sums = directory / "SHA256SUMS"
    with sums.open("x", encoding="utf-8", newline="\n") as output:
        for path in sorted(directory.iterdir()):
            if path.is_file() and path != sums:
                with path.open("rb") as stream:
                    digest = hashlib.file_digest(stream, "sha256").hexdigest()
                output.write(f"{digest}  {path.name}\n")


if __name__ == "__main__":
    write_checksums(Path(sys.argv[1]))
