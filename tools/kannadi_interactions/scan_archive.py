"""Inventory archived MATREX run roots and cache their pose CSVs in one pass."""

import argparse
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor, as_completed
import csv
from dataclasses import dataclass
import os
from pathlib import Path, PurePosixPath
import shutil
import zipfile
import zlib

from extract import RIG_FILE, extract
from replay_inputs import RUN, is_annotation


@dataclass
class Source:
    directory: Path | None
    archive: Path | None
    run: str
    members: list


def inventory(root):
    directories, archives = {}, {}
    def fail(error):
        raise error
    for folder, children, names in os.walk(root, onerror=fail):
        directory = Path(folder)
        children[:] = [name for name in children if not name.startswith(".")]
        if RUN.fullmatch(directory.name):
            relative = directory.relative_to(root)
            directories[relative if relative.parts else Path(directory.name)] = directory
            children.clear()
        for name in names:
            if name.endswith(".zip") and RUN.fullmatch(Path(name).stem):
                path = directory / name
                archives[path.relative_to(root).with_suffix("")] = path

    sources = []
    for key in sorted(directories.keys() | archives.keys()):
        archive = archives.get(key)
        members = []
        if archive:
            with zipfile.ZipFile(archive) as zipped:
                members = [i for i in zipped.infolist() if not i.is_dir()]
        sources.append((key, Source(directories.get(key), archive, key.name, members)))
    return sources


def zip_relative(member, run):
    parts = PurePosixPath(member.filename).parts
    if not parts or ".." in parts or parts[0] == "/":
        raise ValueError(f"Unsafe archive path {member.filename!r}")
    return Path(*(parts[1:] if parts[0] == run and len(parts) > 1 else parts))


def write_csv(path, rows):
    if not rows:
        path.write_text("")
        return
    with path.open("w", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def crc32_file(path):
    checksum = 0
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            checksum = zlib.crc32(chunk, checksum)
    return checksum


def verify_archives(checks, threads, output):
    def compare(item):
        loose, expected, size, archive = item
        identical = loose.stat().st_size == size and crc32_file(loose) == expected
        return dict(archive=str(archive), loose_csv=str(loose), bytes=size, crc32_match=int(identical))
    with ThreadPoolExecutor(max_workers=threads) as pool:
        rows = list(pool.map(compare, checks))
    write_csv(output / "archive_duplicate_check.csv", rows)
    if any(not row["crc32_match"] for row in rows):
        raise ValueError("A loose CSV differs from its ZIP counterpart. Review archive_duplicate_check.csv.")


def cache_source(root, output, cached, workers, *, sources=None, pose_cache=None, run_ready=None):
    if sources is None:
        sources = inventory(root)
    seen = defaultdict(list)
    for rel, source in sources:
        seen[source.run].append(rel)
    conflicts = {run: paths for run, paths in seen.items() if len(paths) > 1}
    if conflicts:
        raise ValueError(f"Run IDs occur under distinct paths: {conflicts}")

    rows, tasks, checks, sizes = [], [], [], {}
    for rel, source in sources:
        run = source.run
        parents = rel.parts[:-1]
        build = parents.index("Builds") if "Builds" in parents else -1
        title = parents[build + 1] if 0 <= build < len(parents) - 1 else "Main RunData"
        annotations = output / "annotations" / run
        annotations.mkdir(parents=True, exist_ok=True)
        pose_files = {}
        cache = output / "cache"

        if source.directory:
            for path in source.directory.iterdir():
                if RIG_FILE.fullmatch(path.name):
                    pose_files[path.name] = path
                elif is_annotation(Path(path.name)) and path.is_file():
                    shutil.copyfile(path, annotations / path.name)
            for path in (source.directory / "Configs" / "Files").rglob("*.json"):
                target = annotations / path.relative_to(source.directory)
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(path, target)
        if source.archive:
            with zipfile.ZipFile(source.archive) as zipped:
                for member in source.members:
                    name = zip_relative(member, run)
                    if len(name.parts) == 1 and RIG_FILE.fullmatch(name.name):
                        if name.name in pose_files:
                            checks.append((pose_files[name.name], member.CRC, member.file_size, source.archive))
                        else:
                            target = output / "zip_pose" / run / name
                            target.parent.mkdir(parents=True, exist_ok=True)
                            with zipped.open(member) as stream, target.open("wb") as file:
                                shutil.copyfileobj(stream, file)
                            pose_files[name.name] = target
                    if is_annotation(name) and not (annotations / name).exists():
                        target = annotations / name
                        target.parent.mkdir(parents=True, exist_ok=True)
                        with zipped.open(member) as stream, target.open("wb") as file:
                            shutil.copyfileobj(stream, file)

        pose_sizes = {path: path.stat().st_size for path in pose_files.values()}
        sizes.update(pose_sizes)
        rows.append({
            "run": run, "date": run[:8], "build": title,
            "source_directory": source.directory.relative_to(root).as_posix() if source.directory else rel.as_posix(),
            "zip_archive": str(source.archive.relative_to(root)) if source.archive else "",
            "pose_csvs": len(pose_files), "pose_bytes": sum(pose_sizes.values()),
        })
        if cached and rel.parts[0] != "Builds" and (cached / run).is_dir():
            for path in pose_files.values():
                cached_file = cached / run / (path.stem + ".npz")
                if not cached_file.is_file() or cached_file.stat().st_mtime_ns < path.stat().st_mtime_ns:
                    tasks.append((path, cache, run))
                    continue
                target = cache / run / cached_file.name
                target.parent.mkdir(parents=True, exist_ok=True)
                if not target.exists():
                    shutil.copy2(cached_file, target)
        else:
            tasks.extend((path, cache, run) for path in pose_files.values())

    write_csv(output / "run_inventory.csv", rows)
    print(f"Inventoried {len(rows)} runs and {sum(r['pose_csvs'] for r in rows)} pose files", flush=True)
    total_size = sum(sizes[path] for path, _, _ in tasks)
    print(f"Preparing {len(tasks)} source pose files ({total_size / 10**9:.2f} GB)", flush=True)
    errors, read_bytes, reused = [], 0, 0
    remaining = Counter(run for _, _, run in tasks)
    failed_runs = set()
    with ThreadPoolExecutor(max_workers=workers) as pool:
        pending = {pool.submit(extract, *task, pose_cache=pose_cache): (task[0], task[2]) for task in tasks}
        for i, future in enumerate(as_completed(pending), 1):
            path, run = pending[future]
            try:
                if future.result():
                    reused += 1
                else:
                    read_bytes += sizes[path]
            except Exception as error:
                errors.append({"file": str(path), "error": str(error)})
                failed_runs.add(run)
            if i % 32 == 0 or i == len(pending):
                print(f"Processed {i}/{len(pending)} files · {read_bytes / 10**9:.2f} GB read · {reused} reused", flush=True)
            remaining[run] -= 1
            if run_ready and remaining[run] == 0 and run not in failed_runs:
                run_ready(run)
    write_csv(output / "cache_errors.csv", errors)
    if errors:
        raise ValueError(f"{len(errors)} pose files could not be read. {errors[0]['error']}")
    verify_archives(checks, workers, output)
    print(f"Verified {len(checks)} ZIP pose duplicates by CRC-32", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--reuse-cache", type=Path)
    parser.add_argument("--workers", type=int, default=8)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    cache_source(args.root, args.output, args.reuse_cache, args.workers)


if __name__ == "__main__":
    main()
