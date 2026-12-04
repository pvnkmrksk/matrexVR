"""Names and clock formats used by the local MATREX replay importer."""

from datetime import datetime, timezone
from csv import DictReader
import math
from pathlib import PurePosixPath
import re

RUN = re.compile(r"\d{8}_\d{6}")
RIG_FILE = re.compile(r"\d{8}_\d{6}_[^/]+?_VR([1-9]|1[0-6])(?:[ _-][^/]*)?_\.csv", re.I)
TOP_ANNOTATIONS = {
    "sequenceConfig.json", "experiment_phases.jsonl", "recording_manifest.json",
    "config_manifest.json", "system_config.json", "AnimalMetadata.json", "FlyMetaData.json",
    "reproducibility.json", "companion_provenance.json", "runtime_trace.log", "RUN_NOTE.txt",
    "replay_contract.json",
}


def is_swarm_file(name):
    return "simulatedlocustdata" in name.lower() and name.lower().endswith((".csv", ".csv.gz", ".matpop"))


def is_annotation(path):
    return (
        (len(path.parts) == 1 and (path.name in TOP_ANNOTATIONS
          or path.name.endswith(("_sequenceConfig.json", "_system_config.json"))))
        or (path.parts[:2] == ("Configs", "Files") and path.suffix.lower() == ".json")
    )


def upload_path(name):
    if not name or len(name) > 1024 or any(p in {"", ".", ".."} for p in name.split("/")) or "\\" in name:
        raise ValueError("Invalid folder entry.")
    if any(ord(c) < 32 for c in name):
        raise ValueError("Invalid folder entry.")
    path = PurePosixPath(name)
    if RIG_FILE.fullmatch(path.name) or is_swarm_file(path.name):
        return path
    for i in range(len(path.parts)):
        if is_annotation(PurePosixPath(*path.parts[i:])):
            return path
    return None


def wall_seconds(value):
    """Use one neutral time base for the pose and swarm logs' shared wall clock."""
    dt = datetime.fromisoformat(value[:26])
    return dt.replace(tzinfo=timezone.utc).timestamp()


def pose_clock_offset(path):
    """Recover the clock offset from the same raw pose row on both clocks."""
    try:
        with path.open(encoding="utf-8-sig", newline="") as stream:
            row = next(DictReader(stream))
        wall = wall_seconds(row["Current Time"])
        mono = float(row["monotonicTime"])
        return wall - mono if math.isfinite(mono) else None
    except (OSError, KeyError, ValueError, TypeError, StopIteration, UnicodeError):
        return None
