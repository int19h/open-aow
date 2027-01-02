"""Sign, check and archive a macOS release bundle."""

import argparse
import base64
import json
import os
import re
import secrets
import subprocess
import tempfile
from pathlib import Path

from release_desktop import smoke


SECRET_NAMES = (
    "AOW_MACOS_CERTIFICATE", "AOW_MACOS_CERTIFICATE_PASSWORD", "AOW_MACOS_API_KEY",
    "AOW_MACOS_KEY_ID", "AOW_MACOS_ISSUER_ID",
)
ENTITLEMENTS = Path(__file__).with_name("macos-entitlements.plist")
MACH_O = {bytes.fromhex(header) for header in (
    "feedface", "cefaedfe", "feedfacf", "cffaedfe", "cafebabe", "cafebabf", "bebafeca", "bfbafeca",
)}


def run(*args, **options):
    subprocess.run(args, check=True, **options)


def checked(*args):
    # The security and notary commands can contain credentials. Never print their argv or errors.
    try:
        result = subprocess.run(args, text=True, capture_output=True, timeout=60)
    except subprocess.TimeoutExpired:
        raise ValueError(f"{args[0]} {args[1]} did not finish within 60 seconds.") from None
    if result.returncode:
        raise ValueError(f"{args[0]} {args[1]} failed. Check the macOS signing configuration.")
    return result.stdout


def sign(bundle, identity, *, keychain=None, entitlements=None):
    executable = bundle / "Contents/MacOS/OpenAoW"
    options = ["--force", "--sign", identity]
    if keychain is not None:
        options.extend(("--keychain", keychain, "--timestamp"))
    if entitlements is not None:
        options.extend(("--options", "runtime"))
    contents = bundle / "Contents"
    binaries = [*contents.joinpath("MacOS").rglob("*"), *contents.joinpath("Frameworks").rglob("*")]
    for path in sorted(binaries):
        if path == executable or path.is_symlink() or not path.is_file():
            continue
        with path.open("rb") as stream:
            native = stream.read(4) in MACH_O
        if native:
            run("codesign", *options, path)
    if entitlements is not None:
        options.extend(("--entitlements", entitlements))
    run("codesign", *options, executable)
    run("codesign", *options, bundle)
    run("codesign", "--verify", "--deep", "--strict", bundle)


def zip_bundle(bundle, archive):
    run("ditto", "-c", "-k", "--keepParent", bundle, archive)


def notarize(bundle, scratch, auth):
    upload = scratch / "notarization.zip"
    zip_bundle(bundle, upload)
    try:
        submission = subprocess.run(
            ["xcrun", "notarytool", "submit", upload, *auth,
             "--wait", "--timeout", "20m", "--output-format", "json"],
            text=True, capture_output=True, timeout=1_260,
        )
    except subprocess.TimeoutExpired:
        raise ValueError("Apple did not finish notarization within 20 minutes. Rerun only the failed build job.") from None
    try:
        response = json.loads(submission.stdout)
    except json.JSONDecodeError:
        response = {}
    if submission.returncode or response.get("status") != "Accepted":
        reference = response.get("id", "")
        if re.fullmatch(r"[0-9a-fA-F-]{36}", reference):
            print(checked("xcrun", "notarytool", "log", reference, *auth), flush=True)
        if response.get("status") in (None, "In Progress"):
            raise ValueError("Apple did not return a completed notarization. Check the signing configuration and rerun only the failed build job.")
        raise ValueError(f"Apple notarization returned {response.get('status')}. See the Apple log above.")
    run("xcrun", "stapler", "staple", bundle, timeout=120)
    run("xcrun", "stapler", "validate", bundle, timeout=120)
    run("spctl", "--assess", "--type", "execute", "--verbose=2", bundle, timeout=120)


def developer_release(bundle, work, archive, values):
    certificate, password, api_key, key_id, issuer_id = values
    with tempfile.TemporaryDirectory(prefix="openaow-sign-", dir=os.environ.get("RUNNER_TEMP")) as folder:
        scratch = Path(folder)
        keychain = scratch / "openaow.keychain-db"
        keychain_password = secrets.token_hex(24)
        p12 = scratch / "certificate.p12"
        p8 = scratch / "AuthKey.p8"
        try:
            p12.write_bytes(base64.b64decode("".join(certificate.split()), validate=True))
        except ValueError:
            raise ValueError("AOW_MACOS_CERTIFICATE must contain the base64 of a .p12 export.") from None
        p8.write_text(api_key, encoding="utf-8")
        try:
            checked("security", "create-keychain", "-p", keychain_password, keychain)
            checked("security", "unlock-keychain", "-p", keychain_password, keychain)
            checked("security", "import", p12, "-k", keychain, "-P", password, "-T", "/usr/bin/codesign")
            checked("security", "set-key-partition-list", "-S", "apple-tool:,apple:,codesign:",
                    "-s", "-k", keychain_password, keychain)
            identities = checked("security", "find-identity", "-v", "-p", "codesigning", keychain)
            matches = re.findall(r'^\s*\d+\) ([0-9A-F]{40}) "Developer ID Application:', identities, re.MULTILINE)
            if len(matches) != 1:
                raise ValueError("The .p12 must contain one valid Developer ID Application identity and its private key.")
            sign(bundle, matches[0], keychain=keychain, entitlements=ENTITLEMENTS)
            smoke(bundle / "Contents/MacOS/OpenAoW", work / "bundle-smoke", bundled_music=True)
            notarize(bundle, scratch, ["--key", p8, "--key-id", key_id, "--issuer", issuer_id])
        finally:
            if keychain.exists():
                checked("security", "delete-keychain", keychain)
    zip_bundle(bundle, archive)


def finish(work, archive):
    values = [os.environ.pop(name, "") for name in SECRET_NAMES]
    bundle = work / "folder/OpenAoW.app"
    if not any(values):
        print("::notice::No macOS signing secrets. Building an ad hoc signed ZIP without notarization.", flush=True)
        sign(bundle, "-")
        smoke(bundle / "Contents/MacOS/OpenAoW", work / "bundle-smoke", bundled_music=True)
        zip_bundle(bundle, archive)
        return
    missing = [name for name, value in zip(SECRET_NAMES, values, strict=True) if not value]
    if missing:
        raise ValueError("Missing macOS signing secrets: " + ", ".join(missing))
    developer_release(bundle, work, archive, values)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    finish(args.work.resolve(), args.archive.resolve())
