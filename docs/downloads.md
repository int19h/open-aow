# Download OpenAoW

Download the build for your operating system and processor from the [latest release](https://github.com/int19h/open-aow/releases/latest).
Use `SHA256SUMS` to verify the download. Keep a copy of the original Age of Wonders installed
or ready to import. OpenAoW uses those files and does not include them.

Close the game before you update.

The release includes the corresponding third-party sources in
`OpenAoW-VERSION-third-party-sources.tar.gz`.

- **Windows** has a single executable and a folder ZIP for x64 and ARM64. A new build can
  show an unknown publisher or Windows SmartScreen prompt. Confirm the download and checksum
  before deciding whether to run it. If your setup prevents native extraction from temporary
  files, use the folder ZIP. The standalone executable has a companion notices ZIP.
- **Mac** has a ZIP for Apple silicon. Extract it and open OpenAoW. For a Developer ID
  signed and notarized build, macOS can show its usual first-launch confirmation. For an
  ad hoc build, Gatekeeper can block the first launch. If you trust the verified download,
  try opening it once and use **System Settings**, then **Privacy & Security**, then
  **Open Anyway** for this app. [Apple support](https://support.apple.com/en-us/102445)
- **Linux** has a tar.gz, AppImage, Flatpak bundle, Debian package and RPM for x64 and ARM64.
  An AppImage needs executable permission. On a system without FUSE run the image with
  `--appimage-extract-and-run`. To install the Flatpak download use
  `flatpak install --user ./OpenAoW-VERSION-linux-ARCH.flatpak`. Debian and Fedora users can
  install the matching download with their package manager. The tar.gz and AppImage
  need glibc 2.34 and libstdc++ with `GLIBCXX_3.4.22`, plus the .NET system dependencies
  such as ICU and OpenSSL. Debian 12 and Ubuntu 22.04 are the oldest Debian and Ubuntu LTS
  releases that meet these requirements. The release tests both formats on Debian 12.
  [Debian 12 glibc package](https://packages.debian.org/bookworm/libc6)
  · [Ubuntu 22.04 libstdc++](https://packages.ubuntu.com/jammy/libstdc%2B%2B6)
