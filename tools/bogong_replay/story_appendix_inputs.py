#!/usr/bin/env python3
"""Export archive packet coordinates and panorama crops for the replay appendix."""

import argparse
import json
from pathlib import Path

from PIL import Image

from evidence import wrap_deg
from render_flight import read_packet


DOT_CASES = ("angular-100", "angular-64")
REPLAY_CASES = ("field-replay-mw", "recorded-replay")


def samples(frames, seconds, *, include_end=False):
    duration = frames[-1].time - frames[0].time
    step = max(1, round((len(frames) - 1) / duration * seconds))
    subset = frames[::step]
    if include_end and subset[-1] is not frames[-1]:
        subset.append(frames[-1])
    return subset


def horizontal(position):
    return round(float(position[0]), 3), round(float(position[2]), 3)


def export(visual):
    source = visual / "work"
    output = visual / "cinema" / "work"
    output.mkdir(parents=True, exist_ok=True)
    evidence = {}
    for key in DOT_CASES:
        packet = list(read_packet(source / key))
        evidence[key] = {
            "yaw": [[round(frame.time, 3), round(float(wrap_deg(frame.euler[1])), 3)]
                    for frame in samples(packet, 0.025, include_end=True)],
        }

    for key in REPLAY_CASES:
        folder = source / key
        meta = json.loads((folder / "capture.json").read_text())
        units_per_metre = meta["effective_settings"]["worldUnitsPerMetre"]
        if units_per_metre <= 0:
            raise ValueError(f"{key} has no valid world-to-metre scale")
        packet = list(read_packet(folder))
        origin = packet[0].position
        evidence[key] = {
            "start": round(packet[0].time, 3),
            "end": round(packet[-1].time, 3),
            "pose": [horizontal((frame.position - origin) / units_per_metre)
                     for frame in samples(packet, 0.05, include_end=True)],
            "agents": [horizontal((agent[:3] - origin) / units_per_metre)
                       for frame in samples(packet, 0.5)
                       for agent in frame.agents],
        }

    (output / "appendix-packets.json").write_text(json.dumps(evidence, allow_nan=False) + "\n")
    # These are the two labeled panorama image cells in science_panels.early_controls.
    with Image.open(visual / "figures" / "early-control-schematics.png") as composite:
        for key, x in (("bright", 438), ("dark", 876)):
            composite.crop((x, 45, x + 428, 324)).save(output / f"appendix-{key}-panorama.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--visual", required=True, type=Path)
    export(parser.parse_args().visual)


if __name__ == "__main__":
    main()
