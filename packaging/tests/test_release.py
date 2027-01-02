import io
import json
import runpy
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from native_music import codec_free_cmake
from notices import collect, libraries
from release_desktop import check_music
from release_version import version_from
from repository import release_packages, select_releases


class ReleaseVersionTests(unittest.TestCase):
    def read(self, xml, tag=None):
        with patch("builtins.open", return_value=io.BytesIO(xml.encode())):
            return version_from("Directory.Build.props", tag)

    def test_version_matches_tag(self):
        xml = "<Project><PropertyGroup><Version>0.12.3</Version></PropertyGroup></Project>"
        self.assertEqual("0.12.3", self.read(xml, "v0.12.3"))
        with self.assertRaisesRegex(ValueError, "Release tag"):
            self.read(xml, "v0.2.3")

    def test_rejects_ambiguous_or_non_numeric_versions(self):
        for content in ("", "<Version>01.2.3</Version>", "<Version>1.2.3-rc.1</Version>",
                        "<Version>1.2.3</Version><Version>1.2.4</Version>"):
            with self.subTest(content=content), self.assertRaises(ValueError):
                self.read(f"<Project><PropertyGroup>{content}</PropertyGroup></Project>")


class RepositoryTests(unittest.TestCase):
    def test_retains_two_highest_stable_versions(self):
        def release(tag, *, draft=False, prerelease=False):
            return {"tag_name": tag, "draft": draft, "prerelease": prerelease}

        releases = [release("v1.2.1"), release("v1.11.0"), release("v1.2.7"),
                    release("v2.0.0", draft=True), release("v1.99.0", prerelease=True),
                    release("v3.0.0-rc.1"), release("4.0.0")]
        self.assertEqual(["v1.11.0", "v1.2.7"], [item["tag_name"] for item in select_releases(releases)])

    def test_release_packages_expect_both_architectures_and_canonical_urls(self):
        prefix = "https://github.com/owner/project/releases/download/v0.1.0/"
        names = ("openaow_0.1.0-1_amd64.deb", "openaow_0.1.0-1_arm64.deb",
                 "openaow-0.1.0-1.fc44.x86_64.rpm", "openaow-0.1.0-1.aarch64.rpm")
        release = {"tag_name": "v0.1.0", "assets": [
            {"name": name, "browser_download_url": prefix + name} for name in names
        ]}
        suffixes = {"deb": ("amd64", "arm64"), "rpm": ("x86_64", "aarch64")}
        self.assertEqual(list(names), [item[1] for item in release_packages(release, "owner/project", suffixes)])
        release["assets"][-1]["browser_download_url"] = "https://example.invalid/"
        with self.assertRaisesRegex(ValueError, "aarch64"):
            list(release_packages(release, "owner/project", suffixes))
        release["assets"].pop()
        with self.assertRaisesRegex(ValueError, "aarch64"):
            list(release_packages(release, "owner/project", suffixes))


class MusicPortTests(unittest.TestCase):
    def test_missing_library_fails_the_release_check(self):
        with patch.object(Path, "is_file", return_value=False), self.assertRaises(FileNotFoundError):
            check_music(Path("libopenmpt.so"))

    def test_removes_all_mpg123_references(self):
        source = ("find_package(mpg123 CONFIG REQUIRED)\n"
                  "-DMPT_WITH_MPG123 -DMPT_WITH_OGG\n"
                  "    MPG123::libmpg123\n"
                  'set(LIBOPENMPT_REQUIRES_PRIVATE "zlib vorbis libmpg123")\n'
                  "find_dependency(mpg123 CONFIG)\n")
        self.assertEqual('-DMPT_WITH_OGG\nset(LIBOPENMPT_REQUIRES_PRIVATE "zlib vorbis")\n',
                         codec_free_cmake(source))
        with self.assertRaisesRegex(ValueError, "port changed"):
            codec_free_cmake(source.replace("MPG123::libmpg123", "mpg123"))


class NoticeTests(unittest.TestCase):
    def test_uses_packages_and_runtime_pack_but_excludes_projects(self):
        deps = {"libraries": {"Aow.Platform/0.1.0": {"type": "project"},
                              "ppy.SDL3-CS/2026.1002.1": {"type": "package"},
                              "runtimepack.Microsoft.NETCore.App.Runtime.linux-x64/11.0.0": {"type": "runtimepack"}}}
        self.assertEqual([("ppy.sdl3-cs", "2026.1002.1"),
                          ("microsoft.netcore.app.runtime.linux-x64", "11.0.0")], list(libraries(deps)))

    def test_collect_gets_sdl_license_from_package_source_without_reading_a_binary(self):
        root = Path(tempfile.mkdtemp(prefix="openaow-notices-test-"))
        publish = root / "publish"
        publish.mkdir()
        version = "2026.1002.1"
        binding_revision = "442a5a2346600f574f654e95a12d6bf4305a4732"
        sdl_revision = "ea7a2dabfd1ab6b0a5720568ffd207f5825e47f1"
        (publish / "libSDL3.so").write_bytes(b"Native asset without a revision string.")
        (publish / "OpenAoW.deps.json").write_text(json.dumps({
            "libraries": {f"ppy.SDL3-CS/{version}": {"type": "package"}}
        }), encoding="utf-8")
        packages = root / "packages"
        package = packages / "ppy.sdl3-cs" / version
        package.mkdir(parents=True)
        (package / "ppy.sdl3-cs.nuspec").write_text(f"""<package><metadata>
<license type="expression">MIT</license>
<repository url="https://github.com/ppy/SDL3-CS" commit="{binding_revision}" />
</metadata></package>
""", encoding="utf-8")
        responses = {
            f"https://raw.githubusercontent.com/ppy/SDL3-CS/{binding_revision}/LICENCE": b"Binding license",
            f"https://api.github.com/repos/ppy/SDL3-CS/contents/External/SDL?ref={binding_revision}":
                json.dumps({"submodule_git_url": "https://github.com/libsdl-org/SDL", "sha": sdl_revision}).encode(),
            f"https://raw.githubusercontent.com/libsdl-org/SDL/{sdl_revision}/LICENSE.txt": b"SDL license",
        }
        output = root / "notices"
        with patch("notices.urlopen", side_effect=lambda url, **_: io.BytesIO(responses[url])):
            collect(publish, packages, output)
        self.assertEqual(b"SDL license", (output / "ppy.sdl3-cs/SDL-LICENSE.txt").read_bytes())
        self.assertIn(f"https://github.com/libsdl-org/SDL/tree/{sdl_revision}",
                      (output / "components.txt").read_text(encoding="utf-8"))


class LinuxIconTests(unittest.TestCase):
    def test_only_flatpak_omits_the_1024_pixel_icon(self):
        script = Path(__file__).resolve().parents[1] / "package-linux.py"
        recipe = runpy.run_path(str(script))
        app_id = recipe["APP_ID"]
        root = Path(tempfile.mkdtemp(prefix="openaow-icons-test-"))
        publish = root / "publish"
        notices = root / "notices"
        notices.mkdir()
        (notices / "copyright").write_bytes(b"Copyright")
        (publish / "icons").mkdir(parents=True)
        (publish / f"{app_id}.desktop").write_bytes(b"[Desktop Entry]\n")
        for edge in (256, 512, 1024):
            icon = Path("hicolor") / f"{edge}x{edge}" / "apps" / f"{app_id}.png"
            source = publish / "icons" / icon
            source.parent.mkdir(parents=True)
            source.write_bytes(str(edge).encode("ascii"))

        for package_format in ("flatpak", "appimage", "deb", "rpm"):
            with self.subTest(package_format=package_format):
                output = root / package_format
                prefix = "app" if package_format == "flatpak" else "usr"
                args = SimpleNamespace(publish=publish, notices=notices, music=None, format=package_format)
                with patch.object(Path, "symlink_to"):
                    recipe["stage"](args, output, prefix)
                images = (output / prefix / "share/icons/hicolor").glob("*/apps/*.png")
                edges = {int(path.read_bytes()) for path in images}
                self.assertEqual({256, 512} if package_format == "flatpak" else {256, 512, 1024}, edges)
