#!/usr/bin/env python3
"""Animate the recorded overhead virtual course from a story evidence packet."""

import argparse
import json
from math import cos, radians, sin
from pathlib import Path
import shutil
import subprocess

import numpy as np
from PIL import Image, ImageDraw, ImageFont


WIDTH, HEIGHT = 1280, 720
BACKGROUND = "#10131a"
PLOT = "#151a23"
IVORY = "#f5f0e7"
MUTED = "#a5abba"
GRID = "#252d3b"
DIM_COURSE = "#48515f"
SKY = "#adbfff"
SWARM = "#f6b56f"
FONT_FILE = {
    "regular": ["/System/Library/Fonts/Supplemental/Arial.ttf", "DejaVuSans.ttf"],
    "bold": ["/System/Library/Fonts/Supplemental/Arial Bold.ttf", "DejaVuSans-Bold.ttf"],
}


def font(size, style="regular"):
    for path in FONT_FILE[style]:
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            continue
    return ImageFont.load_default(size=size)


def arrow(draw, start, end, color, width=3, head=11):
    start = np.asarray(start)
    end = np.asarray(end)
    direction = end - start
    direction = direction / np.linalg.norm(direction)
    side = np.array([-direction[1], direction[0]])
    wings = [tuple(end - head * direction + s * .55 * head * side) for s in (-1, 1)]
    draw.line([tuple(start), tuple(end - .7 * head * direction)], fill=color, width=width)
    draw.polygon([tuple(end), *wings], fill=color)


def ellipse(draw, point, radius, **kwargs):
    x, y = point
    draw.ellipse((x-radius, y-radius, x+radius, y+radius), **kwargs)


def sample_packet(packet):
    example = packet["example"]
    phase = next(cycle["phases"]["B"] for cycle in example["cycles"] if cycle["illustrated"])
    names = example["trace_columns"]
    data = np.asarray(phase["clip_trace"], dtype=float)
    cols = {key: data[:, names.index(key)] for key in names}
    times = cols["t_s"]
    if np.any(np.diff(times) <= 0) or np.any(cols["starts_segment"][1:]) or not np.all(cols["flight_detected"]):
        raise ValueError("The selected excerpt must have monotonically recorded time and continuous detected flight")
    start = example["clip"]["recording_start_s"]
    stop = start + example["clip"]["recording_seconds"]
    if (times[0] - start > .10) or (stop - times[-1] > .10):
        raise ValueError("The archived clip does not cover its reported time span")
    position = np.column_stack((cols["right_m"], cols["forward_m"]))
    yaw = cols["yaw_unwrapped_deg"]
    return example, phase, times, position - position[0], yaw


class Overhead:
    def __init__(self, packet):
        self.example, phase, self.times, self.pos, self.yaw = sample_packet(packet)
        self.start = self.example["clip"]["recording_start_s"]
        self.duration = self.example["clip"]["recording_seconds"]
        self.speed = self.example["clip"]["playback_speed"]
        self.target = phase["target_deg"]
        self.initial_error = self.error(self.yaw[0])
        self.final_error = self.error(self.yaw[-1])
        self.regular = {n: font(n) for n in (16, 17, 18, 19, 20, 23)}
        self.bold = {n: font(n, "bold") for n in (14, 17, 21, 28, 45, 59)}
        self.plot_box = (426, 139, 1207, 592)
        low, high = self.pos.min(0), self.pos.max(0)
        self.scale = min(10, 340 / max(1, high[1] - low[1]), 470 / max(1, high[0] - low[0]))
        # Equal spatial scales give heading and position the same world frame.
        centre = (low + high) / 2
        self.origin = np.array([793, 361]) - self.scale * centre * np.array([1, -1])
        self.pixels = self.to_pixels(self.pos)
        self.base = self.make_base()

    def to_pixels(self, points):
        return self.origin + self.scale * np.asarray(points) * np.array([1, -1])

    def error(self, yaw):
        return abs((self.target - yaw + 180) % 360 - 180)

    def make_base(self):
        image = Image.new("RGB", (WIDTH, HEIGHT), BACKGROUND)
        d = ImageDraw.Draw(image)
        d.text((72, 48), "Overhead flight path", fill=IVORY, font=self.bold[45])
        d.text((74, 105), "Same moth and interval as the immersive view", fill=MUTED, font=self.regular[20])
        d.rounded_rectangle(self.plot_box, 15, fill=PLOT, outline=GRID)
        left, top, right, bottom = self.plot_box
        step = 10 * self.scale
        for x in np.arange(self.origin[0] % step, right, step):
            if x > left + 14:
                d.line([(x, top+14), (x, bottom-14)], fill=GRID)
        for y in np.arange(self.origin[1] % step, bottom, step):
            if y > top + 14:
                d.line([(left+14, y), (right-14, y)], fill=GRID)

        d.text((74, 176), "MOTH", fill=MUTED, font=self.bold[14])
        d.text((72, 199), f'{self.example["animal_id"]}  ·  cycle {self.example["hero_cycle"]}', fill=IVORY, font=self.bold[28])
        d.line([(73, 255), (376, 255)], fill=GRID)
        d.text((74, 282), "ANGLE TO SWARM", fill=MUTED, font=self.bold[14])
        error_summary = (f"{self.initial_error:.0f}° at {self.start:g} s  →  "
                         f"{self.final_error:.0f}° at {self.start+self.duration:g} s")
        d.text((74, 393), error_summary, fill=IVORY, font=self.regular[19])
        d.line([(73, 436), (376, 436)], fill=GRID)
        d.text((74, 467), "Swarm + Milky Way", fill=IVORY, font=self.regular[23])
        d.text((74, 506), f'{int(self.example["flap_hz"])} Hz flapping · {self.example["swarm_agents"]} agents',
               fill=SWARM, font=self.regular[18])
        d.text((74, 546), "Heading controlled by the moth", fill=MUTED, font=self.regular[17])
        d.text((74, 572), "Virtual forward motion at fixed speed", fill=MUTED, font=self.regular[17])

        centre = np.array([1035, 245])
        arrow(d, centre, centre + [0, -60], SKY)
        d.text((1035, 160), "MW bearing", fill=SKY, font=self.bold[17], anchor="mt")
        angle = radians(self.target)
        tip = centre + 65 * np.array([sin(angle), -cos(angle)])
        arrow(d, centre, tip, SWARM)
        d.text((1035, 266), f"Swarm {self.target:+.0f}°", fill=SWARM, font=self.bold[17], anchor="mt")
        ellipse(d, centre, 3, fill=IVORY)
        d.text((1178, 564), "EQUAL X / Z SCALE", fill=MUTED, font=self.bold[14], anchor="ra")

        x, y = 452, 555
        d.line([(x, y), (x + step, y)], fill=IVORY, width=2)
        for marker in (x, x + step):
            d.line([(marker, y-5), (marker, y+5)], fill=IVORY, width=2)
        d.text((x+step/2, y+12), "10 virtual m", fill=MUTED, font=self.regular[16], anchor="mt")
        d.line([tuple(p) for p in self.pixels], fill=DIM_COURSE, width=3, joint="curve")
        sx, sy = self.pixels[0]
        d.text((sx-14, sy+3), f"{self.start:g} s", fill=SKY, font=self.regular[16], anchor="rm")
        d.text((72, 680), f"{self.speed:g}× playback", fill=MUTED, font=self.regular[16])
        d.text((1206, 680), "Recorded phase time", fill=MUTED, font=self.regular[16], anchor="ra")
        return image

    def frame(self, t):
        image = self.base.copy()
        d = ImageDraw.Draw(image)
        pos = np.array([np.interp(t, self.times, self.pos[:, axis]) for axis in (0, 1)])
        yaw = np.interp(t, self.times, self.yaw)
        point = self.to_pixels(pos)
        elapsed = (t-self.start) / self.duration
        observed = self.pixels[self.times <= t]
        path = [tuple(p) for p in observed] + [tuple(point)]
        if len(path) > 1:
            d.line(path, fill=IVORY, width=5, joint="curve")
        ellipse(d, self.pixels[0], 5, fill=PLOT, outline=SKY, width=2)
        angle = radians(yaw)
        arrow(d, point, point + 34 * np.array([sin(angle), -cos(angle)]), IVORY, width=3, head=9)
        ellipse(d, point, 11, fill=PLOT, outline=IVORY, width=2)
        ellipse(d, point, 6, fill=IVORY)
        d.text((70, 313), f"{self.error(yaw):.0f}°", fill=IVORY, font=self.bold[59])
        if elapsed > .965:
            d.text((point[0]+16, point[1]+24), f"{self.start+self.duration:g} s", fill=IVORY, font=self.regular[16])
        d.rounded_rectangle((72, 633, 1207, 637), 2, fill=GRID)
        at = 72 + 1135 * elapsed
        if at > 74:
            d.rounded_rectangle((72, 633, at, 637), 2, fill=SKY)
        ellipse(d, (at, 635), 5, fill=IVORY)
        d.text((WIDTH / 2, 654), f"{t:.1f} s", fill=IVORY, font=self.bold[21], anchor="mt")
        return image


def export_video(scene, destination, fps):
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        raise FileNotFoundError("FFmpeg is required to encode the overhead film")
    playback_seconds = scene.duration / scene.speed
    frames = round(playback_seconds * fps)
    command = [ffmpeg, "-hide_banner", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24",
               "-s:v", f"{WIDTH}x{HEIGHT}", "-r", str(fps), "-i", "-", "-c:v", "libx264", "-preset", "medium",
               "-crf", "17", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(destination)]
    with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
        for frame in range(frames):
            t = scene.start + frame * scene.speed / fps
            encoder.stdin.write(scene.frame(t).tobytes())
        encoder.stdin.close()
        if encoder.wait() != 0:
            raise RuntimeError(f"FFmpeg failed to write {destination}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study-json", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path, help="Output directory for the overhead film and poster")
    parser.add_argument("--fps", type=int, default=30)
    args = parser.parse_args()
    if args.fps < 1:
        parser.error("The video frame rate must be positive")
    scene = Overhead(json.loads(args.study_json.read_text()))
    args.out.mkdir(parents=True, exist_ok=True)
    scene.frame(scene.start + scene.duration).save(args.out / "overhead-motion.png")
    export_video(scene, args.out / "overhead-motion.mp4", args.fps)


if __name__ == "__main__":
    main()
