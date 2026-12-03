#!/usr/bin/env python3
"""Verify and launch the published ZIP on a fresh native Windows or Linux machine."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import struct
import subprocess


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def require(condition, message):
    if not condition:
        raise ValueError(message)


def verify(args, report):
    host = platform.system()
    version = args.tag[1:]
    package = args.packages / f"MATREX-VR-{version}-{host}.zip"
    name = package.stem
    expected, filename = Path(str(package) + ".sha256").read_text().split()
    checksum = hashlib.sha256()
    with package.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum.update(chunk)
    digest = checksum.hexdigest()
    require(filename == package.name and digest == expected, "Published checksum mismatch")
    report.update(platform=host, tag=args.tag, sourceRevision=args.revision, archiveSha256=digest)

    unpacked = args.packages / "extracted"
    unpacked.mkdir()
    extract = ["tar.exe", "-xf", str(package), "-C"] if host == "Windows" else ["unzip", "-q", str(package), "-d"]
    subprocess.run([*extract, str(unpacked)], check=True)
    root = unpacked / name
    bundled = root / "MATREX VR_Data/StreamingAssets"
    manifest = load(root / "release-manifest.json")
    identity = load(bundled / "player_build_info.json")
    require((manifest["platform"], manifest["version"], manifest["sourceRevision"]) == (host, version, args.revision),
            "Wrong release manifest for the selected tag")
    require((identity["applicationVersion"], identity["sourceRevision"], identity["sourceTreeDirty"]) ==
            (version, args.revision, False), "Wrong embedded player build identity")
    config, runs = root / "Config", root / "RunData"
    require(not config.exists() and not runs.exists(), "Use a fresh extraction of the published release")

    if host == "Windows":
        command = [str(root / "MATREX VR.exe"), "-configure"]
        if os.environ.get("GITHUB_ACTIONS") == "true":
            command.extend(["-force-d3d11", "-force-driver-type-warp"])
    else:
        command = [str(root / "Open MATREX VR.sh")]
        if not os.environ.get("DISPLAY"):
            command = ["xvfb-run", "-a", "-s", "-screen 0 1280x720x24", *command]
    command.extend(["-screen-fullscreen", "0", "-screen-width", "960", "-screen-height", "600",
                    "-logFile", str(args.output / "player.log"), "--desktop-diagnostics", str(args.output / "setup"),
                    "--quit-after-diagnostics"])
    report["command"] = command
    with (args.output / "launcher.log").open("w") as log:
        subprocess.run(command, cwd=root, stdout=log, stderr=subprocess.STDOUT, check=True, timeout=150)

    diagnostics = load(args.output / "setup.json")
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
    if platform.system() not in ("Windows", "Linux"):
        parser.error("Run on native Windows or Linux")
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
