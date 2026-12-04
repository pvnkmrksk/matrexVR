"""Read Kannadi pose CSVs once into a compact, time-aligned analysis cache."""

import argparse
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
from pathlib import Path
import shutil
from tempfile import NamedTemporaryFile
import time

import numpy as np
from pyarrow import compute, csv
from replay_inputs import RIG_FILE, wall_seconds


METADATA = {"AnimalMetadata.json", "FlyMetaData.json"}
SAMPLE_HZ = 5
# Bump this when the sampled poses or the cache format change.
POSE_CACHE_VERSION = 1
COLUMN_TYPES = {
    "monotonicTime": "float64",
    "GameObjectPosX": "float64",
    "GameObjectPosZ": "float64",
    "GameObjectRotY": "float64",
    "trackerAppliedThisFrame": "bool",
    "trackerReceiveSequence": "int64",
    "CurrentTrial": "int64",
    "CurrentStep": "int64",
    "cumulativeStep": "int64",
    "ConfigFile": "string",
    "experimentPhase": "string",
    "swapElapsedSec": "string",
    "Current Time": "string",
}


def run_files(root):
    for folder in sorted(root.iterdir()):
        if not folder.is_dir():
            continue
        for path in sorted(folder.iterdir()):
            if path.name in METADATA or RIG_FILE.fullmatch(path.name):
                yield path


def _source_identity(info):
    return info.st_dev, info.st_ino, info.st_size, info.st_mtime_ns, info.st_ctime_ns


def extract(path, cache, run=None, *, pose_cache=None):
    target = cache / (run or path.parent.name) / (path.stem + ".npz")
    source_info = path.stat()
    if pose_cache is None and target.exists() and target.stat().st_mtime_ns >= source_info.st_mtime_ns:
        with np.load(target, allow_pickle=False) as previous:
            if "rejected_rows" in previous and int(previous["source_bytes"]) == source_info.st_size:
                return False
    stored = None
    if pose_cache is not None:
        identity = _source_identity(source_info)
        key = sha256(repr((POSE_CACHE_VERSION, str(path.absolute()), identity)).encode("utf-8")).hexdigest()
        stored = pose_cache / f"{key}.npz"
        if stored.is_file():
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(stored, target)
            if _source_identity(path.stat()) != identity:
                raise ValueError(f"{path.name} changed while preparing poses. Import the finalized recording again.")
            return True
    rejected_rows = 0

    def reject_incomplete_row(row):
        nonlocal rejected_rows
        if row.actual_columns >= row.expected_columns:
            return "error"
        rejected_rows += 1
        return "skip"

    table = csv.read_csv(
        path,
        read_options=csv.ReadOptions(use_threads=False),
        parse_options=csv.ParseOptions(invalid_row_handler=reject_incomplete_row),
        convert_options=csv.ConvertOptions(
            include_columns=list(COLUMN_TYPES),
            include_missing_columns=True,
            column_types=COLUMN_TYPES,
        ),
    )
    if not table.num_rows:
        raise ValueError(f"No data rows in {path}")
    t = table["monotonicTime"].to_numpy()
    if table["monotonicTime"].null_count == table.num_rows:
        try:
            t = np.fromiter((wall_seconds(value) for value in table["Current Time"].to_pylist()), float)
        except (ValueError, TypeError) as error:
            raise ValueError(f"No usable recording clock in {path.name}") from error
    if any(table[key].null_count == table.num_rows for key in ("GameObjectPosX", "GameObjectPosZ")):
        raise ValueError(f"Missing X/Z pose columns in {path.name}")
    if not np.all(np.isfinite(t)) or np.any(np.diff(t) < 0):
        raise ValueError(f"Unusable monotonic time in {path}")
    ticks = np.floor(t * SAMPLE_HZ).astype(np.int64)
    starts = np.r_[0, np.flatnonzero(np.diff(ticks)) + 1]
    ends = np.r_[starts[1:] - 1, len(ticks) - 1]
    samples = table.take(ends)
    receive = table["trackerReceiveSequence"].fill_null(-1).to_numpy()
    applied = table["trackerAppliedThisFrame"].fill_null(False).to_numpy()
    # The sequence must advance in the bin. A repeated cached pose does not qualify.
    advances = (receive >= 0) & (receive != np.r_[-1, receive[:-1]])
    displacement_source = np.logical_or.reduceat(advances, starts)
    data = {
        "tick": ticks[ends],
        "valid": np.logical_or.reduceat(applied, starts) & displacement_source,
        "rows": table.num_rows,
        "rejected_rows": rejected_rows,
        "source_bytes": source_info.st_size,
        "swap_rows": int(compute.sum(compute.not_equal(table["swapElapsedSec"], "")).as_py() or 0),
        "first_wall": table["Current Time"][0].as_py(),
        "last_wall": table["Current Time"][-1].as_py(),
        "first_monotonic": t[0],
    }
    for key in ("GameObjectPosX", "GameObjectPosZ", "GameObjectRotY"):
        data[key] = samples[key].to_numpy()
    data["monotonicTime"] = t[ends]
    for key in ("CurrentTrial", "CurrentStep", "cumulativeStep"):
        data[key] = samples[key].fill_null(-1).to_numpy()
    for key in ("ConfigFile", "experimentPhase"):
        coded = samples[key].combine_chunks().dictionary_encode()
        data[key] = coded.indices.fill_null(-1).to_numpy().astype(np.int16)
        data[key + "_labels"] = np.asarray(coded.dictionary.to_pylist(), dtype=str)
    target.parent.mkdir(parents=True, exist_ok=True)
    temporary = target.with_suffix(".writing.npz")
    np.savez_compressed(temporary, **data)
    temporary.replace(target)
    if stored is not None:
        if _source_identity(path.stat()) != identity:
            raise ValueError(f"{path.name} changed while preparing poses. Import the finalized recording again.")
        stored.parent.mkdir(parents=True, exist_ok=True)
        with NamedTemporaryFile(dir=stored.parent, suffix=".writing", delete=False) as pending:
            temp = Path(pending.name)
        try:
            shutil.copyfile(target, temp)
            temp.replace(stored)
        finally:
            temp.unlink(missing_ok=True)
    return False


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data", required=True, type=Path)
    parser.add_argument("--cache", required=True, type=Path)
    parser.add_argument("--source", type=Path, help="Verify source paths and sizes.")
    parser.add_argument("--wait-for-copy", action="store_true", help="Wait for data if a copy is still running.")
    parser.add_argument("--workers", type=int, default=5)
    args = parser.parse_args()
    expected = (
        {path.relative_to(args.source): path.stat().st_size for path in run_files(args.source)}
        if args.source else None
    )
    done = set()
    last_progress = time.monotonic()
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        while True:
            local = list(run_files(args.data))
            if expected is not None:
                extra = [p for p in local if p.relative_to(args.data) not in expected]
                if extra:
                    raise ValueError(f"{len(extra)} local files are absent from this source snapshot. Use a fresh work directory.")
            pending = [
                p for p in local
                if p not in done and (expected is None or expected.get(p.relative_to(args.data)) == p.stat().st_size)
            ]
            list(pool.map(lambda p: extract(p, args.cache) if RIG_FILE.fullmatch(p.name) else None, pending))
            done.update(pending)
            if pending:
                last_progress = time.monotonic()
                print(f"Verified {len(done)} selected files and cached their pose CSVs", flush=True)
            if expected is None or len(done) == len(expected):
                break
            if not args.wait_for_copy or time.monotonic() - last_progress > 300:
                raise ValueError(f"{len(expected) - len(done)} source paths or sizes did not match the local copy.")
            time.sleep(5)
    if expected is not None:
        print(f"Local copy verified by path and file size against {len(expected)} source files ({sum(expected.values()):,} bytes)")


if __name__ == "__main__":
    main()
