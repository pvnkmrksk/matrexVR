#!/usr/bin/env python3
"""Record the packaged generated Bogong recipe as moths and dots, then reopen it in a fresh macOS player."""
import argparse
import json
import math
from pathlib import Path
import subprocess
import sys

from test_forest_floor_player import launch_experiment, lines, load, require, save
from unpack_population import population_frames


def check_stream(path, presentations, count):
    frames, rows = 0, 0
    clocks, ordered_phases = set(), ()
    shape = None
    with path.open("rb") as source:
        reader = population_frames(source)
        _, columns, _ = next(reader)
        index = columns.index("AnimationState")
        for frame, samples in reader:
            if not samples:
                continue
            presentation = next(row for row in reversed(presentations) if row["firstUnityFrame"] <= frame[0])
            visual, = presentation["populationVisuals"]
            require(visual["family"] == "Swarm" and visual["agentVisual"] == "Bogong", "Wrong recorded renderer")
            new_shape = visual["bogongVisual"]["shape"]
            require(shape in (None, new_shape), "Changed renderer shape within a population stream")
            shape = new_shape
            require(len(samples) == count, f"{shape}: incomplete population frame")
            recorded = [json.loads(row[index])["procedural"] for row in samples]
            times = {item["time"] for item in recorded}
            phases = [item["phase"] for item in recorded]
            require(len(times) == 1 and len(set(phases)) == count, f"{shape}: invalid shader clock or phases")
            if ordered_phases:
                require(ordered_phases == tuple(phases), f"{shape}: source phases or row order changed")
            ordered_phases = tuple(phases)
            for item in recorded:
                if shape == "Moth":
                    rotation = item.get("rotation", [])
                    require(len(rotation) == 4 and abs(math.hypot(*rotation) - 1) < 1e-5,
                            "Missing original shader quaternion in a recorded moth")
                else:
                    require("rotation" not in item, "Unexpected per-agent rotation in a recorded dot")
            clocks.update(times)
            frames += 1
            rows += len(recorded)
    require(frames >= 2 and len(clocks) >= 2, f"{shape}: no advancing animation evidence")
    return dict(shape=shape, population=count, stream=path.name, frames=frames, rows=rows,
                distinctClocks=len(clocks), distinctPerAgentPhases=len(ordered_phases))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True, help="New isolated evidence directory")
    args = parser.parse_args()
    app, output = args.app.resolve(), args.output.resolve()
    assets = app / "Contents/Resources/Data/StreamingAssets"
    identity = load(assets / "player_build_info.json")
    output.mkdir(parents=True, exist_ok=False)
    report = dict(passed=False, playerBuild=identity)
    try:
        # Keep the packaged 64-agent generated trajectory and physical visual parameters.
        # The short blank phase omits the long heading calibration and live astronomical sky.
        documents, steps = [], []
        for shape in ("Moth", "Dot"):
            doc = load(assets / "Examples/Swarm/generated-bogong-speed-distribution.example.json")
            doc["preStimulus"].update(durationSeconds=1.5, headingReference={"enabled": False},
                                      nightSky={"enabled": False}, randomInitialRotation=False)
            doc["stimulus"]["durationSeconds"] = 2.5
            doc["stimulus"]["swarm"]["useHeadingReference"] = False
            doc["stimulus"]["swarm"]["bogongVisual"]["shape"] = shape
            documents.append(doc)
            steps.append(dict(title=shape, sceneName="Choice_Selwyn", duration=4, gain=1,
                              reloadScene=True, autoTrim=False, parameters=dict(configFile=f"{shape}.json")))
        sequence = dict(autoStart=True, randomise=False, loop=False, sequences=steps)
        run, creating, elapsed = launch_experiment(app, assets, output / "record", identity, sequence,
                                                   documents, duration=0, use_private_rows=True)
        report.update(recording=str(run), buildGuid=creating["buildGuid"], recordSeconds=elapsed)
        lifecycle = load(run / "recording_manifest.json")["lifecycle"]
        require(lifecycle["status"] == "finalized" and lifecycle["writersDrained"], "Incomplete acquisition")
        presentations = lines(run / "presentations.jsonl")
        require([(row["authoredRow"], row["phase"].lower()) for row in presentations] ==
                [(0, "prestimulus"), (0, "stimulus"), (1, "prestimulus"), (1, "stimulus")],
                "Missing blank or stimulus presentation")
        streams = [check_stream(path, presentations, 64) for path in sorted(run.glob("*.matpop"))]
        require(sorted(item["shape"] for item in streams) == ["Dot", "Moth"], "Missing moth or dot recording")
        report["streams"] = streams
        audit = output / "replay"
        subprocess.run([sys.executable, str(Path(__file__).with_name("run_native_replay_audit.py")),
                        "--app", str(app), "--recording", str(run), "--output", str(audit),
                        "--rigs", "1", "--every-presentation"], check=True)
        playback = load(audit / "results.json")
        expected = [64 if row["phase"].lower() == "stimulus" else 0 for row in playback["presentationSeeks"]]
        visible = [state["replayVisiblePopulationCount"] for state in playback["snapshots"][1:-1]]
        require(visible == expected, f"Native replay population by phase: saw {visible}, expected {expected}")
        report.update(visibleBySeek=visible, sourceFilesUnchanged=playback["sourceFileCountIncludingZip"],
                      sourceBytesUnchanged=playback["sourceBytesUnchanged"], passed=True)
        print(json.dumps(report, indent=2))
    except Exception as error:
        report["failure"] = str(error)
        raise
    finally:
        save(output / "results.json", report)


if __name__ == "__main__":
    main()
