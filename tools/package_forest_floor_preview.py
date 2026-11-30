#!/usr/bin/env python3
"""Package a local macOS forest-floor preview with its own editable setup and recordings."""
import argparse
import json
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

from build_forest_floor_presets import CONDITIONS, LAYOUTS

ROOT = Path(__file__).resolve().parents[1]
LAUNCHER = '''#!/bin/zsh
set -eu
here="${0:A:h}"
open -n "$here/MATREX VR.app" --args -NSAppSleepDisabled YES --config-dir "$here/Config" --data-dir "$here/RunData" --control-dir "$here/Control" -configure
'''


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def desktop_system(assets):
    system = read(assets / "Templates/system_config.template.json")
    rig = system["configs"][0]
    rig.update(vrId="VR1", closedLoopMode="Hejjetrac", desktopPreview=True, targetDisplay=0,
               displayOrder="F", ledPanelWidth=1280, ledPanelHeight=720, startRow=0, startCol=0,
               zmqAddress="127.0.0.1", zmqPort=29719, tracker={"recordingControl": "Manual", "saveVideo": False})
    rig["manualControls"].update(enabled=True, translateSpeed=20, rotateSpeed=50, maxTranslateSpeed=100,
                                 maxRotateSpeed=180, allowVerticalTranslation=False, allowPitchAndRoll=False)
    system.pop("desktopQuickStart", None)
    system.update(configs=[rig], targetDisplay=0, targetFrameRate=60, vSyncCount=0, saveTrackerVideo=False,
                  telemetry={"enabled": False}, statusOverlay={"visible": False}, overheadCamera={"enabled": False},
                  apparatusConfiguration={"version": 1, "configured": True, "presentation": "desktop",
                                         "monitorCount": 1, "launchInstalledTrackers": False})
    return system


def package(app, output_root, experiment, expected_revision):
    assets = app / "Contents/Resources/Data/StreamingAssets"
    identity = read(assets / "player_build_info.json")
    revision = identity["sourceRevision"]
    if not isinstance(revision, str) or not re.fullmatch(r"[a-f0-9]{40}", revision):
        raise ValueError("The player needs a stamped source revision.")
    dirty = identity["sourceTreeDirty"]
    if expected_revision and (dirty or revision != expected_revision):
        raise ValueError(f"Expected clean revision {expected_revision}. Player revision is {revision}, dirty={dirty}.")
    destination = output_root / ("Forest Floor - " + revision[:8] + ("-dirty" if dirty else ""))
    if destination.exists() or destination.is_symlink():
        raise FileExistsError(f"Preview already exists: {destination}. Choose a fresh --output-root.")
    sequence_file = assets / f"Examples/Rugosity/sequence-{experiment}.json"
    sequence = read(sequence_file)
    expected_rows = [(scene, f"Examples/Rugosity/{experiment}/{code}.json") for code, _, scene, _ in LAYOUTS]
    actual_rows = [(row["sceneName"], row["parameters"]["configFile"]) for row in sequence["sequences"]]
    if actual_rows != expected_rows or sequence.get("autoStart") is not False:
        raise ValueError("The packaged sequence must open in setup and contain RR, RS, SR and SS in order.")
    for _, reference in expected_rows:
        if read(assets / reference)["rugosity"]["conditionPrefab"] != experiment:
            raise ValueError(f"Incorrect packaged experiment in {reference}.")
    output_root.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".forest-preview-", dir=output_root) as tmp:
        staged = Path(tmp) / "preview"
        config = staged / "Config"
        config.mkdir(parents=True)
        (staged / "Control").mkdir(mode=0o700)
        (staged / "RunData").mkdir()
        copied = staged / "MATREX VR.app"
        subprocess.run(["/usr/bin/ditto", app, copied], check=True)
        subprocess.run(["/usr/bin/codesign", "--verify", "--strict", copied], check=True)
        shutil.copyfile(sequence_file, config / "sequenceConfig.json")
        (config / "system_config.json").write_text(json.dumps(desktop_system(assets), indent=2) + "\n", encoding="utf-8")
        launcher = staged / "Open Forest Floor.command"
        launcher.write_text(LAUNCHER, encoding="utf-8")
        launcher.chmod(0o755)
        # Reserve the final name exclusively. Rename replaces only our empty reservation.
        destination.mkdir()
        staged.rename(destination)
    return destination / "Open Forest Floor.command"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True, help="already-built and signed MATREX VR.app")
    parser.add_argument("--output-root", type=Path, default=ROOT / "Preview", help="parent of the new versioned folder")
    parser.add_argument("--experiment", choices=[row[0] for row in CONDITIONS], default="terrain-following-over-flat-ground")
    parser.add_argument("--revision", help="require the player to match this full, clean source commit")
    args = parser.parse_args()
    print(package(args.app.resolve(), args.output_root.resolve(), args.experiment, args.revision))


if __name__ == "__main__":
    main()
