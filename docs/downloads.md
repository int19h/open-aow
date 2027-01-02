# Download OpenAoW

Choose the file from the release you are viewing and download its `SHA256SUMS` from that
same release. Keep your original Age of Wonders files ready. Close the game before updating.

| System and processor | File to download | How to start |
| --- | --- | --- |
| Windows x64 or ARM64 | `OpenAoW-VERSION-win-ARCH.exe` or `OpenAoW-VERSION-win-ARCH.zip` | Run the downloaded EXE, or extract the ZIP and run `OpenAoW.exe` inside it. |
| macOS 15 or newer, Apple silicon | `OpenAoW-VERSION-osx-arm64.zip` | Extract it, move the whole `OpenAoW.app` to Applications, then open it. |
| Linux x64 or ARM64 | `OpenAoW-VERSION-MACHINE.AppImage` | Make it executable and run it. |
| Linux x64 or ARM64 | `OpenAoW-VERSION-linux-ARCH.tar.gz` | Extract it and run `OpenAoW/OpenAoW`. |
| Debian x64 or ARM64 | `openaow_VERSION-1_DEBARCH.deb` | Install with APT and open OpenAoW from the application menu. |
| Fedora x64 or ARM64 | `openaow-VERSION-1.MACHINE.rpm` | Install with DNF and open OpenAoW from the application menu. |
| Linux with Flatpak, x64 or ARM64 | `OpenAoW-VERSION-linux-ARCH.flatpak` | Install the bundle and launch OpenAoW from the application menu. |

For x64, use `x64` for ARCH, `x86_64` for MACHINE and `amd64` for DEBARCH.
For ARM64, use `arm64` for ARCH and DEBARCH and `aarch64` for MACHINE.
The `-notices.zip`, `-third-party-sources.tar.gz` and `.zsync` files accompany the
release. Choose the program file from the table to play.

## Windows

In PowerShell run `Get-FileHash -Algorithm SHA256 .\OpenAoW-VERSION-win-ARCH.exe` with
your downloaded filename. Compare the hash with its line in `SHA256SUMS`. Stop if they
differ. If Windows blocks temporary extraction from the single executable, use the folder ZIP.
Verify the download before proceeding through any SmartScreen prompt.

## Mac

In Terminal run `shasum -a 256 OpenAoW-VERSION-osx-arm64.zip` with your downloaded filename.
Compare the hash with its line in `SHA256SUMS` and stop if they differ.
The release notes identify the signing status. A Developer ID signed and notarized app
can show the usual first-launch confirmation. Investigate an unexpected Gatekeeper block.
For a verified download explicitly marked ad hoc, try opening the app. If macOS blocks it,
use **System Settings**, **Privacy & Security**, then **Open Anyway**.
[Apple support](https://support.apple.com/en-us/102445)

## Linux

In the download directory run `sha256sum --check --ignore-missing SHA256SUMS`.
Your chosen file must report `OK`. In these commands replace VERSION and the architecture
with the ones in your download.

```sh
chmod +x OpenAoW-VERSION-MACHINE.AppImage
./OpenAoW-VERSION-MACHINE.AppImage
# If FUSE is unavailable, use this launch command instead.
./OpenAoW-VERSION-MACHINE.AppImage --appimage-extract-and-run
```

```sh
tar -xzf OpenAoW-VERSION-linux-ARCH.tar.gz
./OpenAoW/OpenAoW
```

```sh
# Debian
sudo apt install ./openaow_VERSION-1_DEBARCH.deb
# Fedora
sudo dnf install ./openaow-VERSION-1.MACHINE.rpm
```

The tar.gz and AppImage need glibc 2.34, libstdc++ with `GLIBCXX_3.4.22`, ICU and OpenSSL.
Debian 12 and Ubuntu 22.04 LTS meet these requirements.
[Debian 12 glibc](https://packages.debian.org/bookworm/libc6)

For the Flatpak bundle, install [Flatpak](https://flatpak.org/setup/) and follow its setup
instructions for your distribution. If prompted, allow it to download the matching runtime.

```sh
flatpak install --user ./OpenAoW-VERSION-linux-ARCH.flatpak
flatpak run io.github.int19h.OpenAoW
```

Once the project announces its signed package repository, follow the
[repository setup instructions](specs/packaging.md#player-setup) to receive updates through APT or DNF.
