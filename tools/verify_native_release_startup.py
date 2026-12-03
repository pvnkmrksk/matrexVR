#!/usr/bin/env python3
"""Launch the matching desktop release ZIP and verify Setup, storage and clean exit."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import struct
import subprocess
import time


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def require(condition, message):
    if not condition:
        raise ValueError(message)


def capture_windows_stacks(player, directory):
    # Only inspect the process this smoke test launched, after it has already timed out.
    debugger = Path(os.environ["ProgramFiles(x86)"]) / "Windows Kits/10/Debuggers/x64/cdb.exe"
    with (directory / "shutdown-stacks.txt").open("w") as trace:
        try:
            # Use local module exports. The module list preserves addresses for offline symbols.
            result = subprocess.run([str(debugger), "-pv", "-p", str(player.pid), "-y", str(directory),
                                     "-c", "~* k 30;lm;q"], stdout=trace, stderr=subprocess.STDOUT,
                                    timeout=60, check=False)
            print(f"Debugger exit code {result.returncode}", file=trace)
        except (OSError, subprocess.TimeoutExpired) as error:
            print(error, file=trace)


def check_windows_transport(command, root, log, report):
    import zmq

    topic = b"matrex.telemetry.v2"
    evidence = []
    report["windowsTelemetry"] = {"endpoint": "tcp://127.0.0.1:9880", "samples": evidence}
    with zmq.Context() as context, context.socket(zmq.SUB) as subscriber:
        subscriber.setsockopt(zmq.LINGER, 0)
        subscriber.setsockopt(zmq.SUBSCRIBE, topic)
        subscriber.connect(report["windowsTelemetry"]["endpoint"])
        deadline = time.monotonic() + 150
        player = subprocess.Popen(command, cwd=root, stdout=log, stderr=subprocess.STDOUT)
        try:
            while player.poll() is None and time.monotonic() < deadline and len(evidence) < 2:
                if not subscriber.poll(250):
                    continue
                frames = subscriber.recv_multipart()
                if len(frames) != 2 or frames[0] != topic:
                    continue
                sample = json.loads(frames[1])
                rig_ids = [rig["vrId"] for rig in sample["rigs"]]
                if sample["schemaVersion"] == 2 and "VR1" in rig_ids and sample["system"]["telemetry"] == "publishing":
                    evidence.append({"frame": sample["frame"], "sequence": sample["sequence"], "rigs": rig_ids})
            # A responsive setup must quit without outside intervention as well as publish telemetry.
            report["playerExitCode"] = player.wait(timeout=max(0, deadline - time.monotonic()))
        except subprocess.TimeoutExpired:
            capture_windows_stacks(player, Path(log.name).parent)
            raise
        finally:
            if player.poll() is None:
                player.kill()
                player.wait(timeout=15)
    require(report["playerExitCode"] == 0, "Windows player failed to exit cleanly")
    require(len(evidence) == 2 and evidence[0]["sequence"] < evidence[1]["sequence"] and
            evidence[0]["frame"] < evidence[1]["frame"], "Missing two advancing default telemetry samples")


def verify(args, report):
    host = platform.system()
    version = args.tag[1:]
    label = "macOS-universal" if host == "Darwin" else host
    package = args.packages / f"MATREX-VR-{version}-{label}.zip"
    name = package.stem
    expected, filename = Path(str(package) + ".sha256").read_text().split()
    checksum = hashlib.sha256()
    with package.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum.update(chunk)
    digest = checksum.hexdigest()
    require(filename == package.name and digest == expected, "Published checksum mismatch")
    report.update(platform=host, tag=args.tag, sourceRevision=args.revision, archiveSha256=digest)

    unpacked = args.output.with_name(args.output.name + "-player")
    unpacked.mkdir()
    extract = {"Darwin": ["ditto", "-x", "-k", str(package)],
               "Windows": ["tar.exe", "-xf", str(package), "-C"],
               "Linux": ["unzip", "-q", str(package), "-d"]}[host]
    subprocess.run([*extract, str(unpacked)], check=True)
    root = unpacked / name
    app = root / "MATREX VR.app"
    bundled = (app / "Contents/Resources/Data" if host == "Darwin" else root / "MATREX VR_Data") / "StreamingAssets"
    manifest = load(root / "release-manifest.json")
    identity = load(bundled / "player_build_info.json")
    require((manifest["platform"], manifest["version"], manifest["sourceRevision"]) == (label, version, args.revision),
            "Wrong release manifest for the selected tag")
    require((identity["applicationVersion"], identity["sourceRevision"], identity["sourceTreeDirty"]) ==
            (version, args.revision, False), "Wrong embedded player build identity")
    config, runs = root / "Config", root / "RunData"
    require(not config.exists() and not runs.exists(), "Use a fresh extraction of the published release")

    if host == "Darwin":
        subprocess.run(["codesign", "--verify", "--strict", str(app)], check=True)
        # A lab Mac can already have an older apparatus profile. Use the same portable
        # defaults as a configured installation and verify that the player's seed preserves it.
        config.mkdir()
        sentinel = config / "release-test.json"
        sentinel.write_text('{"portableProfile":true}\n')
        command = [str(app / "Contents/MacOS/MATREX VR"), "-NSAppSleepDisabled", "YES", "-configure"]
    elif host == "Windows":
        command = [str(root / "MATREX VR.exe"), "-configure"]
    else:
        command = [str(root / "Open MATREX VR.sh")]
        if not os.environ.get("DISPLAY"):
            command = ["xvfb-run", "-a", "-s", "-screen 0 1280x720x24", *command]
    command.extend(["-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "600",
                    "-logFile", str(args.output / "player.log"), "--desktop-diagnostics", str(args.output / "setup"),
                    "--quit-after-diagnostics"])
    report["command"] = command
    with (args.output / "launcher.log").open("w") as log:
        if host == "Windows":
            check_windows_transport(command, root, log, report)
        else:
            subprocess.run(command, cwd=root, stdout=log, stderr=subprocess.STDOUT, check=True, timeout=150)

    diagnostics = load(args.output / "setup.json")
    if host == "Darwin":
        require(load(sentinel) == {"portableProfile": True}, "Player replaced the existing editable file")
    require(diagnostics["unity"] == identity["unityVersion"], "Running Unity version differs from the release")
    for key, path in (("configs", config), ("recordings", runs)):
        require(path.is_dir() and Path(diagnostics["paths"][key]).samefile(path), f"Incorrect visible {key} directory")
    for path in (config / "system_config.json", config / "sequenceConfig.json"):
        require(isinstance(load(path), dict), f"Missing generated default document {path.name}")
    starters = ("Sequences/VincentDots/full-set.json", "Examples/Rugosity/sequence-terrain-following-walk.json")
    for relative in starters:
        seed, editable = bundled / relative, config / relative
        require(seed.read_bytes() == editable.read_bytes() and load(editable)["sequences"], f"Missing starter {relative}")
    require((runs / "README.md").read_bytes() == (bundled / "RunData_README.md").read_bytes(),
            "Missing recording directory guide")
    panel = diagnostics["ui"]
    require(panel["directFramebuffer"] and panel["logicalWidth"] > 0 and panel["logicalHeight"] > 0,
            "Setup workbench failed to render")
    with (args.output / "setup.png").open("rb") as screenshot:
        header = screenshot.read(24)
    require(header[:8] == b"\x89PNG\r\n\x1a\n" and min(struct.unpack(">II", header[16:24])) > 0,
            "Missing player screenshot")
    report.update(defaultPaths=diagnostics["paths"], seededSequences=starters, passed=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", required=True)
    parser.add_argument("--revision", required=True, help="Full commit SHA resolved from the release tag")
    parser.add_argument("--packages", required=True, type=Path, help="Directory holding the ZIP and its .sha256 file")
    parser.add_argument("--output", required=True, type=Path, help="New evidence directory")
    args = parser.parse_args()
    if not re.fullmatch(r"v\d+\.\d+\.\d+", args.tag) or not re.fullmatch(r"[a-fA-F0-9]{40}", args.revision):
        parser.error("Supply a vX.Y.Z tag and its full commit SHA")
    if platform.system() not in ("Darwin", "Windows", "Linux"):
        parser.error("Run on native macOS, Windows or Linux")
    args.packages, args.output = args.packages.resolve(), args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=False)
    report = {"passed": False}
    try:
        verify(args, report)
    except Exception as error:
        report["failure"] = str(error)
        raise
    finally:
        (args.output / "results.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
