"""Publish desktop variants and collect sizes and startup results in a fresh output directory."""

import argparse
import json
import os
import platform
import shutil
import subprocess
import sys
import time
from pathlib import Path
from xml.sax.saxutils import escape


ROOT = Path(__file__).resolve().parents[2]
RIDS = ("win-x64", "win-arm64", "linux-x64", "linux-arm64", "osx-arm64")
MODES = {
    "framework": ("--self-contained", "false"),
    "folder": ("--self-contained", "true"),
    "single-sidecars": ("--self-contained", "true", "-p:PublishSingleFile=true"),
    "single-extract": ("--self-contained", "true", "-p:PublishSingleFile=true",
                       "-p:IncludeNativeLibrariesForSelfExtract=true"),
}
MODES["single-compressed"] = (*MODES["single-extract"], "-p:EnableCompressionInSingleFile=true")
MODES["single-r2r"] = (*MODES["single-extract"], "-p:PublishReadyToRun=true")
MODES["single-r2r-compressed"] = (*MODES["single-compressed"], "-p:PublishReadyToRun=true")
ANALYSES = {
    "trim": ("--self-contained", "true", "-p:PublishTrimmed=true"),
    "aot-analysis": ("--self-contained", "false", "-p:EnableAotAnalyzer=true",
                     "-p:EnableTrimAnalyzer=true"),
}


def replace_once(source, old, new):
    if source.count(old) != 1:
        raise ValueError(f"Expected one instrumentation site: {old}")
    return source.replace(old, new, 1)


def instrument(out):
    source = (ROOT / "src/Platform/MainForm.cs").read_text(encoding="utf-8")
    line = "        Display.PresentInitialFrame();"
    source = replace_once(source, line, line + """
        Console.WriteLine($"PACK_PRESENT {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
        bool musicLoaded = TrackerSong.TryLoad(typeof(TrackerSong).Assembly, path: null, release: true, handle: out _);
        Console.WriteLine($"PACK_OPENMPT {musicLoaded}");""")
    display = out / "MainForm.cs"
    display.write_text(source, encoding="utf-8")

    targets = out / "frame-probe.targets"
    targets.write_text(f"""<Project>
  <Target Name="PackFrameProbe" BeforeTargets="CoreCompile"
          Condition="'$(MSBuildProjectName)' == 'Aow.Platform'">
    <ItemGroup>
      <Compile Remove="MainForm.cs" />
      <Compile Include="{escape(display.as_posix())}" />
    </ItemGroup>
  </Target>
</Project>
""", encoding="utf-8")
    return targets


def run_logged(command, log, env, timeout=None, cwd=None):
    with log.open("wb") as output:
        output.write((subprocess.list2cmdline([str(arg) for arg in command]) + "\n").encode())
        output.flush()
        start = time.time_ns() // 1_000_000
        try:
            result = subprocess.run(command, cwd=cwd or log.parent, env=env, stdout=output,
                                    stderr=subprocess.STDOUT, timeout=timeout, check=False)
            return result.returncode, start
        except subprocess.TimeoutExpired:
            output.write(b"\nTimed out.\n")
            return 124, start


def native_tests(executable, mode, run_dir, env, game_root, require_music):
    run_dir.mkdir(parents=True)
    user = run_dir / "user"
    logs = run_dir / "tool"
    env = {**env, "SDL_VIDEODRIVER": "dummy", "SDL_AUDIODRIVER": "dummy",
           "SDL_RENDER_DRIVER": "software", "DOTNET_BUNDLE_EXTRACT_BASE_DIR": str(run_dir / "extract")}
    env.pop("AOW_GAME_ROOT", None)
    env.pop("AOW_LOG_DIR", None)
    # Run the extracted variant from an otherwise empty directory and use a fresh extraction cache.
    if mode.startswith("single-") and mode != "single-sidecars":
        isolated = run_dir / "standalone"
        isolated.mkdir()
        executable = Path(shutil.copy2(executable, isolated))
    launch = [executable]
    expected = [
        ("help", ["--help", "--user-data", user], 0, "OpenAoW [--game-root"),
        ("no-game", ["--user-data", user], 1, "Missing game root"),
        ("version-option", ["--version", "--user-data", user], 1, "Missing game root"),
        ("sdl", ["--verify-sdl", "--out", logs], 0, "SDL PASS"),
    ]
    if game_root:
        # These checks run after timing, so they do not warm the first extraction.
        args = ["--game-root", game_root, "--user-data", user, "--windowed", "--no-vsync",
                "--mute", "--frames", "3"]
        timings = []
        for sample in range(4):
            log = run_dir / f"picture-{sample}.log"
            code, started = run_logged([*launch, *args], log, env, timeout=60)
            lines = log.read_text(encoding="utf-8", errors="replace").splitlines()
            times = [int(line.split()[1]) - started for line in lines if line.startswith("PACK_PRESENT ")]
            music = "PACK_OPENMPT True" in lines
            timings.append({"exit": code, "picture_ms": times[0] if times else None, "music": music})
        yield "pictures", timings
        yield "picture_ok", all(row["exit"] == 0 and row["picture_ms"] is not None
                                and (row["music"] or not require_music) for row in timings)
    for label, args, expected_exit, marker in expected:
        log = run_dir / f"{label}.log"
        if label == "sdl":
            logs.mkdir(exist_ok=True)
        code, _ = run_logged([*launch, *args, "--mute"], log, env, timeout=60)
        yield label, code == expected_exit and marker in log.read_text(encoding="utf-8", errors="replace")

    if executable.parent.name == "standalone":
        blocked = run_dir / "extract-blocked"
        blocked.write_text("A regular file at the extraction base.\n", encoding="utf-8")
        log = run_dir / "extract-blocked.log"
        code, _ = run_logged([*launch, "--help", "--mute"], log,
                             {**env, "DOTNET_BUNDLE_EXTRACT_BASE_DIR": str(blocked)}, timeout=60)
        yield "extract_blocked", code
        cache = run_dir / "extract"
        yield "extracted", sorted(str(path.relative_to(cache)) for path in cache.rglob("*") if path.is_file())


def common_properties(args):
    result = [f"-p:ArtifactsPath={args.out / 'build'}", "-p:NuGetAudit=false",
              "-p:DebugType=embedded", "-p:Version=0.1.481"]
    if args.fallback:
        result.append(f"-p:RestoreFallbackFolders={args.fallback}")
    if args.source:
        result.append(f"-p:RestoreSources={args.source}")
    return result


def publish(args, rid, host, common, probe):
    for mode, flags in {**MODES, **(ANALYSES if args.analysis and rid == host else {})}.items():
        if args.mode and mode not in args.mode:
            continue
        destination = args.out / "publish" / rid / mode
        extra = []
        if args.vcpkg and rid == host:
            extra.append(f"-p:AowVcpkgInstalled={args.vcpkg.as_posix()}/")
        else:
            extra.append("-p:AowVcpkgTriplet=none")
        if probe and rid == host and mode in MODES:
            extra.append(f"-p:CustomAfterMicrosoftCommonTargets={probe}")
        command = ["dotnet", "publish", ROOT / "src/Aow", "-c", "Release", "-r", rid,
                   *flags, *common, *extra, "-o", destination]
        log = args.out / f"{rid}-{mode}.log"
        code, _ = run_logged(command, log, os.environ, cwd=ROOT)
        row = {"rid": rid, "mode": mode, "publish_exit": code, "log": log.name}
        if code == 0:
            folder = destination
            if rid.startswith("osx"):
                folder = destination / "OpenAoW.app/Contents/MacOS"
            executable = folder / ("OpenAoW.exe" if rid.startswith("win") else "OpenAoW")
            files = [path for path in folder.rglob("*") if path.is_file()]
            row.update(executable_bytes=executable.stat().st_size,
                       payload_bytes=sum(path.stat().st_size for path in files),
                       output_bytes=sum(path.stat().st_size for path in destination.rglob("*") if path.is_file()),
                       root_files=sorted(path.name for path in folder.iterdir() if path.is_file()))
            if rid == host and mode in MODES and not args.publish_only:
                row.update(native_tests(executable, mode, args.out / "runs" / mode, os.environ,
                                        args.game_root, bool(args.vcpkg)))
        yield row


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--fallback", type=Path)
    parser.add_argument("--source", type=Path)
    parser.add_argument("--vcpkg", type=Path, help="Installed vcpkg triplet directory for the host RID")
    parser.add_argument("--game-root", type=Path)
    parser.add_argument("--rid", action="append", choices=RIDS)
    parser.add_argument("--mode", action="append", choices=(*MODES, *ANALYSES))
    parser.add_argument("--cross", action="store_true")
    parser.add_argument("--analysis", action="store_true")
    parser.add_argument("--publish-only", action="store_true")
    args = parser.parse_args()
    os_name = {"Windows": "win", "Darwin": "osx", "Linux": "linux"}[platform.system()]
    architecture = {"amd64": "x64", "x86_64": "x64", "arm64": "arm64", "aarch64": "arm64"}
    host = f"{os_name}-{architecture[platform.machine().lower()]}"
    args.out = args.out.resolve()
    args.out.mkdir(parents=True, exist_ok=False)
    probe = instrument(args.out) if args.game_root else None
    failed = False
    with (args.out / "results.jsonl").open("w", encoding="utf-8") as output:
        for rid in args.rid or ((host, *[rid for rid in RIDS if rid != host]) if args.cross else (host,)):
            for row in publish(args, rid, host, common_properties(args), probe):
                line = json.dumps(row, sort_keys=True)
                print(line, flush=True)
                output.write(line + "\n")
                output.flush()
                if row["mode"] in MODES:
                    failed |= row["publish_exit"] != 0 or any(
                        row.get(key) is False for key in ("picture_ok", "help", "no-game", "version-option", "sdl"))
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
