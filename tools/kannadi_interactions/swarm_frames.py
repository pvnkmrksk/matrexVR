"""Index generated swarm frames on the same 5 Hz wall-clock grid as the poses."""

from bisect import bisect_right
import csv
import gzip
import math
import re
import warnings
from dataclasses import dataclass

from replay_inputs import is_swarm_file, wall_seconds
from swarm_matpop import sampled_positions


@dataclass(frozen=True)
class SwarmWindow:
    number: int
    review_wall_start: float
    frame_count: int
    world_units_per_m: float


def swarm_paths(folder):
    channels = {}
    for path in sorted(folder.iterdir()):
        if is_swarm_file(path.name) and path.is_file():
            vr = re.search(r"SimulatedLocustsVR(\d+)(?:_|\.)", path.name, re.I)
            channel = f"VR{int(vr[1])}" if vr else "Shared"
            channels.setdefault(channel, []).append(path)
    return dict(sorted(channels.items(), key=lambda row: (row[0] != "Shared", int(row[0][2:]) if row[0] != "Shared" else 0)))


def recorded_frames(folder, epochs, hz, *, channels=None, every=1, strict=False, recover_unfinished=False):
    timelines = {epoch.number: {} for epoch in epochs}
    timed = [epoch for epoch in epochs if epoch.review_wall_start is not None]
    starts = [epoch.review_wall_start for epoch in timed]
    frame_counts = [epoch.frame_count for epoch in timed]
    if not timed:
        return timelines
    stops = [start + count / hz for start, count in zip(starts, frame_counts)]

    def intersects(first, last):
        return any(last >= start - 1e-5 and first < stop for start, stop in zip(starts, stops))

    def time_slot(time):
        index = bisect_right(starts, time) - 1
        if index < 0:
            return
        epoch = timed[index]
        tick = math.floor((time - starts[index]) * hz + 1e-5)
        if 0 <= tick < frame_counts[index] and tick % every == 0:
            return index, tick

    def store(key, points, stream):
        time, _ = key
        slot = time_slot(time)
        if slot is not None:
            index, tick = slot
            epoch = timed[index]
            streams = timelines[epoch.number].setdefault(tick, {})
            if stream not in streams or time >= streams[stream][0]:
                cm = 100 / epoch.world_units_per_m
                streams[stream] = (time, [round(value * cm, 3) for value in points])

    inputs = swarm_paths(folder) if channels is None else channels
    for channel, path in ((channel, path) for channel, paths in inputs.items() for path in paths):
        opener = gzip.open if path.suffix.lower() == ".gz" else open
        stream_id = (channel, path.name)
        try:
            if path.suffix.lower() == ".matpop":
                # Merge only complete streams. A damaged selected frame must
                # not leave a partially ingested overlay.
                with path.open("rb") as stream:
                    samples = list(sampled_positions(stream,time_slot,intersects,recover_unfinished=recover_unfinished))
                for time, points in samples:
                    store((time, None), points, stream_id)
                continue
            with opener(path, "rt", encoding="utf-8-sig", newline="") as stream:
                rows = csv.DictReader(stream)
                if not {"Timestamp", "X", "Z"}.issubset(rows.fieldnames or ()):
                    raise ValueError("Unsupported generated swarm CSV header")
                key, stamp, points = None, None, []
                for row in rows:
                    try:
                        if row["Timestamp"] != stamp:
                            time = wall_seconds(row["Timestamp"])
                            stamp = row["Timestamp"]
                        x, z = float(row["X"]), float(row["Z"])
                    except (ValueError, TypeError):
                        continue
                    if not math.isfinite(x) or not math.isfinite(z):
                        continue
                    next_key = time, row.get("UnityFrame")
                    if key is not None and key != next_key:
                        store(key, points, stream_id)
                        points = []
                    key = next_key
                    points.extend((x, z))
                if key is not None:
                    store(key, points, stream_id)
        except (OSError, EOFError, UnicodeError, ValueError) as error:
            if strict:
                raise ValueError(f"Could not read generated swarm file {path.name}: {error}") from error
            warnings.warn(f"Could not read generated swarm file {path.name}: {error}")
    results = {}
    for number, frames in timelines.items():
        channels = {}
        for tick, streams in sorted(frames.items()):
            per_frame = {}
            for (channel, _), (_, points) in streams.items():
                if points:
                    per_frame.setdefault(channel, []).extend(points)
            for channel, points in per_frame.items():
                channels.setdefault(channel, []).append([tick, points])
        results[number] = dict(sorted(channels.items(), key=lambda row: (row[0] != "Shared", int(row[0][2:]) if row[0].startswith("VR") else 0)))
    return results
