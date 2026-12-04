"""Bake recorded swarm overlays into self-contained replay chunks."""

import argparse
from base64 import b64encode
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
from pathlib import Path
from tempfile import NamedTemporaryFile
from time import sleep
import zlib

from lazy_swarm import INDEX
from replay_web import CATALOG
from swarm_frames import SwarmWindow, recorded_frames


def write_replay_chunk(directory, prefix, payload):
    return write_replay_bytes(directory,prefix,json.dumps(payload,separators=(",", ":")).encode())


def write_replay_bytes(directory, prefix, payload):
    packed = b64encode(zlib.compress(payload,4)).decode("ascii")
    name = f"{prefix}_{sha256(packed.encode()).hexdigest()[:16]}"
    path = directory / f"{name}.js"
    if not path.is_file():
        with NamedTemporaryFile(mode="w",dir=directory,delete=False) as stream:
            stream.write(f'window.kannadiRecordings["{name}"]="{packed}";\n')
            temporary=Path(stream.name)
        temporary.replace(path)
    return name


def bake_run(run, index, output, refresh=False):
    mapping = output / f"{run}.json"
    if mapping.is_file() and not refresh:
        return False
    windows = [SwarmWindow(int(key.split("/")[1]), *values) for key, values in index["windows"].items()
               if key.startswith(run+"/")]
    windows.sort(key=lambda window: window.review_wall_start)
    channels = index["runs"].get(run, {})
    chunks = output / "recording-data"
    chunks.mkdir(exist_ok=True)

    def bake_channel(row):
        channel, sources = row
        files = []
        for name, size, modified in sources:
            path = Path(name)
            if not path.is_absolute():
                path = index["root"] / path
            stat = path.stat()
            if (stat.st_size, stat.st_mtime_ns) != (size, modified):
                raise ValueError(f"Swarm source changed after import: {path.name}")
            files.append(path)
        frames = recorded_frames(None,windows,index["hz"],channels={channel:files},recover_unfinished=True)
        return {f"{run}/{block}": (channel, write_replay_chunk(chunks, f"swarm_{run}_{block}", streams[channel]))
                for block, streams in frames.items() if channel in streams}

    by_block = {}
    with ThreadPoolExecutor(max_workers=3) as pool:
        for result in pool.map(bake_channel, channels.items()):
            for block, (channel, name) in result.items():
                by_block.setdefault(block, {})[channel] = name
    temporary = mapping.with_suffix(".writing")
    temporary.write_text(json.dumps(by_block, indent=2)+"\n")
    temporary.replace(mapping)
    print(f"Baked {run} · {sum(map(len,by_block.values()))} recorded swarm streams", flush=True)
    return True


def bake_dataset(source, output, follow_import=False, refresh=()):
    output.mkdir(parents=True, exist_ok=True)
    while True:
        catalog_path = source / CATALOG
        if not catalog_path.is_file() and follow_import:
            sleep(2)
            continue
        catalog = json.loads(catalog_path.read_text())
        index_path = source / INDEX
        index = json.loads(index_path.read_text()) if index_path.is_file() else {"runs": {}, "windows": {}, "hz":catalog["hz"]}
        index["root"] = source
        runs={block["run"] for block in catalog["blocks"]}
        for run in sorted(runs if not refresh else runs.intersection(refresh)):
            bake_run(run,index,output,refresh=run in refresh)
        if not follow_import or catalog.get("importProgress", {}).get("state") != "building":
            break
        sleep(2)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--follow-import", action="store_true")
    parser.add_argument("--refresh-run",action="append",default=[],help="Rebuild selected run overlays.")
    args = parser.parse_args()
    bake_dataset(args.source.resolve(),args.output,args.follow_import,args.refresh_run)


if __name__ == "__main__":
    main()
