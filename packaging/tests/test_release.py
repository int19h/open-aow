import io
import sys
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from native_music import codec_free_cmake
from notices import libraries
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
