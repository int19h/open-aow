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

`.github/workflows/release.yml` creates a draft on a matching `v*` tag. Manual runs offer
**dry run** by default, **draft** on the matching tag, and **rebuild the live package site**.
A push of packaging changes to `impl/pack` runs the dry path. A dry run retains the downloads
and `SHA256SUMS` as workflow artifacts. A draft attaches the same files and records the Mac
signing outcome in the release notes. A person reviews and publishes that draft. Dry runs and
live package site deployments have independent concurrency groups.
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

The job submits a ZIP and prints Apple's submission ID before waiting. It staples the accepted
ticket to the app, repacks it and checks the extracted final ZIP. A refusal attempts to print
the Apple log. After a timeout, look up the printed ID with `notarytool info` or `notarytool log`
using the team's credentials. Use `notarytool history` if there is no ID. Rerunning the failed
build job starts a new submission. Branch and manual dry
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
`OpenAoW-VERSION-third-party-sources.tar.gz` contains libfuse under LGPL 2.1 and the MIT
type-2 runtime source and build recipe needed to relink it. `SOURCES.txt` names each entry,
its license and its purpose. Add a local libfuse patch after `mount.c.diff` and before Meson in
the runtime's `scripts/common/install-dependencies.sh`. Run the Alpine build and AppImage
repack commands in `SOURCES.txt`. The release tag supplies the GPL game source. Permissively
licensed libraries and the GCC runtime with its exception carry their notices in the packages.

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

Publishing, withdrawing or deleting a release rebuilds the indexes. Choose **rebuild the
live package site** on the default branch after changing individual release assets. The newest
stable version needs all four Debian and RPM files and its corresponding source archive.
The job reports and skips an incomplete older version. When no stable releases remain, the
site keeps signed, empty APT and DNF metadata. Installed versions stay in place. If a refresh
fails, the previous deployment remains live. Restore the key or repair the newest release,
rerun the live rebuild and check the site.

### Player setup

Use this block after the maintainer announces the repository and gives you the full fingerprint
through trusted project documentation. Run it in a terminal with curl, GnuPG, sudo and the
usual shell tools. Paste the fingerprint with or without spaces. For DNF, accept the metadata
key prompt only if it shows that same fingerprint.

```sh
sh -eu <<'OPENAOW_SETUP'
base=https://int19h.github.io/open-aow
setup=$(mktemp -d)
printf 'Enter apt or dnf: '
IFS= read -r manager </dev/tty
printf 'Enter the trusted OpenAoW repository fingerprint: '
IFS= read -r fingerprint </dev/tty
fingerprint=$(printf '%s' "$fingerprint" | tr -d '[:space:]' | tr '[:lower:]' '[:upper:]')
curl -fsSL "$base/openaow.asc" -o "$setup/openaow.asc"
gpg --batch --with-colons --show-keys "$setup/openaow.asc" > "$setup/key-details"
actual=$(awk -F: '$1 == "pub" { primary=1 } $1 == "fpr" && primary { print $10; primary=0 }' "$setup/key-details")
if [ -z "$fingerprint" ] || [ "$actual" != "$fingerprint" ]; then
  printf '%s\n' 'OpenAoW repository key fingerprint does not match.' >&2
  exit 1
fi
case "$manager" in
apt)
cat > "$setup/wanted" <<EOF
Types: deb
URIs: $base/apt/
Suites: ./
Signed-By: /usr/share/keyrings/openaow.gpg
EOF
curl -fsSL "$base/openaow.sources" -o "$setup/openaow.sources"
cmp "$setup/wanted" "$setup/openaow.sources"
gpg --batch --output "$setup/openaow.gpg" --dearmor "$setup/openaow.asc"
sudo install -m 0644 "$setup/openaow.gpg" /usr/share/keyrings/openaow.gpg
sudo install -m 0644 "$setup/openaow.sources" /etc/apt/sources.list.d/openaow.sources
sudo apt-get update
sudo apt-get install openaow </dev/tty
;;
dnf)
key_version=$(sha256sum "$setup/openaow.asc" | awk '{print $1}')
cat > "$setup/wanted" <<EOF
[openaow-$key_version]
name=OpenAoW
baseurl=$base/rpm/
enabled=1
gpgcheck=0
repo_gpgcheck=1
gpgkey=file:///etc/pki/rpm-gpg/RPM-GPG-KEY-OpenAoW
EOF
curl -fsSL "$base/openaow.repo" -o "$setup/openaow.repo"
cmp "$setup/wanted" "$setup/openaow.repo"
sudo install -m 0644 "$setup/openaow.asc" /etc/pki/rpm-gpg/RPM-GPG-KEY-OpenAoW
sudo install -m 0644 "$setup/openaow.repo" /etc/yum.repos.d/openaow.repo
sudo dnf --refresh makecache </dev/tty
sudo dnf install openaow </dev/tty
;;
*) printf '%s\n' 'Enter apt or dnf.' >&2
   exit 1
;;
esac
OPENAOW_SETUP
```

Install updates with `sudo apt-get update && sudo apt-get install --only-upgrade openaow` or
`sudo dnf --refresh upgrade openaow`.

To disable the source, move its configuration out of the active directory.

```sh
# APT
sudo mv /etc/apt/sources.list.d/openaow.sources /etc/apt/openaow.sources.disabled
# DNF
sudo mv /etc/yum.repos.d/openaow.repo /etc/openaow.repo.disabled
```

### Maintainer setup

Enable GitHub Actions as the Pages source. On a trusted machine use a dedicated keyring
outside the checkout. Keep an offline backup and publish the complete fingerprint in
trusted project documentation.

```sh
umask 077
export GNUPGHOME="$PWD/openaow-signing"
mkdir -m 700 "$GNUPGHOME"
gpg --batch --pinentry-mode loopback --passphrase '' \
  --quick-generate-key 'OpenAoW package repository' ed25519 sign 2y
gpg --fingerprint 'OpenAoW package repository'
gpg --armor --export-secret-keys 'OpenAoW package repository' > openaow-ci-private.asc
```

Set `AOW_REPOSITORY_GPG_KEY` to the private export. The empty passphrase permits CI signing.
Before expiry, set `GNUPGHOME` to the saved keyring's absolute path and find its fingerprint
with `gpg --fingerprint`. Run `gpg --quick-set-expire FINGERPRINT 2y`, re-export the secret,
replace the Actions secret, update the backup and rebuild the live site. Tell players to
repeat setup. The DNF repository ID follows the verified certificate bytes, so a renewed or
replacement certificate gets its own metadata trust store.

If recovery from the offline copy fails or the key is compromised, ask players to disable
the old source. Generate a replacement, publish its fingerprint, replace the Actions secret
and rebuild. Players restore trust by repeating setup with the new fingerprint.

## Rehearsal before the first release

Use an isolated GitHub repository with the reviewed workflow on its default branch.
Point rehearsal clients at the isolated site and keep the production repository untouched.

| Step | What to look at | How to undo it |
| --- | --- | --- |
| Push the matching version tag with the repository prepared for drafts. | The five builds and the final archive checks pass. The job creates a draft with `SHA256SUMS`, the source archive and the correct Mac signing statement. | Delete the unpublished rehearsal draft and rehearsal tag. |
| Remove one asset from the rehearsal draft and rerun only the draft job with its original artifacts. | The job restores that asset, preserves the others and verifies every digest. Test interrupted uploads with the starter-asset fixture. | Delete the rehearsal draft and retain the job log. |
| Configure the five Apple secrets in the isolated repository before a tagged run. | Record the Apple submission ID. Check the extracted ZIP for its ticket, Gatekeeper assessment and a first launch on Apple silicon. | Delete the rehearsal draft and remove its secrets. Look up a pending submission by ID. |
| Manually publish the rehearsal release, set up both package managers and then withdraw the release. | Human publication triggers Pages. Clients install and upgrade at one URL. After withdrawal they refresh signed empty indexes and keep installed packages. | Disable the rehearsal sources on both clients and remove the rehearsal publication and site. |
| Select **rebuild the live package site** for the isolated repository. Test a missing source asset and a missing key, then restore them. | Both failures keep the previous deployment. A successful refresh updates the site and its public key and links. Verify the trusted fingerprint before announcing the live repository. | Restore the last complete rehearsal release and key, or disable the rehearsal site. |
