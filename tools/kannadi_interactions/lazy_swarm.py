"""Describe imported swarm streams and cache only the block/channel requested."""

import gzip
import json
from pathlib import Path
from threading import Lock

from swarm_frames import SwarmWindow, recorded_frames, swarm_paths


INDEX = "swarm-sources.json"
_locks = [Lock() for _ in range(4)]


class SwarmSources:
    def __init__(self, runs, output, staged):
        self.output = output
        self.staged = staged
        self.folders = runs
        self.sources = {}
        self.saved_streams = {}
        self.windows = {}

    def add_block(self, entry, wall_start):
        run = entry["run"]
        if run not in self.sources:
            self.sources[run] = swarm_paths(self.folders[run])
        channels = self.sources[run]
        if channels:
            entry["swarmChannels"] = list(channels)
            self.windows[entry["key"]] = [wall_start, entry["n"], entry["worldUnitsPerMetre"]]

    def save(self, hz):
        active = {key.split("/")[0] for key in self.windows}
        for run in sorted(active.difference(self.saved_streams)):
            channels = {}
            for channel, paths in self.sources[run].items():
                entries = []
                for path in paths:
                    info = path.stat()
                    if self.staged:
                        target = Path("swarm-input") / run / path.name
                        dest = self.output / target
                        dest.parent.mkdir(parents=True, exist_ok=True)
                        path.replace(dest)
                    else:
                        target = path.resolve()
                    entries.append([str(target), info.st_size, info.st_mtime_ns])
                channels[channel] = entries
            self.saved_streams[run] = channels
        target = self.output / INDEX
        temp = target.with_suffix(".writing")
        temp.write_text(json.dumps({"hz": hz, "runs": self.saved_streams, "windows": self.windows}))
        temp.replace(target)


def swarm_cache(dataset, run, block, channel, every):
    """Return a gzip JSON file with [pose tick, flat X/Z positions] rows."""
    cache = dataset / "swarm-cache" / f"{run}_{block}_{channel}_{every}.json.gz"
    if cache.is_file():
        return cache
    with _locks[hash(cache) % len(_locks)]:
        if cache.is_file():
            return cache
        index = json.loads((dataset / INDEX).read_text())
        start, length, units = index["windows"][f"{run}/{block}"]
        paths = []
        for name, size, modified in index["runs"][run][channel]:
            path = dataset / name
            info = path.stat()
            if (info.st_size, info.st_mtime_ns) != (size, modified):
                raise ValueError("The original swarm stream changed. Import the folder again.")
            paths.append(path)
        window = SwarmWindow(block, start, length, units)
        frames = recorded_frames(None, [window], index["hz"], channels={channel: paths},
                                 every=every, strict=True)
        cache.parent.mkdir(exist_ok=True)
        temp = cache.with_suffix(".writing")
        try:
            with gzip.open(temp, "wt", encoding="utf-8", compresslevel=3) as stream:
                json.dump(frames[block].get(channel, []), stream, separators=(",", ":"), allow_nan=False)
            temp.replace(cache)
        finally:
            temp.unlink(missing_ok=True)
        return cache
