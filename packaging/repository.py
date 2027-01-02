"""Build signed apt and dnf indexes from the published desktop packages."""

import argparse
import gzip
import hashlib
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
    options = ("--baseurl", base_url.rstrip("/") + "/") if base_url else ()
    run("createrepo_c", *options, "--outputdir", root, packages)
    metadata = root / "repodata/repomd.xml"
    sign(metadata, "--output", metadata.with_suffix(".xml.asc"), "--detach-sign")


def public_key(path):
    with path.open("wb") as output:
        run("gpg", "--batch", "--armor", "--export", stdout=output)
    if path.stat().st_size == 0:
        raise ValueError("The signing keyring did not export a public key.")


def client_configuration(root, base_url):
    key_version = hashlib.sha256((root / "openaow.asc").read_bytes()).hexdigest()
    (root / "openaow.repo").write_text(
        f"[openaow-{key_version}]\nname=OpenAoW\nbaseurl={base_url}/rpm/\nenabled=1\ngpgcheck=0\n"
        "repo_gpgcheck=1\ngpgkey=file:///etc/pki/rpm-gpg/RPM-GPG-KEY-OpenAoW\n", encoding="utf-8")
    (root / "openaow.sources").write_text(
        f"Types: deb\nURIs: {base_url}/apt/\nSuites: ./\nSigned-By: /usr/share/keyrings/openaow.gpg\n",
        encoding="utf-8")


def release_packages(release, repository, suffixes):
    tag = release["tag_name"]
    version = tag[1:]
    prefix = f"https://github.com/{repository}/releases/download/{tag}/"
    names = [("source", f"OpenAoW-{version}-third-party-sources.tar.gz")]
    names.extend((suffix, f"openaow_{version}-1_{arch}.deb" if suffix == "deb"
                  else f"openaow-{version}-1.{arch}.rpm")
                 for suffix, architectures in suffixes.items() for arch in architectures)
    for kind, name in names:
        matches = [asset for asset in release["assets"] if asset["name"] == name
                   and asset.get("state", "uploaded") == "uploaded" and asset.get("size", 1) > 0]
        if len(matches) != 1 or matches[0]["browser_download_url"] != prefix + name:
            raise ValueError(f"Expected one non-empty release asset {name}.")
        if kind != "source":
            yield kind, name, matches[0]["browser_download_url"]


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


def pages(repository, root, work):
    url = f"https://api.github.com/repos/{repository}/releases?per_page=100"
    candidates = []
    while url:
        releases, headers = read_api(url)
        candidates.extend(releases)
        link = re.search(r'<([^>]+)>; rel="next"', headers.get("Link", ""))
        url = link[1] if link else None
    releases = select_releases(candidates)
    selected = []
    for release in repository_releases(releases, repository):
        selected.append(release)
        if len(selected) == 2:
            break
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
    release_url = f"https://github.com/{repository}/releases/download/{selected[0][0]}" if selected else None
    rpm_index(root / "rpm", work, release_url)
    public_key(root / "openaow.asc")
    fingerprint = subprocess.check_output(
        ["gpg", "--batch", "--with-colons", "--fingerprint"], text=True
    ).splitlines()
    (root / "openaow.fingerprint").write_text(
        next(line.split(":")[9] for line in fingerprint if line.startswith("fpr:")) + "\n", encoding="utf-8")
    owner, project = repository.split("/")
    base_url = f"https://{owner}.github.io/{project}"
    client_configuration(root, base_url)
    if selected:
        tag = selected[0][0]
        source = f"OpenAoW-{tag[1:]}-third-party-sources.tar.gz"
        downloads = (f'<p><a href="https://github.com/{repository}/releases/tag/{tag}">Stable release</a></p>'
                     f'<p><a href="{release_url}/{source}">Corresponding source archive</a></p>')
    else:
        downloads = '<p>No stable release is published. Both package indexes are empty.</p>'
    (root / "index.html").write_text(
        '<!doctype html>\n<html lang="en"><meta charset="utf-8"><title>OpenAoW downloads</title>'
        f'<h1>OpenAoW downloads</h1>{downloads}'
        f'<p><a href="https://github.com/{repository}/blob/main/docs/specs/packaging.md#player-setup">Repository setup</a> '
        '· <a href="openaow.sources">APT source</a> · <a href="openaow.repo">DNF repository</a> '
        '· <a href="openaow.asc">Public key</a></p>'
        '</html>\n', encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("repository")
    parser.add_argument("output", type=Path)
    parser.add_argument("work", type=Path)
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z0-9-]+/[A-Za-z0-9_.-]+", args.repository):
        parser.error("Pass a GitHub owner/repository name.")
    pages(args.repository, args.output.resolve(), args.work.resolve())
