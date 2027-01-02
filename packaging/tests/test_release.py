import io
import json
import runpy
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
from urllib.error import HTTPError

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from native_music import codec_free_cmake
from checksums import expected_assets, write_checksums
from github import read_api
from linux_abi import imports, verify
from macos_release import SECRET_NAMES, developer_release, finish as finish_mac, notarize
from notices import collect, libraries
from release_desktop import check_music
from release_version import version_from
from repository import pages, release_packages, repository_releases, select_releases
from verify_assets import architecture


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


class MacSigningTests(unittest.TestCase):
    def test_partial_credentials_fail_before_signing(self):
        with patch.dict("os.environ", {SECRET_NAMES[0]: "fixture"}, clear=True):
            with patch("macos_release.sign") as sign:
                with self.assertRaises(ValueError) as error:
                    finish_mac(Path("work"), Path("output.zip"))
        self.assertEqual(str(error.exception), "Missing macOS signing secrets: " + ", ".join(SECRET_NAMES[1:]))
        sign.assert_not_called()

    def test_unconfigured_build_uses_ad_hoc_signing(self):
        with tempfile.TemporaryDirectory() as scratch:
            work = Path(scratch)
            with (patch.dict("os.environ", {}, clear=True), patch("macos_release.sign") as sign,
                  patch("macos_release.smoke") as smoke, patch("macos_release.run") as run,
                  patch("macos_release.zip_bundle") as archive, patch("builtins.print")):
                finish_mac(work, Path("output.zip"))
            sign.assert_called_once_with(work / "folder/OpenAoW.app", "-")
            archive.assert_called_once_with(work / "folder/OpenAoW.app", Path("output.zip"))
            run.assert_any_call("ditto", "-x", "-k", Path("output.zip"), work / "final-mac")
            self.assertEqual(smoke.call_args.args[0], work / "final-mac/OpenAoW.app/Contents/MacOS/OpenAoW")
            self.assertEqual((work / "macos-signing.txt").read_text().strip(), "ad-hoc")

    def test_wait_timeout_and_missing_log_keep_submission_id_and_status(self):
        reference = "01234567-0123-0123-0123-0123456789ab"
        for status in ("timed out", "Invalid"):
            with (self.subTest(status=status), patch("macos_release.zip_bundle"),
                  patch("macos_release.notary_response", side_effect=[({"id": reference}, 0), ({"status": status}, 1)]),
                  patch("macos_release.checked", side_effect=ValueError("log failed")) as log,
                  patch("builtins.print") as printed):
                with self.assertRaisesRegex(ValueError, f"{reference} returned {status}"):
                    notarize(Path("bundle"), Path("scratch"), [])
                printed.assert_any_call(f"Apple notarization submission ID: {reference}", flush=True)
                self.assertEqual(log.called, status == "Invalid")

    def test_keychain_cleanup_failure_keeps_the_notarization_failure(self):
        def security(*args):
            if args[1] == "create-keychain":
                args[-1].touch()
            elif args[1] == "find-identity":
                return '  1) ' + "A" * 40 + ' "Developer ID Application: Fixture"'
            elif args[1] == "delete-keychain":
                raise ValueError("cleanup failed")
            return ""

        with (patch("macos_release.checked", side_effect=security), patch("macos_release.sign"),
              patch("macos_release.notarize", side_effect=ValueError("original rejection")),
              patch("builtins.print") as printed):
            with self.assertRaisesRegex(ValueError, "original rejection"):
                developer_release(Path("bundle"), ["Zml4dHVyZQ==", "fixture", "fixture", "fixture", "fixture"])
        printed.assert_any_call("::warning::The temporary signing keychain cleanup failed.", flush=True)

class RepositoryTests(unittest.TestCase):
    def test_sorts_all_stable_versions(self):
        def release(tag, *, draft=False, prerelease=False):
            return {"tag_name": tag, "draft": draft, "prerelease": prerelease}

        releases = [release("v1.2.1"), release("v1.11.0"), release("v1.2.7"),
                    release("v2.0.0", draft=True), release("v1.99.0", prerelease=True),
                    release("v3.0.0-rc.1"), release("4.0.0")]
        self.assertEqual(["v1.11.0", "v1.2.7", "v1.2.1"], [item["tag_name"] for item in select_releases(releases)])

    def test_requires_newest_and_skips_older_incomplete_release(self):
        def release(version, complete=True):
            prefix = f"https://github.com/owner/project/releases/download/v{version}/"
            return {"tag_name": f"v{version}", "assets": [
                {"name": name, "browser_download_url": prefix + name}
                for name in sorted(expected_assets(version)) if complete
            ]}

        releases = [release("1.2.3"), release("1.2.2", complete=False), release("1.2.1")]
        with patch("builtins.print") as notice:
            self.assertEqual(["v1.2.3", "v1.2.1"],
                             [tag for tag, _ in repository_releases(releases, "owner/project")])
        self.assertIn("Skipping incomplete older release v1.2.2", notice.call_args.args[0])
        with self.assertRaisesRegex(ValueError, "Newest published release is incomplete"):
            list(repository_releases(releases[1:], "owner/project"))

    def test_no_stable_release_builds_both_empty_indexes(self):
        root = Path(tempfile.mkdtemp(prefix="openaow-empty-index-"))
        with (patch("repository.read_api", return_value=([], {})), patch("repository.apt_index") as apt,
              patch("repository.rpm_index") as rpm,
              patch("repository.public_key", side_effect=lambda path: path.write_text("public")),
              patch("repository.subprocess.check_output", return_value="fpr:::::::::FIXTURE:\n")):
            pages("owner/project", root / "site", root / "work")
        apt.assert_called_once_with(root / "site/apt")
        rpm.assert_called_once_with(root / "site/rpm", root / "work", None)
        self.assertFalse(list((root / "site/apt/pool").iterdir()))
        self.assertFalse(list((root / "work").iterdir()))
        self.assertIn("Both package indexes are empty", (root / "site/index.html").read_text())

    def test_release_packages_expect_both_architectures_and_canonical_urls(self):
        prefix = "https://github.com/owner/project/releases/download/v0.1.0/"
        names = ("openaow_0.1.0-1_amd64.deb", "openaow_0.1.0-1_arm64.deb",
                 "openaow-0.1.0-1.x86_64.rpm", "openaow-0.1.0-1.aarch64.rpm")
        source = "OpenAoW-0.1.0-third-party-sources.tar.gz"
        release = {"tag_name": "v0.1.0", "assets": [
            {"name": source, "browser_download_url": prefix + source},
            *[
            {"name": name, "browser_download_url": prefix + name} for name in names
            ],
        ]}
        suffixes = {"deb": ("amd64", "arm64"), "rpm": ("x86_64", "aarch64")}
        self.assertEqual(list(names), [item[1] for item in release_packages(release, "owner/project", suffixes)])
        release["assets"][0]["size"] = 0
        with self.assertRaisesRegex(ValueError, "third-party-sources"):
            list(release_packages(release, "owner/project", suffixes))
        release["assets"][0]["size"] = 1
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
        submodule = {"submodule_git_url": "https://github.com/libsdl-org/SDL", "sha": sdl_revision}
        with (patch("notices.urlopen", side_effect=lambda url, **_: io.BytesIO(responses[url])),
              patch("notices.read_api", return_value=(submodule, {}))):
            collect(publish, packages, output)
        self.assertEqual(b"SDL license", (output / "ppy.sdl3-cs/SDL-LICENSE.txt").read_bytes())
        self.assertIn(f"https://github.com/libsdl-org/SDL/tree/{sdl_revision}",
                      (output / "components.txt").read_text(encoding="utf-8"))

    def test_manifest_declared_license_can_be_nested_and_needs_no_repository(self):
        root = Path(tempfile.mkdtemp(prefix="openaow-declared-license-"))
        (root / "OpenAoW.deps.json").write_text('{"libraries":{"test.package/1.2.3":{"type":"package"}}}')
        package = root / "packages/test.package/1.2.3"
        (package / "docs").mkdir(parents=True)
        (package / "test.package.nuspec").write_text(
            '<package><metadata><license type="file">docs/Terms.txt</license></metadata></package>')
        with self.assertRaisesRegex(ValueError, "test.package 1.2.3: missing declared license file docs/Terms.txt"):
            collect(root, root / "packages", root / "broken")
        (package / "docs/Terms.txt").write_text("Terms")
        collect(root, root / "packages", root / "notices")
        self.assertEqual("Terms", (root / "notices/test.package/Terms.txt").read_text())


class ReleaseInventoryTests(unittest.TestCase):
    def test_same_count_with_wrong_version_is_rejected(self):
        root = Path(tempfile.mkdtemp(prefix="openaow-assets-"))
        names = expected_assets("1.2.3")
        self.assertEqual(20, len(names))
        for name in names:
            (root / name).write_bytes(b"fixture")
        file = root / "openaow_1.2.3-1_amd64.deb"
        file.rename(root / "openaow_1.2.0-1_amd64.deb")
        with self.assertRaisesRegex(ValueError, "Missing.*1.2.3.*Extra.*1.2.0"):
            write_checksums(root, "1.2.3")
        (root / "openaow_1.2.0-1_amd64.deb").rename(file)
        file.write_bytes(b"")
        with self.assertRaisesRegex(ValueError, "Empty release assets.*amd64"):
            write_checksums(root, "1.2.3")
        file.write_bytes(b"fixture")
        write_checksums(root, "1.2.3")
        self.assertEqual(20, len((root / "SHA256SUMS").read_text().splitlines()))

    def test_wrong_architecture_fails_for_the_final_program(self):
        header = b"\x7fELF\x02\x01" + bytes(12) + b"\xb7\x00"
        architecture(header, "ELF", "arm64", "final AppImage")
        with self.assertRaisesRegex(ValueError, "final AppImage: expected an x64 ELF"):
            architecture(header, "ELF", "x64", "final AppImage")


class GithubTests(unittest.TestCase):
    def test_uses_token_and_retries_rate_limit_once(self):
        response = io.BytesIO(b'{"ok": true}')
        response.headers = {}
        url = "https://api.github.com/repos/owner/project/releases"
        with (patch.dict("os.environ", {"GITHUB_TOKEN": "fixture-token"}),
              patch("github.urlopen", side_effect=[HTTPError(url, 403, "rate limit", {}, None), response]) as opened,
              patch("github.time.sleep") as delay):
            self.assertEqual(({"ok": True}, {}), read_api(url))
        self.assertEqual(2, opened.call_count)
        delay.assert_called_once()
        self.assertEqual("Bearer fixture-token", opened.call_args.args[0].get_header("Authorization"))


class LinuxAbiTests(unittest.TestCase):
    def test_detects_new_imports_in_nested_elf_without_counting_exports(self):
        fixture = ("Version definition section '.gnu.version_d':\n  Name: GLIBC_9.9\n\n"
                   "Version needs section '.gnu.version_r':\n  Name: GLIBC_2.100\n")
        self.assertEqual([("GLIBC", "2.100")], list(imports(fixture)))
        root = Path(tempfile.mkdtemp(prefix="openaow-abi-"))
        (root / "nested").mkdir()
        (root / "nested/library").write_bytes(b"\x7fELF")
        with (patch("linux_abi.subprocess.check_output", return_value=fixture),
              self.assertRaisesRegex(ValueError, r"library: needs GLIBC_2\.100")):
            verify([root])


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
        (publish / "createdump").write_bytes(b"Executable")
        (publish / "createdump").chmod(0o755)
        (publish / "nested").mkdir()
        (publish / "nested/copyright").write_text("Retained dependency file")
        (publish / f"{app_id}.desktop").write_bytes(b"[Desktop Entry]\n")
        (publish / f"{app_id}.xml").write_bytes(b"<mime-info/>\n")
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
                self.assertEqual(b"<mime-info/>\n", (output / prefix / f"share/mime/packages/{app_id}.xml").read_bytes())
                library = output / prefix / "lib/openaow"
                self.assertFalse((library / f"{app_id}.xml").exists())
                self.assertEqual(b"Executable", (library / "createdump").read_bytes())
                self.assertEqual((publish / "createdump").stat().st_mode, (library / "createdump").stat().st_mode)
                self.assertTrue((library / "nested/copyright").is_file())
                self.assertEqual([output / prefix / "share/doc/openaow/OpenAoW-GPL-3.0.txt"],
                                 list(output.rglob("OpenAoW-GPL-3.0.txt")))
