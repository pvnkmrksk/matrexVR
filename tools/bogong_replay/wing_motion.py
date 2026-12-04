"""Build a matched, magnified wingbeat control from archived Bogong stimulus settings."""

import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess

import numpy as np
from PIL import Image, ImageDraw, ImageFont


WIDTH, HEIGHT, RENDER_HEIGHT, RENDER_TOP = 1280, 720, 418, 214
FOOTER_TOP = 590
SECONDS, FPS = 14, 24
BACKGROUND, IVORY, MUTED, GUIDE = "#10131a", "#f4f0e7", "#b3bbcc", "#3e4656"
AMBER, SLATE = "#f4bc82", "#b6c8df"
HISTORICAL = "78c7ee0e"
MESH = "Assets/Scripts/Swarm/BogongMothMesh.cs"
SHADER = "Assets/Resources/Bogong/BatchedMoth.shader"


def load_json(path):
    return json.loads(path.read_text())


def dump_json(path, value):
    path.write_text(json.dumps(value, indent=2) + "\n")


def area(visual):
    return visual.resolve() / "cinema" / "work" / "wing-motion"


def archived_swarm(visual, key):
    meta = load_json(visual / "work" / key / "capture.json")
    snapshot = Path(meta["pose"]).parent / "Configs" / "Files" / meta["config"]
    manifest = load_json(Path(meta["pose"]).parent / "config_manifest.json")
    candidate = next(entry for entry in manifest["files"] if entry["sourceRelativePath"] == meta["config"] and entry["consumed"])
    sha256 = hashlib.sha256(snapshot.read_bytes()).hexdigest()
    if candidate["sha256"] != sha256:
        raise ValueError(f"Archived effective config checksum differs for {key}.")
    config = load_json(snapshot)
    if config["swarm"] != meta["effective_settings"]["swarm"]:
        raise ValueError(f"Archived and prepared swarm configuration differs for {key}.")
    return config["swarm"], dict(case=key, presentation=meta["id"], configuration=meta["configuration_id"],
                                 archiveFile=str(snapshot), sha256=sha256)


def original(repo, revision, file):
    return subprocess.check_output(["git", "-C", str(repo), "show", f"{revision}:{file}"])


def prepare(args):
    visual, project = args.visual.resolve(), args.project.resolve()
    if not (project / "KANNADI_VALIDATION_COPY").is_file():
        raise ValueError("Use a marked disposable capture project.")
    work = area(visual)
    work.mkdir(parents=True, exist_ok=True)
    flapping, flapping_evidence = archived_swarm(visual, args.flapping)
    static, static_evidence = archived_swarm(visual, args.static)
    visual_flap, visual_static = flapping["bogongVisual"], static["bogongVisual"]
    if visual_flap["flapFrequencyHz"] != 30 or visual_static["flapFrequencyHz"] != 0:
        raise ValueError("Select the paired 30 Hz and 0 Hz configurations.")
    if flapping != dict(static, bogongVisual=dict(visual_static, flapFrequencyHz=30)):
        raise ValueError("The archived swarm settings must match apart from flapFrequencyHz.")
    if visual_flap["shape"] != "Moth" or visual_flap["sizeMode"] != "World":
        raise ValueError("This comparison uses the world-sized archived moth mesh.")
    source_dir = Path(__file__).resolve().parent
    resources = project / "Assets" / "Resources" / "WingMotionAudit"
    resources.mkdir(parents=True, exist_ok=True)
    editor = project / "Assets" / "Editor"
    editor.mkdir(parents=True, exist_ok=True)
    mesh = original(source_dir.parents[1], args.revision, MESH)
    shader = original(source_dir.parents[1], args.revision, SHADER)
    # Unique import names avoid collisions with the disposable project's current assets.
    (editor / "WingMotionArchiveMesh.cs").write_bytes(mesh.replace(b"class BogongMothMesh", b"class WingMotionArchiveMesh", 1))
    (resources / "BatchedMoth.shader").write_bytes(shader.replace(b'Shader "Bogong/BatchedMoth"', b'Shader "Bogong/ArchiveWingMotionStudy"', 1))
    shutil.copyfile(source_dir / "WingMotionCapture.cs", editor / "WingMotionCapture.cs")
    job = dict(width=WIDTH, height=RENDER_HEIGHT, seconds=SECONDS, fps=FPS, wingSlowdown=120,
               translationSlowdown=3100, initialPhaseCycles=.06, meanSpeedMetresPerSecond=flapping["locustSpeed"],
               speedStandardDeviationMetresPerSecond=flapping["locustSpeedStdDev"],
               agents=flapping["numberOfLocusts"], dimensionsMetres=flapping["spawnVolumeSize"],
               flapping=visual_flap, static=visual_static, flappingColor=AMBER, staticColor=SLATE, background=BACKGROUND,
               renderDirectory=str(work / "render"), configurations=[flapping_evidence, static_evidence],
               historicalSources=[dict(git=args.revision, path=file, sha256=hashlib.sha256(data).hexdigest())
                                  for file, data in ((MESH, mesh), (SHADER, shader))])
    dump_json(work / "job.json", job)
    print(work / "job.json")


def read_rgb(path):
    with Image.open(path) as image:
        return np.array(image.convert("RGB"))


def validate_probes(render):
    probes = [read_rgb(render / f"phase-{i}.png") for i in range(3)]
    active = [p[:, :WIDTH // 2] for p in probes]
    still = [p[:, WIDTH // 2:] for p in probes]
    delta_flap = [int(np.any(a != b, axis=2).sum()) for a, b in zip(active, active[1:])]
    delta_still = [int(np.any(a != b, axis=2).sum()) for a, b in zip(still, still[1:])]
    if any(n < 1500 for n in delta_flap) or any(delta_still):
        raise ValueError(f"Unexpected fixed-center phase changes. Flapping {delta_flap}. Static {delta_still}.")
    return dict(adjacentFlappingChangedPixels=delta_flap, adjacentStaticChangedPixels=delta_still)


def moving_centers(image):
    centers = []
    for panel in np.split(image, 2, axis=1):
        y, x = np.where(np.any(panel != image[0, 0], axis=2))
        centers.append([x.mean(), y.mean()])
    return np.array(centers)


def validate_matched_translation(render, job):
    whole_beat = round(job["wingSlowdown"] * job["fps"] / job["flapping"]["flapFrequencyHz"])
    first = moving_centers(read_rgb(render / "frame-00000.png"))
    next_beat = moving_centers(read_rgb(render / f"frame-{whole_beat:05d}.png"))
    motion = next_beat - first
    if np.any(np.linalg.norm(motion, axis=1) < 10) or not np.allclose(motion[0], motion[1], atol=1):
        raise ValueError(f"Projected forward motion should match across stimuli. Pixel movements: {motion}")
    return dict(framesApart=whole_beat, flappingCentroidDeltaPixels=motion[0].tolist(),
                staticCentroidDeltaPixels=motion[1].tolist())


def composition(job, serif, sans):
    complete = Image.new("RGB", (WIDTH, HEIGHT), BACKGROUND)
    draw = ImageDraw.Draw(complete)

    def label(point, text, size, color=IVORY, font=sans, anchor="lt"):
        draw.text(point, text, fill=color, font=ImageFont.truetype(font, size), anchor=anchor)

    label((64, 46), "The wingbeat control", 59, font=serif)
    label((1216, 74), "Wing motion slowed 120×", 22, MUTED, anchor="rt")
    draw.line(((64, 124), (1216, 124)), fill=GUIDE, width=1)
    label((334, 157), "30 Hz flapping", 43, AMBER, serif, "mt")
    label((946, 157), "0 Hz static wings", 43, SLATE, serif, "mt")
    draw.line(((640, 210), (640, 559)), fill=GUIDE, width=1)
    draw.line(((64, FOOTER_TOP), (1216, FOOTER_TOP)), fill=GUIDE, width=1)
    sizes = job["dimensionsMetres"]
    dimensions = " × ".join(f"{sizes[k]:g}" for k in "xyz")
    label((64, 611), "Both swarms", 23, MUTED)
    label((250, 608), f"{job['agents']} moving agents", 28)
    label((565, 608), f"{dimensions} m volume", 28)
    label((900, 608), f"{job['meanSpeedMetresPerSecond']:g} m/s mean speed", 28)
    label((64, 665), "Enlarged and recolored. Translation slowed equally. Both start at the same illustrative wing angle.", 20, MUTED)
    return complete


def finish(args):
    visual = args.visual.resolve()
    work = area(visual)
    job = load_json(work / "job.json")
    native = Path(job["renderDirectory"])
    receipt = load_json(native / "render-receipt.json")
    probe = validate_probes(native)
    movement = validate_matched_translation(native, job)
    base = composition(job, args.serif, args.sans)
    count = job["fps"] * job["seconds"]
    if (receipt["frames"], receipt["width"], receipt["height"]) != (count, WIDTH, RENDER_HEIGHT):
        raise ValueError("Unity did not complete the expected image sequence.")
    output = visual / "cinema"
    temp = work / "wing-motion.encoding.mp4"
    command = [
        "ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pixel_format", "rgb24",
        "-video_size", f"{WIDTH}x{HEIGHT}", "-framerate", str(job["fps"]), "-i", "pipe:0",
        "-c:v", "libx264", "-preset", "fast", "-crf", "16", "-pix_fmt", "yuv420p",
        "-movflags", "+faststart", str(temp),
    ]
    # Pick a nearly centered, wings-up frame instead of the intentionally identical start pose.
    poster_time = (2.25 - job["initialPhaseCycles"]) * job["wingSlowdown"] / job["flapping"]["flapFrequencyHz"]
    poster_frame = round(poster_time * job["fps"])
    divider = base.crop((637, 215, 644, 560))
    with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
        for i in range(count):
            frame = base.copy()
            with Image.open(native / f"frame-{i:05d}.png") as geometry:
                if geometry.size != (WIDTH, RENDER_HEIGHT):
                    raise ValueError(f"Invalid native crop at frame {i}.")
                frame.paste(geometry.crop((0, 0, WIDTH, FOOTER_TOP - RENDER_TOP)), (0, RENDER_TOP))
            frame.paste(divider, (637, 215))
            if i == poster_frame:
                frame.save(work / "wing-motion.poster.png")
            encoder.stdin.write(frame.tobytes())
        encoder.stdin.close()
        if encoder.wait():
            raise RuntimeError("FFmpeg failed to encode the wingbeat figure.")
    stream_data = json.loads(subprocess.check_output([
        "ffprobe", "-v", "error", "-show_streams", "-of", "json", str(temp),
    ]))["streams"]
    if len(stream_data) != 1:
        raise ValueError("Expected a silent movie with exactly one video stream.")
    stream = stream_data[0]
    if (stream["codec_name"], stream["width"], stream["height"], int(stream["nb_frames"])) != ("h264", WIDTH, HEIGHT, count):
        raise ValueError("Unexpected playback raster or frame count.")
    temp.replace(output / "wing-motion.mp4")
    (work / "wing-motion.poster.png").replace(output / "wing-motion.png")
    dump_json(output / "wing-motion-evidence.json", dict(job=job, unity=receipt, fixedCenterProbes=probe,
              equalMotion=movement, posterFrame=poster_frame, duration=float(stream["duration"]), illustrative=True))
    print(output / "wing-motion.mp4")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    actions = parser.add_subparsers(dest="action", required=True)
    make = actions.add_parser("prepare")
    make.add_argument("--visual", required=True, type=Path)
    make.add_argument("--project", required=True, type=Path)
    make.add_argument("--flapping", required=True)
    make.add_argument("--static", required=True)
    make.add_argument("--revision", default=HISTORICAL)
    encode = actions.add_parser("finish")
    encode.add_argument("--visual", required=True, type=Path)
    encode.add_argument("--serif", default="/System/Library/Fonts/Supplemental/STIXTwoText.ttf")
    encode.add_argument("--sans", default="/System/Library/Fonts/HelveticaNeue.ttc")
    args = parser.parse_args()
    (prepare if args.action == "prepare" else finish)(args)


if __name__ == "__main__":
    main()
