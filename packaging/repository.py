"""Build signed apt and dnf indexes from the published desktop packages."""

import argparse
import gzip
import re
import shutil
import subprocess
from pathlib import Path
from urllib.request import urlopen

from github import read_api
from release_version import VERSION_PATTERN


def run(*args, **options):
    subprocess.run(args, check=True, **options)


def select_releases(releases):
    stable = [release for release in releases if not release["draft"] and not release["prerelease"]
              and re.fullmatch("v" + VERSION_PATTERN, release["tag_name"])]
    return sorted(stable, key=lambda release: tuple(map(int, release["tag_name"][1:].split("."))),
                  reverse=True)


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


def client_configuration(root, base_url):
    (root / "openaow.repo").write_text(
        f"[openaow]\nname=OpenAoW\nbaseurl={base_url}/rpm/\nenabled=1\ngpgcheck=0\n"
        f"repo_gpgcheck=1\ngpgkey={base_url}/openaow.asc\n", encoding="utf-8")
    (root / "openaow.sources").write_text(
        f"Types: deb\nURIs: {base_url}/apt/\nSuites: ./\nSigned-By: /usr/share/keyrings/openaow.gpg\n",
        encoding="utf-8")


def release_packages(release, repository, suffixes):
    tag = release["tag_name"]
    version = tag[1:]
    prefix = f"https://github.com/{repository}/releases/download/{tag}/"
    for suffix, architectures in suffixes.items():
        for architecture in architectures:
            name = (f"openaow_{version}-1_{architecture}.deb" if suffix == "deb"
                    else f"openaow-{version}-1.{architecture}.rpm")
            matches = [asset for asset in release["assets"] if asset["name"] == name
                       and asset.get("state", "uploaded") == "uploaded" and asset.get("size", 1) > 0]
            if len(matches) != 1 or matches[0]["browser_download_url"] != prefix + matches[0]["name"]:
                raise ValueError(f"Expected one {suffix} for {tag} on {architecture}.")
            yield suffix, name, matches[0]["browser_download_url"]


def repository_releases(releases, repository):
    for index, release in enumerate(releases):
        try:
            assets = list(release_packages(release, repository, {"deb": ("amd64", "arm64"),
                                                                 "rpm": ("x86_64", "aarch64")}))
        except ValueError as error:
            if index == 0:
                raise ValueError(f"Newest published release is incomplete. {error}") from error
            print(f"::notice::Skipping incomplete older release {release['tag_name']}. {error}", flush=True)
            continue
        yield release["tag_name"], assets


def pages(repository, root, work, signing=True):
    url = f"https://api.github.com/repos/{repository}/releases?per_page=100"
    candidates = []
    while url:
        releases, headers = read_api(url)
        candidates.extend(releases)
        link = re.search(r'<([^>]+)>; rel="next"', headers.get("Link", ""))
        url = link[1] if link else None
    releases = select_releases(candidates)
    if not releases:
        root.mkdir(parents=True, exist_ok=False)
        (root / "index.html").write_text(
            '<!doctype html>\n<html lang="en"><meta charset="utf-8"><title>OpenAoW downloads</title>'
            '<h1>OpenAoW downloads</h1><p>No stable release is published.</p></html>\n', encoding="utf-8")
        return
    selected = []
    for release in repository_releases(releases, repository):
        selected.append(release)
        if len(selected) == 2:
            break
    if not signing:
        print("::notice::AOW_REPOSITORY_GPG_KEY is missing. Skipping both package repositories.", flush=True)
        return
    pool = root / "apt/pool"
    pool.mkdir(parents=True)
    work.mkdir(parents=True)
    for index, (_, assets) in enumerate(selected):
        for suffix, name, url in assets:
            if index != 0 and suffix == "rpm":
                continue
            directory = pool if suffix == "deb" else work
            with urlopen(url, timeout=120) as response, (directory / name).open("wb") as output:
                shutil.copyfileobj(response, output)
    apt_index(root / "apt")
    rpm_index(root / "rpm", work,
              f"https://github.com/{repository}/releases/download/{selected[0][0]}")
    public_key(root / "openaow.asc")
    fingerprint = subprocess.check_output(
        ["gpg", "--batch", "--with-colons", "--fingerprint"], text=True
    ).splitlines()
    (root / "openaow.fingerprint").write_text(
        next(line.split(":")[9] for line in fingerprint if line.startswith("fpr:")) + "\n", encoding="utf-8")
    owner, project = repository.split("/")
    base_url = f"https://{owner}.github.io/{project}"
    client_configuration(root, base_url)
    (root / "index.html").write_text(
        '<!doctype html>\n<html lang="en"><meta charset="utf-8"><title>OpenAoW downloads</title>'
        f'<h1>OpenAoW downloads</h1><p><a href="https://github.com/{repository}/releases/latest">Latest release</a></p>'
        f'<p><a href="https://github.com/{repository}/blob/main/docs/downloads.md">Download and installation notes</a></p>'
        '<p><a href="openaow.sources">APT source</a> · <a href="openaow.repo">DNF repository</a> · '
        '<a href="openaow.asc">Repository public key</a></p>'
        f'<p>Corresponding sources are attached as OpenAoW-{selected[0][0][1:]}-third-party-sources.tar.gz.</p>'
        '</html>\n', encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repository")
    parser.add_argument("output", type=Path)
    parser.add_argument("work", type=Path)
    parser.add_argument("--no-signing-key", action="store_true")
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z0-9-]+/[A-Za-z0-9_.-]+", args.repository):
        parser.error("Pass a GitHub owner/repository name.")
    pages(args.repository, args.output.resolve(), args.work.resolve(), signing=not args.no_signing_key)
