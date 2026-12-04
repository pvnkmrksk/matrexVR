"""Prepare and encode full-screen forward views from the private Bogong case catalog."""

import argparse
import json
from pathlib import Path
import subprocess
import sys

from PIL import Image

from prepare_capture import packet


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n")


def prepare(args):
    visual = args.visual.resolve()
    work = visual / "work" / "cinema"
    work.mkdir(parents=True, exist_ok=True)
    catalog = {case["key"]: case for case in json.loads((visual / "cases.json").read_text())}
    jobs = []
    for key in args.select:
        case = catalog[key]
        source = json.loads((visual / "work" / key / "capture.json").read_text())
        frame_packet = work / "packets" / key
        packet(args.study.resolve(), frame_packet, case["id"], source["start"],
               args.seconds if args.seconds is not None else case["seconds"], args.fps, args.speed,
               illustrate=case.get("illustrate", False),
               tracks=args.study / "Raw recordings" / case["trackSource"] if case.get("trackSource") else None)
        jobs.append(dict(key=key, packet=str(frame_packet), output=str(work / "frames" / key),
                         width=args.width, height=args.height, faces="F",
                         poster=case.get("poster", case["seconds"] * .68)))
    write_json(work / "capture-jobs.json", jobs)
    print(work / "capture-jobs.json")


def encode(args):
    visual = args.visual.resolve()
    work = visual / "work" / "cinema"
    output = visual / "cinema"
    output.mkdir(exist_ok=True)
    jobs = json.loads((work / "capture-jobs.json").read_text())
    evidence = []
    for job in jobs:
        key = job["key"]
        frames = Path(job["output"])
        meta = json.loads((Path(job["packet"]) / "capture.json").read_text())
        receipt = json.loads((frames / "render-receipt.json").read_text())
        count = meta["frame_count"]
        expected = (job["width"], job["height"])
        paths = sorted(frames.glob("frame-*.png"))
        if len(paths) != count or receipt["frames"] != count or receipt["faceOrder"] != "F":
            raise ValueError(f"{key} does not have a complete forward-view capture.")
        for index, path in enumerate(paths):
            with Image.open(path) as frame:
                if path.name != f"frame-{index:05d}.png" or frame.size != expected:
                    raise ValueError(f"Unexpected capture frame {path.name} at index {index}.")
        target = output / f"{key}.mp4"
        temporary = work / f"{key}.encoding.mp4"
        subprocess.run([
            "ffmpeg", "-v", "error", "-nostdin", "-y", "-framerate", str(meta["fps"]),
            "-i", str(frames / "frame-%05d.png"), "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
            "-c:v", "libx264", "-preset", "fast", "-crf", "13", "-tune", "grain", "-threads", "4",
            "-color_range", "tv", "-colorspace", "bt709", "-color_trc", "iec61966-2-1", "-color_primaries", "bt709",
            "-movflags", "+faststart", str(temporary),
        ], check=True)
        stream = json.loads(subprocess.check_output([
            "ffprobe", "-v", "error", "-of", "json", "-select_streams", "v:0", "-show_streams", str(temporary),
        ]))["streams"][0]
        if (stream["width"], stream["height"]) != expected or int(stream["nb_frames"]) != count:
            raise ValueError(f"Encoded geometry or frame count differs for {key}.")
        temporary.replace(target)
        index = min(count - 1, round(job["poster"] * meta["fps"] / meta["speed"]))
        still = output / f"{key}.png"
        still.write_bytes(paths[index].read_bytes())
        evidence.append(dict(key=key, id=meta["id"], video=target.name, still=still.name,
                             source_start=meta["start"], source_seconds=meta["seconds"], speed=meta["speed"],
                             fps=meta["fps"], poster_source_time=meta["start"] + index * meta["speed"] / meta["fps"],
                             video_seconds=float(stream["duration"]), render=receipt))
        print(target)
    write_json(output / "cinema-media.json", evidence)


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    actions = parser.add_subparsers(dest="action", required=True)
    make = actions.add_parser("prepare", help="Prepare archived pose packets and a Unity job file.")
    make.add_argument("--visual", required=True, type=Path)
    make.add_argument("--study", required=True, type=Path)
    make.add_argument("--select", nargs="+", required=True)
    make.add_argument("--width", type=int, default=1920)
    make.add_argument("--height", type=int, default=1080)
    make.add_argument("--seconds", type=float)
    make.add_argument("--fps", type=int, default=24)
    make.add_argument("--speed", type=float, default=.25)
    finish = actions.add_parser("encode", help="Verify Unity output and encode complete movies.")
    finish.add_argument("--visual", required=True, type=Path)
    args = parser.parse_args(argv)
    if args.action == "prepare":
        if args.width % 2 or args.height % 2 or min(args.width, args.height, args.fps, args.speed) <= 0:
            parser.error("The video requires positive even dimensions, frame rate and speed.")
        prepare(args)
    else:
        encode(args)


if __name__ == "__main__":
    main(sys.argv[1:])
