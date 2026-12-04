#!/usr/bin/env python3
"""Export an individual moth's logged virtual paths and animate sky alignment."""

import argparse
import csv
from functools import lru_cache
import json
import math
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

import numpy as np
import pandas as pd
from PIL import Image, ImageDraw, ImageFont

from evidence import XYZ, read_ledger, rig_source, wrap_deg
from lighting_serialized import checksum
from story_evidence import GAP_SECONDS, PHASES, archive_pose, phase_pose, trace


BG, IVORY, MUTED, GRID = "#10131a", "#f5f0e7", "#b2bacb", "#384051"
SKY, SWARM = "#adbfff", "#f6b56f"
COLORS = dict(A=SKY, B=SWARM, C="#a0c9bf", D="#bec3d0")
NO_FLIGHT = "#565e6a"
FONT_ROOT = Path("/System/Library/Fonts")
FPS, MOVIE_SECONDS = 30, 33
RECENTER, ROTATE, TRANSITION = (10, 13.5), (14, 17.7), (21, 22)
FIVE_END = 28
TRACE_HZ = 4
FILES = "id261-"


def rotation(points, angle_deg):
    a = math.radians(angle_deg)
    rotation_matrix = np.array([[math.cos(a), -math.sin(a)], [math.sin(a), math.cos(a)]])
    return np.asarray(points) @ rotation_matrix


def sign_angle(angle, digits=1):
    return f"{angle:+.{digits}f}°".replace("-", "−")


def minutes_seconds(value):
    mins, secs = divmod(round(value), 60)
    return f"{mins}:{secs:02d}"


def resolve_scale(settings, rig_scale=None):
    scale = (settings.get("swarm") or {}).get("worldUnitsPerMetre", rig_scale)
    if not scale > 0:
        raise ValueError("Invalid archive scale")
    return scale


def collect(study):
    visual = study / "Flight visualization"
    example = json.loads((visual / "cinema" / "study.json").read_text())["example"]
    ledger, configs = read_ledger(study)
    visits = ledger.loc[ledger.filter_animal_id.eq(example["animal_id"])].sort_values("wall_start")
    source = rig_source(ledger.loc[example["presentation_id"]], study / "Raw recordings")
    if any(rig_source(row, study / "Raw recordings") != source for _, row in visits.iterrows()):
        raise ValueError("ID261 evidence should resolve to one recorded rig source")
    data = archive_pose(source)
    cycle_phase = {phase["id"]: (cycle["cycle"], name, cycle)
                   for cycle in example["cycles"] for name, phase in cycle["phases"].items()}
    qualifying_turns = example["qualifying_turns"]
    paired_late_events = [event for cycle in example["cycles"] for event in cycle["matched_late_events"]]
    matched_events = [event for event in paired_late_events if event["matched"]]
    hero_row = ledger.loc[example["presentation_id"]]
    rig_scale = resolve_scale(configs[hero_row.configuration_id]["settings"])
    phases = []
    for presentation, row in visits.iterrows():
        cycle, name, pair = cycle_phase.get(presentation, (None, "setup", None))
        mean = float(pair["phases"]["A"]["mean_yaw_world_deg"]) if pair else None
        settings = configs[row.configuration_id]["settings"]
        scale = resolve_scale(settings, rig_scale)
        time, local, yaw, flight, weights = phase_pose(data, row, 0, scale)
        display = trace(time, local, yaw, flight, 0, float(row.duration), TRACE_HZ)
        raw = np.array(display, dtype=float)
        time_start = pd.Timestamp(row.wall_start)
        absolute_origin = data.loc[
            data.CurrentStep.eq(row.step) & data.stamp.ge(time_start)
        ].drop_duplicates("stamp", keep="last").iloc[0][XYZ]
        shift = float(wrap_deg(row.screen_heading - mean)) if mean is not None else None
        target = float(wrap_deg(row.target_deg - mean)) if mean is not None and pd.notna(row.target_deg) else None
        full_steps = np.linalg.norm(np.diff(local[:, [0, 2]], axis=0), axis=1)
        phases.append({
            "presentation_id": int(presentation), "step": int(row.step), "cycle": cycle, "phase": name,
            "condition": PHASES.get(name, f"Setup {row.step + 1}"),
            "configuration_id": row.configuration_id, "archive_eligible": bool(row.eligible),
            "archive_exclusion": row.exclusion if pd.notna(row.exclusion) else None,
            "phase_start_local": str(time_start), "duration_s": float(row.duration),
            "raw_pose_frames": len(time), "observed_seconds": float(weights.sum()),
            "pose_gap_count": int(np.count_nonzero(np.diff(time) > GAP_SECONDS)),
            "virtual_distance_m": float(full_steps[np.diff(time) <= GAP_SECONDS].sum()),
            "archived_screen_flight_fraction": float(row.screen_flight),
            "recorded_flag_flight_fraction": float(np.average(flight, weights=weights)),
            "mean_yaw_world_deg": float(row.screen_heading) % 360, "archived_heading_R": float(row.screen_R),
            "A_circular_mean_world_deg": mean, "mean_yaw_sky_relative_deg": shift,
            "configured_target_world_deg": float(row.target_deg) % 360 if pd.notna(row.target_deg) else None,
            "configured_target_sky_relative_deg": target,
            "online_reference_world_deg": float(pair["reference_world_deg"]) if pair else None,
            "world_units_per_metre": scale,
            "scale_source": "phase swarm config" if settings.get("swarm") else "same rig's phased swarm config",
            "whole_phase_qualifying_turn_count": sum(event["presentation_id"] == presentation for event in qualifying_turns),
            "matched_late_turn_count": sum(
                (event["sky_id"] if event["arm"] == "sky" else event["presentation_id"]) == presentation
                for event in matched_events
            ) if name in ("A", "B") else None,
            "origin_world_xz": [float(absolute_origin["GameObjectPosX"]), float(absolute_origin["GameObjectPosZ"])],
            "path": [[t, x, z, y, bool(f), bool(b)] for t, x, z, y, f, b in raw[:, [0, 1, 2, 3, 5, 6]]],
        })
    return {
        "animal_id": example["animal_id"], "night": example["night"], "run": example["run"], "rig": example["rig"],
        "source_pose": example["archive_pose"], "source_sha256": checksum(source),
        "hero_cycle": example["hero_cycle"], "trace_display_hz": TRACE_HZ,
        "path_columns": ["phase_s", "world_x_m_from_phase_origin", "world_z_m_from_phase_origin",
                         "world_yaw_wrapped_deg", "flight_detected", "starts_segment"],
        "transform": "Subtract each phase's first observed X/Z. Rotate all phases within a cycle by minus the archived A circular heading. "
                     "Positive yaw is clockwise, X is right and Z is up in the world frame. One Unity unit is one virtual metre "
                     "by the swarm configuration. The same scale is applied to the unchanged rig in phases without a swarm.",
        "opening_transform": "Show each phase at its recorded world X/Z. Translate B by A's origin minus B's origin. "
                             "Rotate both displayed paths about the shared A origin.",
        "reference_note": "The plotted A phase heading is the archived screen circular mean. The logged online reference used "
                          "to program the swarm differs slightly. Setup phases have no A reference.",
        "distance_note": "Archived Unity virtual rig position with moth-controlled yaw and autopiloted translation. "
                         "Paths are not ground tracks, and gaps greater than 0.25 s are not joined.",
        "flight_note": "Archive screen fraction and raw duration-weighted flightDetected flags are distinct measures. "
                       "Muted path segments mark the raw flag, and virtual position can advance while flight is undetected.",
        "whole_phase_qualifying_turns": qualifying_turns,
        "paired_late_event_log": paired_late_events,
        "matched_pov": {
            "A": {"presentation_id": 7072, "relative_to_visual": "cinema/sky-matched.mp4"},
            "B": {"presentation_id": 7073, "relative_to_visual": "cinema/flap-right.mp4"},
            "phase_time_s": [162, 168], "speed": 0.25,
        },
        "phases": phases,
    }


class Canvas:
    def __init__(self, size=(1280, 720), scale=2):
        self.scale = scale
        self.size = size
        self.image = Image.new("RGB", tuple(n * scale for n in size), BG)
        self.draw = ImageDraw.Draw(self.image)

    def points(self, points):
        return [tuple(round(float(n) * self.scale) for n in point) for point in points]

    def text(self, x, y, value, size, color=IVORY, serif=False, anchor="lt"):
        self.draw.text(self.points([(x, y)])[0], str(value), fill=color,
                       font=font(size * self.scale, serif), anchor=anchor)

    def line(self, points, color, width=1):
        if len(points) > 1:
            self.draw.line(self.points(points), fill=color, width=round(width * self.scale), joint="curve")

    def dot(self, xy, radius, fill, outline=None):
        x, y = xy
        bounds = self.points([(x - radius, y - radius), (x + radius, y + radius)])
        self.draw.ellipse(bounds, fill=fill, outline=outline, width=self.scale)

    def arrow(self, origin, degrees, length, color):
        delta = np.array([math.sin(math.radians(degrees)), -math.cos(math.radians(degrees))])
        target = origin + length * delta
        side = np.array([-delta[1], delta[0]])
        self.line([origin, target], color, 2)
        self.draw.polygon(self.points([target, target - 10 * delta + 5 * side, target - 10 * delta - 5 * side]), fill=color)

    def finish(self):
        return self.image.resize(self.size, Image.Resampling.LANCZOS)


@lru_cache(maxsize=36)
def font(size, serif):
    candidates = ([FONT_ROOT / "Supplemental" / "STIXTwoText.ttf", "DejaVuSerif.ttf"] if serif else
                  [FONT_ROOT / "HelveticaNeue.ttc", "DejaVuSans.ttf"])
    for file in candidates:
        try:
            return ImageFont.truetype(str(file), size)
        except OSError:
            continue
    raise OSError("No suitable text font was found")


def coordinates(paths, box, fixed_scale=None):
    values = np.concatenate(paths)
    low, high = values.min(0), values.max(0)
    left, top, right, bottom = box
    scale = fixed_scale or min((right - left) / max(high[0] - low[0], 1),
                               (bottom - top) / max(high[1] - low[1], 1))
    center = (low + high) / 2
    pixels = np.array([(left + right) / 2, (top + bottom) / 2])
    origin = pixels - center * [scale, -scale]
    return origin, scale


def smooth(time, start, end):
    percent = np.clip((time - start) / (end - start), 0, 1)
    return float(percent ** 2 * (3 - 2 * percent))


class Course:
    def __init__(self, row):
        self.row = row
        raw = np.array(row["path"])
        self.time = raw[:, 0]
        self.raw = raw[:, 1:3]
        self.flight = raw[:, 4].astype(bool)
        self.breaks = raw[:, 5].astype(bool)
        self.aligned = rotation(self.raw, -row["A_circular_mean_world_deg"])
        self.color = COLORS[row["phase"]]
        # A run of edges begins wherever its observed-flight category changes or a log gap occurs.
        self.segments = []
        colors = np.where(self.flight[1:] & self.flight[:-1], 1, 0)
        bounds = np.r_[0, np.flatnonzero((colors[1:] != colors[:-1]) | self.breaks[1:-1] | self.breaks[2:]) + 1, len(colors)]
        for lo, hi in zip(bounds[:-1], bounds[1:]):
            if not self.breaks[lo + 1]:
                self.segments.append((lo, hi + 1, self.color if colors[lo] else NO_FLIGHT))

    def plot(self, canvas, pos, origin, scale, duration, width=2):
        count = np.searchsorted(self.time, duration, side="right")
        mapped = origin + pos[:count] * [scale, -scale]
        for start, end, color in self.segments:
            if start >= count:
                break
            canvas.line(mapped[start:min(end, count)], color, width)
        if count:
            canvas.dot(mapped[-1], 3.4, self.color if self.flight[count - 1] else NO_FLIGHT)


class Study:
    def __init__(self, evidence):
        self.evidence = evidence
        self.courses = {(row["cycle"], row["phase"]): Course(row) for row in evidence["phases"] if row["cycle"]}
        self.hero = evidence["hero_cycle"]
        self.a, self.b = [self.courses[self.hero, phase] for phase in ("A", "B")]
        self.angle = float(wrap_deg(-self.a.row["A_circular_mean_world_deg"]))
        self.a_start, self.b_start = [np.array(phase.row["origin_world_xz"]) for phase in (self.a, self.b)]
        sweeps = [self.b.raw + self.b_start] + [
            rotation(phase.raw, a) + self.a_start
            for a in np.linspace(0, self.angle, 24) for phase in (self.a, self.b)
        ]
        self.world_origin, self.scale = coordinates(sweeps, (94, 243, 784, 558))
        panel_w, panel_h = 222, 338
        groups = [np.concatenate([self.courses[i, k].aligned for k in ("A", "B")]) for i in range(1, 6)]
        self.five_scale = min(min(panel_w / max(np.ptp(g[:, 0]), 1), panel_h / max(np.ptp(g[:, 1]), 1)) for g in groups)
        self.five_parameters = [coordinates([g], (66 + 234 * i, 229, 66 + 234 * i + panel_w, 229 + panel_h),
                                            self.five_scale) for i, g in enumerate(groups)]

    @staticmethod
    def key(canvas, x, y, text, color):
        canvas.line([(x, y + 10), (x + 25, y + 10)], color, 2.4)
        canvas.text(x + 38, y, text, 19, color)

    @staticmethod
    def scale_bar(canvas, x, y, size, scale):
        end = x + size * scale
        canvas.line([(x, y), (end, y)], IVORY, 1.5)
        for tick in (x, end):
            canvas.line([(tick, y - 4), (tick, y + 4)], IVORY, 1)
        canvas.text((x + end) / 2, y + 12, f"{size} virtual m", 17, MUTED, anchor="mt")

    def opening(self, t, *, raw_still=False):
        canvas = Canvas()
        yaw = self.a.row["A_circular_mean_world_deg"]
        a = min(1, max(0, (t - .5) / 4.1))
        b = min(1, max(0, (t - 4.9) / 4.1))
        translation = smooth(t, *RECENTER)
        angle = smooth(t, *ROTATE) * self.angle
        b_start = self.b_start + translation * (self.a_start - self.b_start)
        raw = t < RECENTER[0]
        centered = t >= RECENTER[1]
        aligned = t >= ROTATE[1]
        pixels = np.array([self.scale, -self.scale])
        a_dot = self.world_origin + self.a_start * pixels
        b_dot = self.world_origin + b_start * pixels
        old_b_dot = self.world_origin + self.b_start * pixels
        title = "Logged world coordinates" if raw_still else "Aligning a recorded flight path"
        canvas.text(63, 48, title, 55, serif=True)
        canvas.text(66, 122, f"ID261 · cycle {self.hero} · four minutes per phase", 22, MUTED)
        canvas.line([(65, 165), (1215, 165)], GRID)
        canvas.line([(827, 191), (827, 628)], GRID)
        if raw:
            coordinates_label = "Original virtual X/Z positions"
        elif not centered:
            coordinates_label = "Translating B to A’s starting point"
        elif t < ROTATE[0]:
            coordinates_label = "Shared origin at A’s starting point"
        elif not aligned:
            coordinates_label = "Rotating both paths to the A bearing"
        else:
            coordinates_label = "Coordinates relative to the sky bearing"
        canvas.text(65, 188, coordinates_label, 22, MUTED)
        ox, oy = a_dot if centered else self.world_origin
        canvas.line([(ox, 234), (ox, 582)], GRID)
        canvas.line([(74, oy), (793, oy)], GRID)
        if not centered:
            canvas.text(ox + 12, 226, "+Z", 17, MUTED)
            canvas.text(791, oy + 9, "+X", 17, MUTED, anchor="rt")
        else:
            canvas.text(ox + 12, 226, "0° up" if aligned else "+Z", 17, MUTED)
        if not raw and not centered:
            canvas.line(self.world_origin + (self.b.raw + self.b_start) * pixels, "#4e4650", 1.6)
            canvas.line([old_b_dot, a_dot], MUTED, 1.4)
            canvas.dot(old_b_dot, 4.5, BG, MUTED)
        self.a.plot(canvas, rotation(self.a.raw, angle), a_dot, self.scale, a * self.a.time[-1], 2.7)
        self.b.plot(canvas, rotation(self.b.raw, angle), b_dot, self.scale, b * self.b.time[-1], 2.7)
        canvas.line([a_dot + [8, 6], a_dot + [38, 29]], GRID, 1)
        if centered:
            canvas.dot(a_dot, 5, BG, IVORY)
            canvas.text(a_dot[0] + 47, a_dot[1] + 23, "Common origin", 17, MUTED)
        else:
            canvas.dot(a_dot, 5, BG, SKY)
            canvas.dot(b_dot, 5, BG, SWARM)
            canvas.text(a_dot[0] + 47, a_dot[1] + 23, "A start", 17, SKY)
            if raw:
                canvas.text(b_dot[0] - 13, b_dot[1] + 12, "B start", 17, SWARM, anchor="rt")
        self.scale_bar(canvas, 75, 594, 200, self.scale)
        if raw and not raw_still:
            phase, elapsed, color = ("A", a * self.a.time[-1], SKY) if t < 4.9 else ("B", b * self.b.time[-1], SWARM)
            canvas.text(784, 597, f"{phase} · {minutes_seconds(elapsed)} phase time", 19, color, anchor="rt")
        footer = "Virtual forward motion was autopiloted. Positions are from the Unity pose log."
        if not raw:
            footer = "Translation and rotation change the reference frame for the recorded virtual paths."
        canvas.text(66, 669, footer, 18, MUTED)
        if t < ROTATE[0]:
            if raw:
                canvas.text(868, 216, "Recorded starts", 29, serif=True)
                canvas.text(869, 267, "X/Z in virtual metres", 19, MUTED)
                for label, pos, color, y in (("A", self.a_start, SKY, 322), ("B", self.b_start, SWARM, 379)):
                    coords = f"{pos[0]:.2f}, {pos[1]:.2f}".replace("-", "−")
                    canvas.text(869, y, f"{label}  ({coords})", 27, color, serif=True)
                canvas.text(869, 471, "Positive yaw turns right.", 20, MUTED)
            else:
                canvas.text(868, 216, "Change of origin", 33, serif=True)
                canvas.text(869, 286, "Keep A at its logged start.", 20, SKY)
                canvas.text(869, 326, "Move the entire B path as one piece.", 20, SWARM)
                canvas.text(869, 405, "Both paths use the same metre scale.", 20, MUTED)
        else:
            canvas.text(868, 214, "A-phase circular mean", 24, SKY)
            canvas.text(865, 257, f"{(yaw + angle) % 360:.1f}°" if not aligned else "0°", 67, SKY, serif=True)
            needle = np.array([1087, 413])
            canvas.line([needle, needle + [0, -62]], GRID, 1.5)
            canvas.arrow(needle, yaw + angle, 62, SKY)
            canvas.arrow(needle, self.b.row["configured_target_world_deg"] + angle, 60, SWARM)
            canvas.dot(needle, 4, IVORY)
            if aligned:
                canvas.text(869, 455, f"B mean  {sign_angle(self.b.row['mean_yaw_sky_relative_deg'])}", 32, SWARM, serif=True)
                canvas.text(870, 505, "Swarm travelled about +90° right.", 20, MUTED)
            else:
                canvas.text(869, 455, "Rotate A’s mean to 0°.", 20, SKY)
                canvas.text(869, 490, "Apply the same rotation to B.", 20, SWARM)
        self.key(canvas, 869, 562, "A · Milky Way only", SKY)
        self.key(canvas, 869, 598, "B · Milky Way + swarm", SWARM)
        return canvas.finish()

    def five_cycles(self, fraction):
        canvas = Canvas()
        canvas.text(64, 49, "Five crossings by the same moth", 55, serif=True)
        canvas.text(67, 123, "ID261 · every A/B path aligned to its own sky mean", 22, MUTED)
        canvas.text(1214, 125, f"{minutes_seconds(fraction * 240)} in each phase", 20, MUTED, anchor="rt")
        canvas.line([(65, 163), (1213, 163)], GRID)
        for i in range(5):
            x = 65 + i * 234
            origin, scale = self.five_parameters[i]
            canvas.text(x, 182, f"Cycle {i + 1}", 28, serif=True)
            if i:
                canvas.line([(x - 11, 177), (x - 11, 575)], GRID, 1)
            for name in ("A", "B"):
                course = self.courses[i + 1, name]
                course.plot(canvas, course.aligned, origin, scale, fraction * course.time[-1], 2.15)
            canvas.dot(origin, 4.2, BG, IVORY)
            if fraction >= 1:
                delta = self.courses[i + 1, "B"].row["mean_yaw_sky_relative_deg"]
                canvas.text(x + 111, 574, sign_angle(delta), 35, SWARM if delta > 0 else SKY, serif=True, anchor="mt")
        self.key(canvas, 66, 633, "A · Milky Way only", SKY)
        self.key(canvas, 306, 633, "B · Milky Way + swarm", SWARM)
        canvas.text(624, 632, "B shift from A · positive toward rightward swarm", 18, MUTED)
        self.scale_bar(canvas, 1047, 633, 200, self.five_scale)
        canvas.text(66, 679, "Same spatial scale throughout. Paths show recorded virtual X/Z with autopiloted translation.", 17, MUTED)
        return canvas.finish()

    def all_phases(self):
        canvas = Canvas((1920, 1080), 2)
        canvas.text(67, 46, "The complete five-cycle recording", 63, serif=True)
        canvas.text(70, 127, "ID261 · virtual X/Z · each path starts at its phase origin", 25, MUTED)
        canvas.line([(65, 178), (1855, 178)], GRID)
        cell_width, cell_height = 323, 180
        scale = min(min((cell_width - 38) / max(np.ptp(c.aligned[:, 0]), 1),
                        (cell_height - 25) / max(np.ptp(c.aligned[:, 1]), 1)) for c in self.courses.values())
        phase_names = {"A": "Milky Way only", "B": "Sky + swarm", "C": "Swarm only", "D": "Blank"}
        for j, phase in enumerate(PHASES):
            y = 247 + j * 174
            canvas.text(67, y + 41, phase, 39, COLORS[phase], serif=True)
            canvas.text(67, y + 94, phase_names[phase], 21, MUTED)
            canvas.line([(65, y), (1855, y)], GRID)
            for i in range(5):
                x = 208 + i * 329
                if not j:
                    canvas.text(x + 163, 203, f"Cycle {i + 1}", 31, serif=True, anchor="mt")
                course = self.courses[i + 1, phase]
                bounds = (x + 19, y + 14, x + cell_width - 19, y + cell_height - 22)
                origin, _ = coordinates([course.aligned], bounds, scale)
                course.plot(canvas, course.aligned, origin, scale, course.time[-1], 2.6)
                canvas.dot(origin, 4.5, BG, IVORY)
        canvas.line([(65, 944), (1855, 944)], GRID)
        canvas.line([(65, 981), (90, 981)], NO_FLIGHT, 2.4)
        canvas.text(103, 971, "Flight undetected", 19, MUTED)
        canvas.dot((299, 979), 5, BG, IVORY)
        canvas.text(317, 970, "Phase origin", 19, MUTED)
        canvas.text(541, 970, "All paths use the same metre scale and their cycle’s A bearing as up.", 22, MUTED)
        self.scale_bar(canvas, 1595, 969, 200, scale)
        canvas.text(65, 1024, "Virtual translation was autopiloted. The phase ledger also includes the two setup bouts.", 20, MUTED)
        return canvas.finish()

    def frame(self, t):
        start, stop = TRANSITION
        if t < start:
            return self.opening(t)
        if t < stop:
            blank = Image.new("RGB", (1280, 720), BG)
            middle = (start + stop) / 2
            if t < middle:
                return Image.blend(self.opening(start), blank, smooth(t, start, middle))
            return Image.blend(blank, self.five_cycles(0), smooth(t, middle, stop))
        return self.five_cycles(min(1, (t - stop) / (FIVE_END - stop)))


def encode(study, target, ffmpeg):
    with TemporaryDirectory(prefix="id261-trajectory-", dir=target.parent) as temp:
        scratch = Path(temp) / "movie.mp4"
        command = [ffmpeg, "-hide_banner", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24",
                   "-video_size", "1280x720", "-framerate", str(FPS), "-i", "pipe:0",
                   "-an", "-c:v", "libx264", "-preset", "fast", "-crf", "16", "-pix_fmt", "yuv420p",
                   "-movflags", "+faststart", str(scratch)]
        with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
            opening_hold = study.opening(ROTATE[1]).tobytes()
            closing_hold = study.five_cycles(1).tobytes()
            try:
                for i in range(FPS * MOVIE_SECONDS):
                    t = i / FPS
                    pixels = opening_hold if ROTATE[1] <= t < TRANSITION[0] else closing_hold if t >= FIVE_END else study.frame(t).tobytes()
                    encoder.stdin.write(pixels)
            finally:
                encoder.stdin.close()
            if encoder.wait():
                raise RuntimeError("Failed to encode the trajectory animation")
        scratch.replace(target)


def write_evidence(evidence, output):
    (output / (FILES + "evidence.json")).write_text(json.dumps(evidence, allow_nan=False, separators=(",", ":")) + "\n")
    summary = [{key: value for key, value in row.items() if key != "path"} for row in evidence["phases"]]
    with (output / (FILES + "phase-summary.csv")).open("w", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(summary[0]))
        writer.writeheader()
        writer.writerows(summary)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--ffmpeg", default=shutil.which("ffmpeg"))
    args = parser.parse_args()
    if not args.ffmpeg:
        parser.error("FFmpeg could not be found.")
    args.out.mkdir(parents=True, exist_ok=True)
    evidence = collect(args.study)
    write_evidence(evidence, args.out)
    study = Study(evidence)
    study.opening(ROTATE[1]).save(args.out / (FILES + "frame-alignment.png"))
    study.opening(9.4, raw_still=True).save(args.out / (FILES + "raw-room.png"))
    study.five_cycles(1).save(args.out / (FILES + "five-cycles.png"))
    study.all_phases().save(args.out / (FILES + "all-phases.png"))
    encode(study, args.out / (FILES + "frame-alignment.mp4"), args.ffmpeg)


if __name__ == "__main__":
    main()
