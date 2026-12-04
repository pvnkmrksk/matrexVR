#!/usr/bin/env python3
"""Render the two-cue vector example in story_model.py as a silent motion insert."""

import argparse
import json
import math
import shutil
import subprocess
from pathlib import Path
from tempfile import TemporaryDirectory

from PIL import Image, ImageColor, ImageDraw, ImageFont


WIDTH, HEIGHT = 1280, 720
FPS, DURATION = 30, 22
SUPERSAMPLE = 2
ORIGIN = (431, 555)
VECTOR_SCALE = 310

BACKGROUND = "#10131a"
IVORY = "#f5f0e7"
SKY = "#adbfff"
SWARM = "#f6b56f"
MUTED = "#a9afbf"
GUIDE = "#3e4453"


def ease(time, start, end):
    fraction = max(0.0, min(1.0, (time - start) / (end - start)))
    return fraction * fraction * (3 - 2 * fraction)


def mix_points(start, end, amount):
    return tuple(a + (b - a) * amount for a, b in zip(start, end))


def faded(color, opacity):
    return tuple(
        round(back + (front - back) * opacity)
        for back, front in zip(ImageColor.getrgb(BACKGROUND), ImageColor.getrgb(color))
    )


def pixel(point):
    return tuple(round(value * SUPERSAMPLE) for value in point)


def vector_point(vector):
    return ORIGIN[0] + VECTOR_SCALE * vector[0], ORIGIN[1] - VECTOR_SCALE * vector[1]


def resolve_font(path, choices):
    if path:
        return path
    for candidate in choices:
        if Path(candidate).is_file():
            return candidate
    raise SystemExit("Supply the required font path with --serif or --sans.")


class Scene:
    def __init__(self, fonts):
        self.image = Image.new("RGB", (WIDTH * SUPERSAMPLE, HEIGHT * SUPERSAMPLE), BACKGROUND)
        self.draw = ImageDraw.Draw(self.image)
        self.fonts = fonts

    def label(self, pos, label, size, color=IVORY, font="sans", anchor="lt", opacity=1):
        if opacity > 0:
            self.draw.text(pixel(pos), label, font=self.fonts[font, size],
                           fill=faded(color, opacity), anchor=anchor)

    def line(self, points, color, width=1, opacity=1):
        if opacity > 0:
            self.draw.line([pixel(point) for point in points], fill=faded(color, opacity),
                           width=round(width * SUPERSAMPLE), joint="curve")

    def circle(self, center, radius, color):
        corners = (*pixel((center[0] - radius, center[1] - radius)),
                   *pixel((center[0] + radius, center[1] + radius)))
        self.draw.ellipse(corners, fill=color)

    def arrow(self, start, end, color, fraction=1, width=4):
        tip = mix_points(start, end, fraction)
        length = math.dist(start, tip)
        if length < 1:
            return
        dx, dy = (tip[0] - start[0]) / length, (tip[1] - start[1]) / length
        head = min(15, length * 0.6)
        base = tip[0] - head * dx, tip[1] - head * dy
        half_width = 0.49 * head
        left = base[0] - dy * half_width, base[1] + dx * half_width
        right = base[0] + dy * half_width, base[1] - dx * half_width
        self.line((start, base), color, width)
        self.draw.polygon([pixel(tip), pixel(left), pixel(right)], fill=color)

    def angle(self, degrees, fraction):
        if fraction <= 0:
            return
        radius = 111
        corners = (*pixel((ORIGIN[0] - radius, ORIGIN[1] - radius)),
                   *pixel((ORIGIN[0] + radius, ORIGIN[1] + radius)))
        start, end = sorted((-90, -90 + degrees * fraction))
        self.draw.arc(corners, start=start, end=end, fill=IVORY, width=2 * SUPERSAMPLE)


class Animation:
    def __init__(self, examples, serif, sans):
        self.examples = examples
        self.fonts = {
            (face, size): ImageFont.truetype(path, size * SUPERSAMPLE)
            for face, sizes, path in (("serif", (58, 68), serif), ("sans", (22, 24, 27), sans))
            for size in sizes
        }

    def diagram(self, example, sky_growth, weighting, social, resultant, angle, stage, overlay=1):
        scene = Scene(self.fonts)
        compass = example["compass"]
        weight = example["weight"]
        degrees = example["direction_deg"]
        stage_title = {
            "sky": "Milky Way bearing",
            "motion": "Add the swarm motion",
            "right": "Swarm moving right",
            "left": "Swarm moving left",
            "zero": "Compass-only comparator",
        }[stage]
        scene.label((64, 59), "Cue weighting", 58, font="serif")
        scene.label((67, 133), "Illustrative conditional model", 24, MUTED)
        scene.line(((67, 178), (1213, 178)), GUIDE)
        scene.line(((790, 211), (790, 649)), GUIDE)
        scene.label((67, 216), stage_title, 24, MUTED, opacity=overlay)
        scene.line(((220, ORIGIN[1]), (648, ORIGIN[1])), GUIDE)
        scene.line(((ORIGIN[0], 243), ORIGIN), GUIDE)

        sky_tip = vector_point(mix_points((0, 1), compass, weighting))
        result_tip = vector_point(example["combined"])
        scene.arrow(ORIGIN, sky_tip, SKY, fraction=sky_growth, width=5)
        scene.label((ORIGIN[0] - 31, 488), "Milky Way", 27, SKY,
                    anchor="rt", opacity=min(1, sky_growth * 2))
        if social > 0:
            scene.arrow(sky_tip, result_tip, SWARM, fraction=social)
            scene.label(((sky_tip[0] + result_tip[0]) / 2, sky_tip[1] - 34),
                        "Swarm motion", 24, SWARM, anchor="mt", opacity=social)
            # The small square marks the right angle between the two weighted components.
            side = math.copysign(12, example["swarm"][0])
            sx, sy = sky_tip
            scene.line(((sx + side, sy), (sx + side, sy + 12), (sx, sy + 12)),
                       MUTED, opacity=social)
        if resultant > 0:
            scene.arrow(ORIGIN, result_tip, IVORY, fraction=resultant, width=5)
        scene.angle(degrees, angle)
        if angle > 0 and degrees:
            offset = math.copysign(43, degrees)
            scene.label((ORIGIN[0] + offset, 434), f"{abs(degrees):.0f}°", 22,
                        anchor="lt" if degrees > 0 else "rt", opacity=angle)
        scene.circle(ORIGIN, 4, IVORY)

        scene.label((837, 244), "Swarm-motion weight", 24, SWARM)
        # Show a model setting only when the corresponding vectors have arrived.
        displayed_weight = f"{weight:.3f}" if weight else "0"
        weight_opacity = social if stage in ("motion", "right", "left") else sky_growth
        scene.label((837, 288), f"w = {displayed_weight}", 68, font="serif",
                    opacity=weight_opacity)
        scene.line(((837, 394), (1195, 394)), GUIDE)
        scene.label((837, 431), "Heading from Milky Way", 24, SKY)
        heading = f"{degrees:+.0f}°".replace("-", "−") if degrees else "0°"
        heading_opacity = angle if degrees else sky_growth
        scene.label((837, 476), heading, 68, font="serif", opacity=heading_opacity)
        return scene.image

    def transition(self, start, end, time, begin, finish):
        middle = (begin + finish) / 2
        # Fade through the shared sky vector so opposite headings never superimpose.
        neutral = self.diagram(self.examples["conditional_right"], 1, 1, 0, 0, 0, "motion", 0)
        if time < middle:
            return Image.blend(start, neutral, ease(time, begin, middle))
        return Image.blend(neutral, end, ease(time, middle, finish))

    def frame(self, time):
        zero = self.examples["compass_only"]
        right = self.examples["conditional_right"]
        left = self.examples["conditional_left"]
        if time < 3.9:
            return self.diagram(zero, ease(time, 0.8, 3.8), 0, 0, 0, 0, "sky")
        if time < 5.2:
            return self.diagram(right, 1, ease(time, 3.9, 5.2), 0, 0, 0, "motion")
        if time < 13.3:
            return self.diagram(right, 1, 1, ease(time, 5.2, 7.0), ease(time, 7.3, 9.3),
                                ease(time, 9.3, 10.8), "right")
        left_scene = self.diagram(left, 1, 1, 1, 1, 1, "left")
        if time < 14.7:
            return self.transition(self.diagram(right, 1, 1, 1, 1, 1, "right"),
                                   left_scene, time, 13.3, 14.7)
        if time < 18.2:
            return left_scene
        zero_scene = self.diagram(zero, 1, 1, 0, 0, 0, "zero")
        if time < 19.7:
            return self.transition(left_scene, zero_scene, time, 18.2, 19.7)
        return zero_scene

    def rendered_frame(self, time):
        return self.frame(time).resize((WIDTH, HEIGHT), Image.Resampling.LANCZOS)


def render(animation, destination, ffmpeg):
    destination.parent.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(prefix="model-motion-", dir=destination.parent) as temp:
        video = Path(temp) / "animation.mp4"
        command = [
            ffmpeg, "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24",
            "-video_size", f"{WIDTH}x{HEIGHT}", "-framerate", str(FPS), "-i", "pipe:0",
            "-an", "-c:v", "libx264", "-preset", "fast", "-crf", "16", "-pix_fmt", "yuv420p",
            "-movflags", "+faststart", str(video),
        ]
        with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
            try:
                for frame in range(FPS * DURATION):
                    encoder.stdin.write(animation.rendered_frame(frame / FPS).tobytes())
            finally:
                encoder.stdin.close()
            if encoder.wait() != 0:
                raise RuntimeError("FFmpeg could not encode the model motion insert.")
        poster = Path(temp) / "poster.png"
        animation.rendered_frame(12.2).save(poster)
        video.replace(destination)
        poster.replace(destination.with_suffix(".png"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model", type=Path, required=True, help="Model JSON from story_model.py.")
    parser.add_argument("--out", type=Path, required=True, help="Destination MP4; PNG uses its stem.")
    parser.add_argument("--serif", help="Path to STIX Two Text or compatible serif.")
    parser.add_argument("--sans", help="Path to Helvetica Neue or compatible sans.")
    parser.add_argument("--ffmpeg", default=shutil.which("ffmpeg"), help="Path to FFmpeg executable.")
    args = parser.parse_args()
    if args.out.suffix.lower() != ".mp4":
        parser.error("--out must end in .mp4")
    if not args.ffmpeg:
        parser.error("FFmpeg could not be found.")
    examples = {entry["key"]: entry for entry in
                json.loads(args.model.read_text(encoding="utf-8"))["vector_demo"]["examples"]}
    serif = resolve_font(args.serif, (
        "/System/Library/Fonts/Supplemental/STIXTwoText.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf",
    ))
    sans = resolve_font(args.sans, (
        "/System/Library/Fonts/HelveticaNeue.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ))
    render(Animation(examples, serif, sans), args.out, args.ffmpeg)


if __name__ == "__main__":
    main()
