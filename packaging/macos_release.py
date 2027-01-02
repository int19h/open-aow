"""Sign, check and archive a macOS release bundle."""

import argparse
import base64
import json
import os
import re
import secrets
import subprocess
import sys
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


def notary_response(command, *arguments, timeout):
    try:
        result = subprocess.run(["xcrun", "notarytool", command, *arguments, "--output-format", "json"],
                                text=True, capture_output=True, timeout=timeout)
        response = json.loads(result.stdout)
        return (response if isinstance(response, dict) else {}), result.returncode
    except subprocess.TimeoutExpired:
        return {"status": "timed out"}, 1
    except OSError:
        return {"status": "failed to start notarytool"}, 1
    except json.JSONDecodeError:
        return {}, 1


def notarize(bundle, scratch, auth):
    upload = scratch / "notarization.zip"
    zip_bundle(bundle, upload)
    response, failed = notary_response("submit", upload, *auth, timeout=600)
    reference = response.get("id", "")
    if not isinstance(reference, str) or not re.fullmatch(r"[0-9a-fA-F-]{36}", reference):
        detail = "timed out" if response.get("status") == "timed out" else "did not return an ID"
        raise ValueError(f"Apple submission {detail}. Check notarytool history before submitting again.")
    print(f"Apple notarization submission ID: {reference}", flush=True)
    lookup = f"Use notarytool info {reference} or notarytool log {reference} with the team's credentials."
    if failed:
        raise ValueError(f"Apple reported a submission error for {reference}. {lookup}")
    response, failed = notary_response("wait", reference, *auth, "--timeout", "20m", timeout=1_260)
    status = response.get("status") or "unknown"
    if failed or status != "Accepted":
        if status in ("Invalid", "Rejected"):
            try:
                print(checked("xcrun", "notarytool", "log", reference, *auth), flush=True)
            except (OSError, ValueError):
                print(f"::warning::The Apple log for {reference} is unavailable.", flush=True)
        raise ValueError(f"Apple notarization {reference} returned {status}. {lookup}")
    run("xcrun", "stapler", "staple", bundle, timeout=120)


def developer_release(bundle, values):
    certificate, password, api_key, key_id, issuer_id = values
    with tempfile.TemporaryDirectory(prefix="openaow-sign-", dir=os.environ.get("RUNNER_TEMP"),
                                     ignore_cleanup_errors=True) as folder:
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
            notarize(bundle, scratch, ["--key", p8, "--key-id", key_id, "--issuer", issuer_id])
        finally:
            if keychain.exists():
                failed = sys.exc_info()[0] is not None
                try:
                    checked("security", "delete-keychain", keychain)
                except (OSError, ValueError):
                    if not failed:
                        raise
                    print("::warning::The temporary signing keychain cleanup failed.", flush=True)


def finish(work, archive):
    values = [os.environ.pop(name, "") for name in SECRET_NAMES]
    bundle = work / "folder/OpenAoW.app"
    if not any(values):
        print("::notice::No macOS signing secrets. Building an ad hoc signed ZIP without notarization.", flush=True)
        sign(bundle, "-")
        outcome = "ad-hoc"
    else:
        missing = [name for name, value in zip(SECRET_NAMES, values, strict=True) if not value]
        if missing:
            raise ValueError("Missing macOS signing secrets: " + ", ".join(missing))
        developer_release(bundle, values)
        outcome = "notarized"
    zip_bundle(bundle, archive)
    extracted = work / "final-mac"
    run("ditto", "-x", "-k", archive, extracted)
    final_bundle = extracted / bundle.name
    executable = final_bundle / "Contents/MacOS/OpenAoW"
    run("codesign", "--verify", "--deep", "--strict", final_bundle)
    if outcome == "notarized":
        run("xcrun", "stapler", "validate", final_bundle, timeout=120)
        run("spctl", "--assess", "--type", "execute", "--verbose=2", final_bundle, timeout=120)
    smoke(executable, work / "bundle-smoke", bundled_music=True)
    (work / "macos-signing.txt").write_text(outcome + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    finish(args.work.resolve(), args.archive.resolve())
