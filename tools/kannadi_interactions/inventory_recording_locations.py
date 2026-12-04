"""Find loose and archived MATREX recordings without changing the source disk."""

import argparse
from collections import defaultdict
import csv
from datetime import date
import gzip
from io import TextIOWrapper
import json
import os
from pathlib import Path, PurePosixPath
from zipfile import BadZipFile, ZipFile

from import_recording import pose_clock_bounds
from replay_inputs import RIG_FILE, RUN


def pose_date(stream):
    reader = csv.DictReader(stream)
    if not {"Current Time", "GameObjectPosX", "GameObjectPosZ"}.issubset(reader.fieldnames or ()):
        return None
    for row in reader:
        if value := row.get("Current Time"):
            try:
                return date.fromisoformat(value[:10]).isoformat()
            except ValueError:
                return None
    return None


def run_span(files):
    edges = [edge for path in files if (edge := pose_clock_bounds(path)) is not None]
    clocks = {name for name, _, _ in edges}
    if len(clocks) == 1:
        return round(max(end for _, _, end in edges) - min(start for _, start, _ in edges),3)
    if edges:
        return round(max(end-start for _,start,end in edges),3)
    return None


def audit(root, since):
    streams, dated_folders = defaultdict(list), set()
    archives, other_archives, pointers, renamed, skipped, errors = [], [], [], [], [], []
    examined, directories = 0, 0
    date_key = since.strftime("%Y%m%d")

    def date_from_stream(stream, location):
        recorded = pose_date(stream)
        if recorded and recorded >= since.isoformat():
            renamed.append({"path":location,"recorded_date":recorded})

    for folder, children, names in os.walk(root,onerror=lambda error:errors.append(str(error)),followlinks=False):
        directories += 1
        parent = Path(folder)
        if RUN.fullmatch(parent.name) and parent.name[:8] >= date_key:
            dated_folders.add(parent)
        for name in [*children,*names]:
            path = parent / name
            if path.is_symlink():
                skipped.append(str(path.relative_to(root)))
        for name in names:
            examined += 1
            path = parent / name
            location = str(path.relative_to(root))
            if path.is_symlink() or not path.is_file() or name.startswith("._"):
                continue
            if RIG_FILE.fullmatch(name) and name[:8] >= date_key:
                streams[(name[:15],parent)].append(path)
                continue
            lower = name.lower()
            try:
                if lower.endswith((".zip", ".zipx")):
                    found = defaultdict(int)
                    with ZipFile(path) as archive:
                        for item in archive.infolist():
                            member = PurePosixPath(item.filename).name
                            canonical = RIG_FILE.fullmatch(member)
                            if canonical:
                                found[member[:15]] += 1
                            if member.lower().endswith(".csv") and item.file_size and (not canonical or member[:8]<date_key):
                                with archive.open(item) as source, TextIOWrapper(source,encoding="utf-8-sig",errors="replace") as stream:
                                    date_from_stream(stream,f"{location}:{item.filename}")
                    archives.append({"path":location,"pose_runs":dict(sorted(found.items())),
                                     "since_runs":[run for run in sorted(found) if run[:8]>=date_key]})
                elif lower.endswith((".csv", ".csv.gz")):
                    opener = gzip.open if lower.endswith(".gz") else open
                    with opener(path,"rt",encoding="utf-8-sig",errors="replace") as stream:
                        date_from_stream(stream,location)
                elif lower.startswith("rundata") and path.stat().st_size <= 4096:
                    value = path.read_bytes()
                    if value.startswith(b"IntxLNK\x01"):
                        pointers.append({"path":location,"target":value[8:].decode("utf-16-le",errors="replace").rstrip("\0")})
                elif lower.endswith((".dmg", ".tar", ".tar.gz", ".tgz", ".7z", ".rar", ".iso")):
                    other_archives.append({"path":location,"bytes":path.stat().st_size})
            except (OSError,ValueError,RuntimeError,BadZipFile,csv.Error) as error:
                errors.append(f"{location}: {error}")

    recordings = []
    for (run,folder), files in sorted(streams.items()):
        try:
            seconds = run_span(files)
        except (OSError,ValueError,UnicodeError,csv.Error) as error:
            seconds = None
            errors.append(f"{folder.relative_to(root)}: {error}")
        recordings.append({"run":run,"path":str(folder.relative_to(root)),"pose_files":len(files),"seconds":seconds})
    without_poses = [str(folder.relative_to(root)) for folder in sorted(dated_folders)
                     if not any(path.is_relative_to(folder) for _,path in streams)]
    return {"since":since.isoformat(),"files":examined,"folders":directories,"loose_recordings":recordings,
            "zips":archives,"other_archives":other_archives,"linux_pointers":pointers,"renamed_pose_csvs":renamed,
            "dated_folders_without_poses":without_poses,"symlinks_not_followed":skipped,"errors":errors}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root",type=Path)
    parser.add_argument("--since",type=date.fromisoformat,required=True)
    parser.add_argument("--output",type=Path,required=True)
    args = parser.parse_args()
    if not args.root.is_dir():
        parser.error(f"Recording drive is unavailable: {args.root}")
    result = audit(args.root.resolve(),args.since)
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(result,indent=2)+"\n")
    found = {row['run'] for row in result['loose_recordings']}
    print(f"Scanned {result['files']:,} files and {len(result['zips'])} ZIP indexes. "
          f"Found {len(found)} distinct loose runs since {result['since']}.")


if __name__ == "__main__":
    main()
