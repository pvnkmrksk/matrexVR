"""Render ID261's full acquisition in recorded virtual X/Z without joining phase resets.

Run with --study pointing to the private study directory that holds Raw recordings
and Flight visualization. It verifies the evidence JSON against the raw rig CSV,
then writes the movie, poster and receipt to trajectory-study/assets.
"""

import argparse
from bisect import bisect_right
from dataclasses import dataclass
from datetime import datetime
import json
import math
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory

import numpy as np
import pandas as pd
from PIL import Image, ImageColor

from chronology_individual import BG, GRID, IVORY, MUTED, Canvas, coordinates
from lighting_serialized import checksum
from story_evidence import GAP_SECONDS


SIZE, FPS = (1280, 720), 24
SPEED, INTRO, OUTRO = 120, 1, 4
COLORS = {"setup": "#a5a9b5", "A": "#aabaff", "B": "#f6b56f", "C": "#81cdb8", "D": "#d298c1"}
SEPARATOR, MAP_GRID = "#394251", "#252b37"
MAP_BOX = (493, 147, 1218, 632)
PATH_BOX = (532, 174, 1184, 588)
POSE_COLS = ("GameObjectPosX", "GameObjectPosY", "GameObjectPosZ", "GameObjectRotY")
RAW_COLS = ("Current Time", "CurrentStep", *POSE_COLS, "flightDetected", "yawOutputDegPerSecond")


def clock(seconds):
    mins, secs = divmod(max(0, math.floor(seconds + .04)), 60)
    return f"{mins}:{secs:02d}"


def observed_duration(seconds):
    return clock(round(seconds))


def mix(color, amount):
    a = ImageColor.getrgb(color)
    b = ImageColor.getrgb(BG)
    return tuple(round(bg + amount * (fg - bg)) for fg, bg in zip(a, b))


@dataclass
class Phase:
    id: int
    name: str
    cycle: int | None
    condition: str
    start: datetime
    duration: float
    time: np.ndarray
    xz: np.ndarray
    flight: np.ndarray
    break_before: np.ndarray
    command: np.ndarray
    raw_count: int
    max_coordinate_error: float
    preceding_jump: float | None = None

    @property
    def reset(self):
        # Observed jumps are across phases and well separated from normal <1 m boundaries.
        return self.preceding_jump is not None and self.preceding_jump > 10


def verify_sources(study, assets):
    paper = json.loads((assets / "id261-evidence.json").read_text())
    source = study / "Raw recordings" / paper["source_pose"]
    if checksum(source) != paper["source_sha256"]:
        raise ValueError(f"Archived source checksum differs for {source}")
    raw = pd.read_csv(source, usecols=RAW_COLS, on_bad_lines="skip", low_memory=False)
    raw["stamp"] = pd.to_datetime(raw["Current Time"], format="mixed", errors="coerce")
    for column in (*POSE_COLS, "CurrentStep", "yawOutputDegPerSecond"):
        raw[column] = pd.to_numeric(raw[column], errors="coerce")
    raw = raw.dropna(subset=["stamp", *POSE_COLS]).sort_values("stamp", kind="stable")
    raw["flight"] = raw["flightDetected"].astype(str).str.strip().str.lower().eq("true")
    phases = []
    for row in paper["phases"]:
        start, duration = pd.Timestamp(row["phase_start_local"]), row["duration_s"]
        finish = start + pd.Timedelta(seconds=duration)
        observed = raw.loc[raw.CurrentStep.eq(row["step"]) & raw.stamp.ge(start) & raw.stamp.lt(finish)]
        observed = observed.drop_duplicates("stamp", keep="last")
        time = (observed["stamp"] - start).dt.total_seconds().to_numpy()
        data = np.asarray(row["path"], dtype=float)
        samples = np.searchsorted(time, data[:, 0] - .000051)
        if (len(time) != row["raw_pose_frames"] or np.any(samples >= len(time)) or
                not np.all(np.abs(time[samples] - data[:, 0]) < .000051)):
            raise ValueError(f"Raw pose count or sampled timestamps disagree for presentation {row['presentation_id']}")
        measured_gaps = np.r_[True, np.diff(time) > GAP_SECONDS]
        if (np.count_nonzero(measured_gaps) - 1 != row["pose_gap_count"] or
                not np.array_equal(measured_gaps[samples], data[:, 5]) or
                not np.array_equal(observed.flight.to_numpy()[samples], data[:, 4])):
            raise ValueError(f"Raw flight flags or gaps disagree for presentation {row['presentation_id']}")
        scale = row["world_units_per_metre"]
        raw_xz = observed[["GameObjectPosX", "GameObjectPosZ"]].to_numpy()
        if not np.allclose(raw_xz[0], row["origin_world_xz"], atol=1e-8, rtol=0):
            raise ValueError(f"Recorded origin differs for presentation {row['presentation_id']}")
        xz = data[:, 1:3] + np.asarray(row["origin_world_xz"]) / scale
        error = float(np.max(np.abs(xz - raw_xz[samples] / scale)))
        if error > .000051:
            raise ValueError(f"Original X/Z differ beyond evidence rounding for presentation {row['presentation_id']}")
        # The command is logged after gain/DC correction. One-second bins suppress visual aliasing.
        yaw_rate = observed["yawOutputDegPerSecond"].to_numpy()
        command = pd.Series(yaw_rate).groupby(time.astype(int)).median().reindex(range(math.ceil(duration))).to_numpy()
        jump = float(np.linalg.norm(xz[0] - phases[-1].xz[-1])) if phases else None
        phases.append(Phase(row["presentation_id"], row["phase"], row["cycle"], row["condition"], start,
                            duration, data[:, 0], xz, data[:, 4].astype(bool), data[:, 5].astype(bool),
                            command, len(time), error, jump))
    sequence = [(phase.cycle, phase.name) for phase in phases]
    if sequence != [(None, "setup")] * 2 + [(c, p) for c in range(1, 6) for p in "ABCD"]:
        raise ValueError("The evidence does not contain two setups followed by five complete A–D cycles.")
    return paper, phases


class Scene:
    def __init__(self, evidence, phases, speed):
        self.phases = phases
        self.evidence = evidence
        self.speed = speed
        self.t0 = np.r_[0, np.cumsum([p.duration for p in phases])]
        self.total = float(self.t0[-1])
        self.origin, self.scale = coordinates([p.xz for p in phases], PATH_BOX)
        self.xy = [self.project(p.xz) for p in phases]
        self.runs = [self.segments(p) for p in phases]
        max_command = max(float(np.nanmax(np.abs(p.command))) for p in phases)
        self.command_limit = max(10, math.ceil(max_command / 10) * 10)
        self.background = self.background_canvas()
        self.history = [self.background.image.copy()]
        for i, phase in enumerate(phases):
            self.draw_path(self.background, i, len(phase.time), active=False)
            self.history.append(self.background.image.copy())

    def project(self, xs):
        return self.origin + np.asarray(xs) * [self.scale, -self.scale]

    @staticmethod
    def segments(phase):
        segments = []
        start = 0
        for i in range(1, len(phase.time)):
            if phase.break_before[i] or phase.flight[i] != phase.flight[i - 1]:
                # Include the following sample at a raw-flag boundary if the log is continuous.
                segments.append((start, i - 1 if phase.break_before[i] else i, bool(phase.flight[start])))
                start = i
        segments.append((start, len(phase.time) - 1, bool(phase.flight[start])))
        assert all(not phase.break_before[a + 1:b + 1].any() for a, b, _ in segments)
        return segments

    def background_canvas(self):
        c = Canvas(SIZE, scale=2)
        c.text(57, 40, "One moth’s whole night", 57, serif=True)
        night = datetime.fromisoformat(self.evidence["night"])
        id_text = f"{self.evidence['animal_id']}   ·   {self.evidence['rig']}   ·   acquisition night {night.day} {night:%B %Y}"
        c.text(60, 110, id_text, 21, MUTED)
        c.text(1219, 108, f"{self.speed:g}× playback", 20, MUTED, anchor="rt")
        c.line([(59, 145), (1220, 145)], SEPARATOR)
        c.line([(471, 165), (471, 630)], SEPARATOR)
        left, top, right, bottom = MAP_BOX
        head = (1217, 169)
        c.text(*head, "Recorded virtual room", 19, MUTED, anchor="rt")
        # Generate the grid directly in recorded world metres. Do not rotate or re-center phases.
        x_ticks = np.arange(-5000, 5001, 500)
        z_ticks = np.arange(-5000, 5001, 500)
        for value in x_ticks:
            px, _ = self.project([value, 0])
            if left <= px <= right:
                c.line([(px, top + 44), (px, bottom - 26)], GRID if value == 0 else MAP_GRID)
        for value in z_ticks:
            _, py = self.project([0, value])
            if top + 44 <= py <= bottom - 26:
                c.line([(left, py), (right, py)], GRID if value == 0 else MAP_GRID)
        c.arrow(np.array([533., 224.]), 0, 25, MUTED)
        c.arrow(np.array([533., 224.]), 90, 25, MUTED)
        c.text(522, 178, "+Z", 16, MUTED)
        c.text(567, 214, "+X", 16, MUTED)
        scale_start, bar_y = 512, 609
        scale_end = scale_start + 500 * self.scale
        c.line([(scale_start, bar_y), (scale_end, bar_y)], IVORY, 2)
        for xpos in (scale_start, scale_end):
            c.line([(xpos, bar_y - 4), (xpos, bar_y + 4)], IVORY)
        c.text((scale_start + scale_end) / 2, 617, "500 virtual m", 15, MUTED, anchor="mt")
        self.context = c.image.copy()
        return c

    def draw_path(self, c, i, sample_count, *, active, final=False):
        phase = self.phases[i]
        points = self.xy[i]
        color = COLORS[phase.name]
        for start, end, flying in self.runs[i]:
            if start >= sample_count:
                break
            edge = min(end + 1, sample_count)
            alpha = (1 if active else .78 if final else .54) if flying else (.38 if active or final else .24)
            c.line(points[start:edge], mix(color, alpha), 3 if active else 1.85)
        if sample_count:
            start = points[0]
            if phase.reset:
                radius = 5 if active else 3
                diamond = [start + d for d in ((0, -radius), (radius, 0), (0, radius), (-radius, 0), (0, -radius))]
                c.line(diamond, mix(color, 1 if active else .72), 1.4)
            else:
                c.dot(start, 3.7 if active else 2.2, BG, mix(color, 1 if active else .78))
            if active:
                endpoint = points[sample_count - 1]
                c.dot(endpoint, 4, color if phase.flight[sample_count - 1] else mix(color, .50), BG)

    @staticmethod
    def color_key(c):
        for i, (name, label) in enumerate((("setup", "Setup"), ("A", "Sky"), ("B", "Sky + swarm"), ("C", "Swarm"), ("D", "Blank"))):
            x = (62, 132, 197, 308, 392)[i]
            c.line([(x, 575), (x + 10, 575)], COLORS[name], 3)
            c.text(x + 15, 565, label, 15, MUTED)

    def phase_strip(self, c, elapsed):
        left, top, width = 60, 523, 383
        for i, phase in enumerate(self.phases):
            a, b = self.t0[i], self.t0[i + 1]
            x0, x1 = left + a / self.total * width, left + b / self.total * width
            c.line([(x0, top), (x1 - 2, top)], mix(COLORS[phase.name], .36), 7)
            if elapsed > a:
                done = left + min(elapsed, b) / self.total * width
                c.line([(x0, top), (max(x0, done - 2), top)], COLORS[phase.name], 7)
            if i == 0:
                c.text(x0, 491, "Setup", 13, MUTED)
            elif phase.name == "A":
                c.text(x0, 491, str(phase.cycle), 14, MUTED)
        c.text(left, 537, "0 min", 14, MUTED)
        c.text(left + width, 537, f"{round(self.total / 60)} min", 14, MUTED, anchor="rt")

    def command_trace(self, c, phase, seconds):
        left, right, top, bottom = 62, 438, 386, 455
        mid = (top + bottom) / 2
        c.text(left, 352, "Logged yaw command", 19, IVORY)
        c.text(right, 354, "1 s median", 15, MUTED, anchor="rt")
        c.line([(left, mid), (right, mid)], GRID)
        c.text(left, top - 4, f"±{self.command_limit}°/s", 13, MUTED)
        values = phase.command[:min(len(phase.command), int(seconds) + 1)]
        span = np.arange(len(values)) / phase.duration
        trace = np.column_stack((left + span * (right - left), mid - values * (bottom - top) / (2 * self.command_limit)))
        cuts = np.flatnonzero(~np.isfinite(values))
        for run in np.split(np.arange(len(values)), cuts):
            ids = run[np.isfinite(values[run])]
            if len(ids) > 1:
                c.line(trace[ids], COLORS[phase.name], 1.25)

    def paint(self, elapsed, final=False):
        i = min(len(self.phases) - 1, bisect_right(self.t0, elapsed) - 1)
        phase = self.phases[i]
        phase_time = min(phase.duration, max(0, elapsed - self.t0[i]))
        c = Canvas(SIZE, scale=2)
        if final:
            c.image.paste(self.context)
            for j, p in enumerate(self.phases):
                self.draw_path(c, j, len(p.time), active=False, final=True)
            c.text(60, 187, "Complete recording", 21, MUTED)
            c.text(57, 224, "22 phases", 52, serif=True)
            c.text(62, 298, "2 setup bouts · 5 A–D cycles", 23)
            c.text(62, 355, f"{observed_duration(self.total)} of recorded phases", 25)
            resets = sum(p.reset for p in self.phases)
            c.text(62, 401, f"{resets} observed resets", 22, MUTED)
            c.text(62, 432, "Each phase starts at its logged position.", 17, MUTED)
        else:
            c.image.paste(self.history[i])
            shown = max(1, int(np.searchsorted(phase.time, phase_time, side="right")))
            self.draw_path(c, i, shown, active=True)
            heading = f"Cycle {phase.cycle} of 5   /   phase {phase.name}" if phase.cycle else f"Setup {i + 1} of 2"
            c.text(60, 187, heading, 21, MUTED)
            label = {"setup": "Flight setup", "A": "Milky Way", "B": "Sky + swarm", "C": "Swarm alone", "D": "Blank"}[phase.name]
            c.text(57, 226, label, 52, COLORS[phase.name], serif=True)
            c.text(62, 292, f"{clock(phase_time)} / {observed_duration(phase.duration)}", 34)
            tag = "New start after rig reset" if phase.reset and phase_time < 22 else f"{clock(elapsed)} across recorded phases"
            c.text(62, 333, tag, 16, MUTED)
            self.command_trace(c, phase, phase_time)
        self.phase_strip(c, elapsed)
        self.color_key(c)
        c.line([(60, 646), (1220, 646)], SEPARATOR)
        c.text(61, 663, "Tethered moth with programmed forward translation. Positions use the same virtual X/Z grid throughout.", 17, MUTED)
        c.dot((816, 696), 3.2, BG, MUTED)
        c.text(827, 688, "phase start", 15, MUTED)
        c.line([(916, 692), (920, 696), (916, 700), (912, 696), (916, 692)], MUTED)
        c.text(927, 688, "reset start", 15, MUTED)
        c.line([(1011, 696), (1024, 696)], mix(MUTED, .45), 2)
        c.text(1031, 688, "flight flag off", 15, MUTED)
        return c.finish()


def encode(scene, assets, speed):
    count = math.ceil((INTRO + scene.total / speed + OUTRO) * FPS)
    with TemporaryDirectory(prefix="whole-night-", dir=assets) as temp:
        directory = Path(temp)
        movie = directory / "id261-whole-night.mp4"
        poster = directory / "id261-whole-night.png"
        final = scene.paint(scene.total, final=True)
        final.save(poster)
        opening = scene.paint(0)
        ffmpeg = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pixel_format", "rgb24",
                  "-video_size", f"{SIZE[0]}x{SIZE[1]}", "-framerate", str(FPS), "-i", "pipe:0",
                  "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "fast", "-crf", "16",
                  "-movflags", "+faststart", str(movie)]
        with subprocess.Popen(ffmpeg, stdin=subprocess.PIPE) as media:
            for frame in range(count):
                time = frame / FPS
                elapsed = (time - INTRO) * speed
                view = opening if elapsed <= 0 else final if elapsed >= scene.total else scene.paint(elapsed)
                media.stdin.write(view.tobytes())
            media.stdin.close()
            if media.wait():
                raise RuntimeError("Whole-night movie encoding failed.")
        probe = json.loads(subprocess.check_output(["ffprobe", "-v", "error", "-show_streams", "-of", "json", str(movie)]))
        stream, = probe["streams"]
        if (stream["codec_name"], stream["width"], stream["height"], int(stream["nb_frames"])) != ("h264", *SIZE, count):
            raise ValueError("Film does not match expected geometry or frame count.")
        movie.replace(assets / movie.name)
        poster.replace(assets / poster.name)
    return count, float(stream["duration"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study", required=True, type=Path)
    parser.add_argument("--assets", type=Path, help="Use an explicit trajectory-study assets directory.")
    parser.add_argument("--speed", type=float, default=SPEED)
    args = parser.parse_args()
    if not np.isfinite(args.speed) or args.speed <= 0:
        parser.error("--speed must be positive and finite.")
    study = args.study.resolve()
    assets = (args.assets or study / "Flight visualization" / "trajectory-study" / "assets").resolve()
    evidence, phases = verify_sources(study, assets)
    scene = Scene(evidence, phases, args.speed)
    frames, seconds = encode(scene, assets, args.speed)
    result = dict(
        animal=evidence["animal_id"], acquisitionNight=evidence["night"], rig=evidence["rig"],
        rawPose=evidence["source_pose"], sha256=evidence["source_sha256"],
        playback=dict(seconds=seconds, fps=FPS, frames=frames, speed=args.speed,
                      sourcePhaseSeconds=scene.total, introductoryHoldSeconds=INTRO, finalHoldSeconds=OUTRO),
        map=dict(virtualMetresPerPixel=1 / scene.scale, directions="+X right; +Z up",
                 geometry="Add each recorded phase origin to its display-sampled positions. Equal scale and one shared map origin. No rotation or phase re-centering.",
                 joinRule="No phase boundaries or intra-phase raw gaps above 0.25 s are joined."),
        inputWave="Logged yawOutputDegPerSecond, one-second median within each phase; missing bins remain gaps.",
        phases=[dict(id=p.id, phase=p.name, cycle=p.cycle, startLocal=p.start.isoformat(), durationSeconds=p.duration,
                     rawFrames=p.raw_count, plottedPoints=len(p.time), originVirtualXZ=p.xz[0].tolist(),
                     precedingJumpVirtualM=p.preceding_jump, observedReset=p.reset,
                     gaps=int(np.count_nonzero(p.break_before) - 1), maxVerificationErrorM=p.max_coordinate_error)
                for p in phases],
    )
    (assets / "id261-whole-night-evidence.json").write_text(json.dumps(result, indent=2, allow_nan=False) + "\n")
    print(f"Verified {len(phases)} phases and encoded {seconds:g} s of video to {assets}")


if __name__ == "__main__":
    main()
