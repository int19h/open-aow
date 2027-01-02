"""Make an archive of a clean publish and its bundled library notices."""

import argparse
import shutil
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("format", choices=("zip", "gztar"))
    parser.add_argument("publish", type=Path)
    parser.add_argument("notices", type=Path)
    parser.add_argument("out", type=Path, help="New output directory, named for the release and RID")
    args = parser.parse_args()
    if not args.notices.is_dir() or not any(args.notices.iterdir()):
        parser.error("Provide bundled library notices.")
    args.out.mkdir(parents=True, exist_ok=False)
    staged = args.out / "OpenAoW"
    shutil.copytree(args.publish, staged, symlinks=True)
    licenses = staged / "Licenses"
    shutil.copytree(args.notices, licenses)
    gpl = licenses / "OpenAoW-GPL-3.0.txt"
    if not gpl.is_file():
        shutil.copyfile(Path(__file__).resolve().parents[1] / "LICENSE", gpl)
    print(shutil.make_archive(str(args.out / args.out.name), args.format, root_dir=args.out, base_dir=staged.name))


if __name__ == "__main__":
    main()
