# Desktop packages

Use the [packaging specification](../docs/specs/packaging.md) for the release workflow,
repository setup and distribution decisions. The commands here build individual packages.

Publish a clean self-contained folder for each architecture. The package
recipes consume this folder and a directory of license notices for the exact
libraries in it. The original Age of Wonders files stay outside the package.

```sh
dotnet publish src/Aow -c Release -r linux-x64 --self-contained true -p:DebugType=embedded -p:AowVcpkgTriplet=none -o publish-linux-x64
python3 packaging/package-linux.py deb --arch x64 --version 0.1.0 --publish publish-linux-x64 --notices notices --out output/deb
```

Run the Python script with `rpm` or `flatpak` to stage the same publish for those formats.
Use the pinned runtime for AppImage:

```sh
python3 packaging/appimage_runtime.py x86_64 runtime-x86_64
python3 packaging/package-linux.py appimage --arch x64 --version 0.1.0 --publish publish-linux-x64 --notices notices --music music/runtime/lib --runtime-file runtime-x86_64 --out output/appimage
```

Pair `linux-arm64` with `--arch arm64` and fetch `aarch64` as `runtime-aarch64`.
Use `dpkg-deb` on Debian or Ubuntu and `rpmbuild` on Fedora. Build on the
oldest distribution in the supported range and test the oldest and newest
targets. Set `SOURCE_DATE_EPOCH` when building a release and compare the
result from two clean build hosts before promising byte-identical packages.
The Debian notices directory supplies the `copyright` file. Debian and RPM
packages obtain the music libraries from the system. AppImage and Flatpak
accept a separately prepared native library directory through `--music`.
Build that directory for the correct architecture and platform baseline.
Include the exact bundled libraries and their notices before distribution.

To rebuild with changed libfuse, put your patch in the corresponding source archive's unpacked
type-2 runtime tree and apply it after `mount.c.diff` and before Meson in
`scripts/common/install-dependencies.sh`. Use the Alpine container, runtime build and
appimagetool commands in the archive's `SOURCES.txt` to rebuild and repack.

Use AppImage's `appimagetool` with `file`, `desktop-file-validate`,
`mksquashfs` and `zsyncmake` available. Upload the image and its matching
`.zsync` file together. The Flatpak output is a manifest and a payload
folder for a self-hosted build with the Freedesktop 25.08 runtime and SDK.
Run `flatpak-builder --repo=repo build io.github.int19h.OpenAoW.yml` from
the output directory. The manifest is for self-hosted builds.

Run `packaging/msix/build.ps1` in Windows PowerShell with the Windows SDK's
MakeAppx, clean win-x64 and win-arm64 publishes, the generated 256-pixel PNG
from the icon tool and the notices directory. It builds the two packages and
puts them in one unsigned bundle. The workflow tests this format with a disposable
certificate. It is outside the public release.

Run `python packaging/archive.py zip PUBLISH NOTICES NEW_OUTPUT` on Windows
or use `gztar` on Linux. The archive uses the output directory name as its
base name and includes the game's GPL text in `Licenses`. For macOS archive the signed application bundle with a tool that
preserves its metadata.

Desktop environments can display the packaged icon today. Use
`--game-root PATH` for a play test until the desktop adds a first-run picker.
To test SDL without game data, run `OpenAoW --verify-sdl --out LOG_DIRECTORY --mute`.

## File association hooks

Issue #820 gives the save extensions `.oasg` and `.oacg` and scenario
extension `.ohsm` to OpenAoW. Their original equivalents are `.asg`, `.acg`
and `.hsm`. Offer OpenAoW as an available handler for original extensions and
leave the user's defaults in place. Start with one file argument. On Linux add
shared-mime-info definitions and the corresponding desktop `MimeType` entries,
then change `Exec=OpenAoW` to `Exec=OpenAoW %f`. The Flatpak document portal
must grant the file at activation. On Windows add `windows.fileTypeAssociation`
extensions at the application node in the MSIX manifest, then verify the path
reaches the desktop host. In the archive formats registration is opt-in.
Enable the hooks when the desktop start handles maps as well as saves.
