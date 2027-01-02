# Desktop packaging

OpenAoW ships the program and the libraries that it uses. The original Age of Wonders files stay
with the player. Issue 821 supplies the desktop game-file picker and remembers the selected
location. Launchers open the program without arguments. In Flatpak the picker reaches the file
chooser portal. The application keeps its settings and saves in its own data area.

## Version and workflow

The `Version` property in `Directory.Build.props` contains the desktop version. It is a numeric
major, minor and patch version. It drives assemblies, the Mac bundle and package names. A stable
release uses the matching `v` tag. A checked-in version gives builds from the same revision the
same identity, including builds outside GitHub Actions. Android and iOS have separate build
counters and are outside this release.

`.github/workflows/release.yml` builds a release on a `v*` tag. Manual runs default to a dry run.
Set `dry_run` to false on the matching tag to request a draft from a manual run. A push of
packaging changes to `impl/pack` runs the dry path. Both paths build and exercise the same
payloads. The dry path retains the downloads and `SHA256SUMS` as workflow artifacts. The release
path creates a draft and attaches the same files. A person reviews and publishes that draft.
A published stable release triggers the repository build separately.

| System | Runners | Downloads |
| --- | --- | --- |
| Windows | x64 and ARM64 | One executable with a companion notices ZIP, and a self-contained folder ZIP |
| macOS | ARM64 | ZIP with the application bundle and its notices |
| Linux | x64 and ARM64 | tar.gz, AppImage and zsync metadata, Flatpak bundle, Debian package and RPM |

The MSIX recipe and test remain available. The release does not include MSIX or submit to an app
store. The Windows downloads have no trusted publisher. The Mac bundle uses an ad hoc signature
and has no notarization. The Flatpak manifest is for builds by this project. It is not a Flathub
submission.

## Native code, licenses and checks

The Windows executable includes the runtime and native libraries. ReadyToRun cuts measured
startup time. Compression cuts download size. The runtime unpacks native libraries below
`%TEMP%\.net` by default. It reuses intact files on a later launch. Windows normally holds mapped
DLLs open while they are in use. Removing unused extracted files during play can break a later
native load or the next start if the directory is no longer writable. A new process repopulates
its missing cache files when the extraction path is writable. Extraction to a Linux noexec
mount can pass help and then fail when SDL is loaded. Use the folder ZIP when an extraction
cache is unsuitable. [Single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)

SDL comes from the ppy.SDL3-CS runtime assets. Debian and RPM packages require the distro
libopenmpt library. Other downloads carry the vcpkg libopenmpt port at the baseline in
`vcpkg.json`. The release builds a shared library with static Ogg, Vorbis and zlib dependencies.
It omits mpg123. The original GOG music uses Impulse Tracker modules with the `IMPM` header.
MPEG decoding is unnecessary for these songs. A supplied module with MPEG samples is outside
the supported release music set. The vcpkg build records its elapsed time and stores binary
packages in a cache keyed by RID, port baseline and overlay code.

Bundling an LGPL library in a single-file executable still requires the applicable notices and
library source or a valid source offer. The user also needs a way to use a modified compatible
library under the LGPL terms, for example by replacing a separate shared library or by receiving
the relinking materials. An automatically regenerated extraction directory is a poor documented
replacement path. The release omits mpg123 in portable builds. Distro packages use the system
copy through the distro libopenmpt and do not redistribute it.
[LGPL 2.1 section 6](https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html#SEC2)

The notices step walks the published dependency manifest, copies the package license and
third-party notice files, and fetches missing license text from the recorded upstream revision.
It takes SDL's license from the SDL submodule pinned by the SDL3-CS package's source commit
and copies native music notices from the vcpkg ports. The matching source is attached by GitHub
from the release tag.
The single Windows executable has a separate notices asset and the folder ZIP embeds notices.

The release checks SDL in the native process, loads the exact packaged libopenmpt library,
and checks the Windows extraction cache. It builds AppImages for both architectures and runs
the SDL check with FUSE and extraction. A local HTTP server with range support serves the new
image and its zsync metadata for the update check. The Debian and Fedora probes install one
version and upgrade to the next using signed metadata and a disposable key.

## Linux update repositories

GitHub Pages holds a flat APT index and both architecture packages for the newest two stable
versions. APT resolves package filenames relative to the repository. Pages also holds dnf
metadata for the newest stable version. Its RPM records point to the packages in GitHub
Releases. The repo file enables metadata signature checking. The signed metadata binds the
RPM hashes. The RPM files themselves carry no separate package signature.

The repository job skips cleanly with a notice when the signing secret is absent. Enable
GitHub Actions as the Pages source before the first signed publish. The workflow owns the Pages
root with a small download index and the two repository trees.

Create a dedicated repository signing key on a trusted machine. Keep an offline recovery copy
and publish the fingerprint through the project's release documentation. The following commands
create a key and export its public certificate and the secret needed by the release job.

```sh
umask 077
gpg --batch --pinentry-mode loopback --passphrase '' \
  --quick-generate-key 'OpenAoW package repository' ed25519 sign 2y
gpg --armor --export FINGERPRINT > openaow.asc
gpg --armor --export-secret-keys FINGERPRINT > openaow-ci-private.asc
```

The empty passphrase lets the protected CI job sign without an interactive prompt. Put the
private export in the repository Actions secret `AOW_REPOSITORY_GPG_KEY` in the repository
settings. Keep it outside the checkout and workflows. A lost key means users install a new key
through a trusted channel. Release a planned key change before the old key expires so users
have a trusted route to the replacement.

For APT, verify the fingerprint, convert the Pages key to a binary keyring with `gpg --dearmor`
and install it as `/usr/share/keyrings/openaow.gpg`. Place `openaow.sources` from the Pages
root in `/etc/apt/sources.list.d/`. Run `apt update` and `apt install openaow`. For dnf,
place `openaow.repo` from the Pages root in `/etc/yum.repos.d/`, verify the key fingerprint
when integrating the repository and run `dnf install openaow`. Distribution upgrades use
`apt upgrade` and `dnf upgrade`.

AppImage uses GitHub Releases zsync information with a separate asset pattern for each
architecture. Keep the matching `.zsync` file beside its image. Flatpak downloads install
directly as bundles. A separate Flatpak repository remains a future option. The other
standalone downloads use release notices and manual replacement.
