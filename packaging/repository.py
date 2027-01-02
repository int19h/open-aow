"""Build signed apt and dnf indexes from the published desktop packages."""

import argparse
import gzip
import json
import re
import shutil
import subprocess
from pathlib import Path
from urllib.request import Request, urlopen

from release_version import VERSION_PATTERN


def run(*args, **options):
    subprocess.run(args, check=True, **options)


def select_releases(releases):
    stable = [release for release in releases if not release["draft"] and not release["prerelease"]
              and re.fullmatch("v" + VERSION_PATTERN, release["tag_name"])]
    return sorted(stable, key=lambda release: tuple(map(int, release["tag_name"][1:].split("."))),
                  reverse=True)[:2]


def sign(path, *flags):
    run("gpg", "--batch", "--yes", "--no-tty", "--armor", *flags, path)


def apt_index(root):
    packages = subprocess.check_output(["dpkg-scanpackages", "--multiversion", "pool", "/dev/null"], cwd=root)
    (root / "Packages").write_bytes(packages)
    (root / "Packages.gz").write_bytes(gzip.compress(packages, mtime=0))
    with (root / "Release").open("wb") as release:
        run("apt-ftparchive", "-o", "APT::FTPArchive::Release::Origin=OpenAoW", "release", ".", cwd=root,
            stdout=release)
    sign(root / "Release", "--output", root / "InRelease", "--clearsign")
    sign(root / "Release", "--output", root / "Release.gpg", "--detach-sign")


def rpm_index(root, packages, base_url):
    root.mkdir(parents=True, exist_ok=True)
    run("createrepo_c", "--baseurl", base_url.rstrip("/") + "/", "--outputdir", root, packages)
    metadata = root / "repodata/repomd.xml"
    sign(metadata, "--output", metadata.with_suffix(".xml.asc"), "--detach-sign")


def public_key(path):
    with path.open("wb") as output:
        run("gpg", "--batch", "--armor", "--export", stdout=output)
    if path.stat().st_size == 0:
        raise ValueError("The signing keyring did not export a public key.")


def release_packages(release, repository, suffixes):
    tag = release["tag_name"]
    version = tag[1:]
    prefix = f"https://github.com/{repository}/releases/download/{tag}/"
    for suffix, architectures in suffixes.items():
        for architecture in architectures:
            pattern = (rf"openaow_{re.escape(version)}-1_{architecture}\.deb" if suffix == "deb"
                       else rf"openaow-{re.escape(version)}-1(?:\.[a-z0-9]+)*\.{architecture}\.rpm")
            matches = [asset for asset in release["assets"] if re.fullmatch(pattern, asset["name"])]
            if len(matches) != 1 or matches[0]["browser_download_url"] != prefix + matches[0]["name"]:
                raise ValueError(f"Expected one {suffix} for {tag} on {architecture}.")
            yield suffix, matches[0]["name"], matches[0]["browser_download_url"]


def pages(repository, root, work):
    url = f"https://api.github.com/repos/{repository}/releases?per_page=100"
    candidates = []
    while url:
        request = Request(url, headers={"Accept": "application/vnd.github+json"})
        with urlopen(request, timeout=60) as response:
            candidates.extend(json.load(response))
            link = re.search(r'<([^>]+)>; rel="next"', response.headers.get("Link", ""))
            url = link[1] if link else None
    releases = select_releases(candidates)
    if not releases:
        raise ValueError("No stable published release found.")
    pool = root / "apt/pool"
    pool.mkdir(parents=True)
    work.mkdir(parents=True)
    for index, release in enumerate(releases):
        required = {"deb": ("amd64", "arm64")}
        if index == 0:
            required["rpm"] = ("x86_64", "aarch64")
        for suffix, name, url in release_packages(release, repository, required):
            directory = pool if suffix == "deb" else work
            with urlopen(url, timeout=120) as response, (directory / name).open("wb") as output:
                shutil.copyfileobj(response, output)
    apt_index(root / "apt")
    rpm_index(root / "rpm", work,
              f"https://github.com/{repository}/releases/download/{releases[0]['tag_name']}")
    public_key(root / "openaow.asc")
    owner, project = repository.split("/")
    base_url = f"https://{owner}.github.io/{project}"
    (root / "openaow.repo").write_text(
        f"[openaow]\nname=OpenAoW\nbaseurl={base_url}/rpm/\nenabled=1\ngpgcheck=0\n"
        f"repo_gpgcheck=1\ngpgkey={base_url}/openaow.asc\n", encoding="utf-8")
    (root / "openaow.sources").write_text(
        f"Types: deb\nURIs: {base_url}/apt/\nSuites: ./\nSigned-By: /usr/share/keyrings/openaow.gpg\n",
        encoding="utf-8")
    (root / "index.html").write_text(
        '<!doctype html>\n<html lang="en"><meta charset="utf-8"><title>OpenAoW downloads</title>'
        f'<h1>OpenAoW downloads</h1><p><a href="https://github.com/{repository}/releases/latest">Latest release</a></p>'
        f'<p><a href="https://github.com/{repository}/blob/main/docs/downloads.md">Download and installation notes</a></p>'
        '<p><a href="openaow.sources">APT source</a> · <a href="openaow.repo">DNF repository</a> · '
        '<a href="openaow.asc">Repository public key</a></p></html>\n', encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repository")
    parser.add_argument("output", type=Path)
    parser.add_argument("work", type=Path)
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z0-9-]+/[A-Za-z0-9_.-]+", args.repository):
        parser.error("Pass a GitHub owner/repository name.")
    pages(args.repository, args.output.resolve(), args.work.resolve())
