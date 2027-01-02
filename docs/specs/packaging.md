# Desktop packaging

OpenAoW ships the program and the libraries that it uses. The original Age of Wonders files stay
with the player. Issue 821 supplies the desktop game-file picker and remembers the selected
location. Launchers open the program without arguments. In Flatpak the picker reaches the file
chooser portal. The application keeps its settings and saves in its own data area.

Flatpak grants read-only access to `~/.local/share/Steam` for Steam discovery. Other locations use the file chooser, whose document portal grant keeps a selected folder readable after restart.

## Version and workflow

The `Version` property in `Directory.Build.props` contains the desktop version. It is a numeric
major, minor and patch version. It drives assemblies, the Mac bundle and package names. A stable
release uses the matching `v` tag. A checked-in version gives builds from the same revision the
same identity, including builds outside GitHub Actions. Android and iOS also use it as their
display version, with separate build counters.

`.github/workflows/release.yml` builds a release on a `v*` tag. Manual runs default to a dry run.
Set `dry_run` to false on the matching tag to request a draft from a manual run. A push of
packaging changes to `impl/pack` runs the dry path. Both paths build and exercise the same
payloads. The dry path retains the downloads and `SHA256SUMS` as workflow artifacts. The release
path creates a draft and attaches the same files. A person reviews and publishes that draft.
The draft job verifies all names and SHA-256 digests after upload. It removes interrupted
uploads in GitHub's `starter` state. If the job fails, rerun only the failed job with the
original artifacts, or delete the draft and start over. An existing published release blocks
draft uploads.

| System | Runners | Downloads |
| --- | --- | --- |
| Windows | x64 and ARM64 | One executable with a companion notices ZIP, and a self-contained folder ZIP |
| macOS | ARM64 | ZIP with the application bundle and its notices |
| Linux | x64 and ARM64 | tar.gz, AppImage and zsync metadata, Flatpak bundle, Debian package and RPM |

The MSIX recipe and test remain available. The release does not include MSIX or submit to an app
store. The Windows downloads have no trusted publisher. The Flatpak manifest is for builds
by this project.

## macOS signing and notarization

1. On a trusted Mac, open Keychain Access and request a certificate from a certificate
   authority with Certificate Assistant. Save the request to disk. In the Apple Developer
   account, open **Certificates, Identifiers & Profiles**, create a **Developer ID
   Application** certificate, and upload the request. Import the downloaded certificate
   into the same keychain as its private key. Under **My Certificates**, export the
   identity as a password-protected `.p12`. Record the expiration date.
   [Apple Developer ID](https://developer.apple.com/developer-id/)
2. In App Store Connect, open **Users and Access**, then **Integrations** and
   **App Store Connect API**. Generate a team API key with the Developer role for
   notarization. Download the `.p8` at creation time and record its key ID and the team
   issuer ID. Store the export, password and key securely outside all checkouts.
   [Apple API keys](https://developer.apple.com/documentation/appstoreconnectapi/creating-api-keys-for-app-store-connect-api/)
3. Under **Settings**, then **Secrets and variables**, then **Actions**, add the five
   repository secrets below. On a Mac, `base64 -i certificate.p12 -o certificate.p12.b64`
   creates the value for `AOW_MACOS_CERTIFICATE`. Treat the encoded file like the original.

   | Secret | Value |
   | --- | --- |
   | `AOW_MACOS_CERTIFICATE` | Base64 of the `.p12` export |
   | `AOW_MACOS_CERTIFICATE_PASSWORD` | Password set during the export |
   | `AOW_MACOS_API_KEY` | Full text of the `.p8` file |
   | `AOW_MACOS_KEY_ID` | App Store Connect key ID |
   | `AOW_MACOS_ISSUER_ID` | App Store Connect issuer ID |

The tagged release job signs the native code and the app with the same identity, a trusted
timestamp and the hardened runtime. The game uses the JIT entitlement for .NET. Library
validation stays enabled. Native libraries live in Frameworks and managed files in Resources.
Relative links preserve the paths required by the .NET app host and runtime.
[Apple bundle layout](https://developer.apple.com/documentation/xcode/embedding-nonstandard-code-structures-in-a-bundle)

The job submits a ZIP, staples the ticket to the app, validates the
ticket and checks Gatekeeper before creating the final ZIP. A refusal prints the submission
log. A timeout asks the maintainer to rerun only the failed build job. Branch and manual dry
runs use an ad hoc signature. A tagged job with all five secrets absent also uses an ad hoc
signature. A partial configuration fails with the missing names.
[Apple notarization](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution/)

Before the certificate expires, obtain a replacement and update the certificate and password
secrets together. If the API key leaks, revoke it in App Store Connect and replace the API
key and key ID. If the certificate private key leaks, contact Apple to revoke the certificate
and any affected notarization tickets, then replace the signing identity before publishing
again. Remove the exposed values from the repository secrets.
[Apple certificate support](https://developer.apple.com/support/certificates/)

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

The notices step walks the published dependency manifest. It copies package license and
notice files, including the license file named in the package manifest. It takes SDL's
license from the revision pinned by SDL3-CS. ZIP, tar.gz, Flatpak, Debian and RPM packages
carry the notices for their payload. RPM marks these files as licenses. The macOS app has
them under `Contents/Resources/Licenses`. The stand-alone Windows executable has a companion
notices ZIP. Debian and RPM packages omit the native music notices because they use system
libopenmpt. The AppImage notices add the runtime and its linked libfuse, squashfuse, musl,
zstd, zlib and mimalloc notices. Each index lists the components in that format.

Both AppImages use the type-2 runtime from release `20251108`. The build checks the SHA-256
for each architecture and passes that runtime to appimagetool.
`OpenAoW-VERSION-third-party-sources.tar.gz` is shared by all formats. It contains exact
source archives for the resolved NuGet packages and SDL, the four vcpkg music source archives
with matching digests, their ports and codec-free overlay, the Debian GCC sources, and the
pinned AppImage runtime, linked library sources and build recipes. `SOURCES.txt` lists the
inputs and the commands for rebuilding the runtime with a modified libfuse. The release tag
supplies the game source.

The release checks SDL in the native process, loads the exact packaged libopenmpt library,
and checks the Windows extraction cache. It builds AppImages for both architectures and runs
the SDL check with FUSE and extraction. The Debian 11 build container supplies the Linux music
library. It links libstdc++ and libgcc statically to keep the package's system library
requirements at the versions used by .NET and SDL. The Linux check reads versioned imports
from all shipped ELF inputs, including `createdump`, nested files, the bundled music library
and the AppImage runtime. The AppImage
and tar.gz also run the game resolver's bundled music check in Debian 12. A local HTTP
server with range support supplies the zsync update. The Debian and Fedora probes run the
player setup below and upgrade using signed metadata and a disposable key.

## Linux update repositories

GitHub Pages holds a flat APT index and both architecture packages for the newest two stable
versions. APT resolves package filenames relative to the repository. Pages also holds dnf
metadata for the newest stable version. Its RPM records point to the packages in GitHub
Releases. The repo file enables metadata signature checking. The signed metadata binds the
RPM hashes. The RPM files themselves carry no separate package signature.

Publishing, withdrawing or deleting a release rebuilds the indexes. Use **Run workflow** on
the default branch with `rebuild_indexes` selected to rebuild them manually. The newest
stable version needs all four Debian and RPM files. The job reports and skips an older
incomplete version. If no stable releases remain, Pages serves an empty download page.

### Player setup

Use these commands after the maintainer announces the repository and publishes its complete
key fingerprint via a trusted channel. Run the common commands first, then the section for
your package manager. The common commands prompt for the trusted fingerprint.

```sh
set -e
base=https://int19h.github.io/open-aow
setup=$(mktemp -d)
fingerprint=${OPENAOW_REPOSITORY_FINGERPRINT:-}
if [ -z "$fingerprint" ]; then
  printf 'Enter the trusted OpenAoW repository fingerprint: '
  read -r fingerprint
fi
curl -fsSL "$base/openaow.asc" -o "$setup/openaow.asc"
gpg --batch --with-colons --show-keys "$setup/openaow.asc" > "$setup/key-details"
actual=$(awk -F: '$1 == "pub" { primary=1 } $1 == "fpr" && primary { print $10; primary=0 }' "$setup/key-details")
if [ -z "$fingerprint" ] || [ "$actual" != "$fingerprint" ]; then
  printf '%s\n' 'OpenAoW repository key fingerprint does not match.' >&2
  exit 1
fi
```

For APT, install the verified keyring and the source configuration.

```sh
cat > "$setup/openaow.sources" <<EOF
Types: deb
URIs: $base/apt/
Suites: ./
Signed-By: /usr/share/keyrings/openaow.gpg
EOF
gpg --batch --output "$setup/openaow.gpg" --dearmor "$setup/openaow.asc"
sudo install -m 0644 "$setup/openaow.gpg" /usr/share/keyrings/openaow.gpg
sudo install -m 0644 "$setup/openaow.sources" /etc/apt/sources.list.d/openaow.sources
sudo apt-get update
sudo apt-get install openaow
```

For DNF, install the verified key locally and point the repository configuration at it.

```sh
cat > "$setup/openaow.repo" <<EOF
[openaow]
name=OpenAoW
baseurl=$base/rpm/
enabled=1
gpgcheck=0
repo_gpgcheck=1
gpgkey=file:///etc/pki/rpm-gpg/RPM-GPG-KEY-OpenAoW
EOF
sudo install -m 0644 "$setup/openaow.asc" /etc/pki/rpm-gpg/RPM-GPG-KEY-OpenAoW
sudo install -m 0644 "$setup/openaow.repo" /etc/yum.repos.d/openaow.repo
sudo dnf --refresh makecache
sudo dnf install openaow
```

Install updates with `sudo apt-get update && sudo apt-get install --only-upgrade openaow` or
`sudo dnf --refresh upgrade openaow`.

### Maintainer setup

Enable GitHub Actions as the Pages source. Create a dedicated signing key in a fresh keyring
on a trusted machine. Keep the keyring and exports outside the checkout. Retain an offline
backup and publish the full fingerprint in trusted project documentation.

```sh
umask 077
export GNUPGHOME=$(mktemp -d)
gpg --batch --pinentry-mode loopback --passphrase '' \
  --quick-generate-key 'OpenAoW package repository' ed25519 sign 2y
fingerprint=$(gpg --batch --with-colons --fingerprint 'OpenAoW package repository' |
  awk -F: '$1 == "fpr" { print $10; exit }')
printf '%s\n' "$fingerprint"
gpg --armor --export "$fingerprint" > openaow.asc
gpg --armor --export-secret-keys "$fingerprint" > openaow-ci-private.asc
```

Put the private export in the repository Actions secret `AOW_REPOSITORY_GPG_KEY`. The
empty passphrase permits unattended signing. With a stable release and no secret, the
workflow reports the missing secret and skips signing.

Before the two-year expiration, reopen the retained keyring and run the following commands
with its fingerprint set. Replace the Actions secret, update the offline backup and rebuild
the indexes. Tell players to repeat key setup to install the renewed public certificate.

```sh
gpg --quick-set-expire "$fingerprint" 2y
gpg --armor --export "$fingerprint" > openaow.asc
gpg --armor --export-secret-keys "$fingerprint" > openaow-ci-private.asc
```

If the key is lost, restore the offline copy. If recovery fails or the key is compromised,
publish a new trusted fingerprint, replace the secret and rebuild. Tell players to remove
trust in the old certificate and repeat key setup with the replacement.

AppImage uses GitHub Releases zsync information with a separate asset pattern for each
architecture. Keep the matching `.zsync` file beside its image. Flatpak downloads install
directly as bundles. A separate Flatpak repository remains a future option. The other
standalone downloads use release notices and manual replacement.
