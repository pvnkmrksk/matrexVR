"""Generate a navigable PDF for visual review of each recorded Kannadi block."""

import argparse
from collections import Counter, defaultdict
from dataclasses import dataclass
from datetime import datetime
import json
import math
from pathlib import Path
from urllib.parse import urlencode, urlsplit
import re

import numpy as np
import pandas as pd
from PIL import Image
from reportlab.lib.colors import HexColor, Color, white
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.utils import ImageReader
from reportlab.pdfgen.canvas import Canvas

from analyze import RIGS, minimum_image, read_epochs
from extract import SAMPLE_HZ
from radial_baselines import experiment_name


PAGE_W, PAGE_H = landscape(A4)
MARGIN = 24
COLS, ROWS = 3, 4
CARDS = COLS * ROWS
FONT = "Helvetica"
BOLD = "Helvetica-Bold"
INK, MUTED, BORDER = map(HexColor, ("#16283b", "#4d6074", "#dce3eb"))
LINK = HexColor("#087259")
FRESH, FLAG, TURN = "#d4e5f4", "#d58a32", "#9856ac"
SPEEDS = ("#d4e5f4", "#9dcae4", "#64a9d2", "#2d7db6", "#175889", "#11385b")
RIG_COLORS = (
    "#196bbb", "#b74527", "#19804f", "#9a3e97", "#a37311", "#017884", "#be5173", "#5a56bf",
    "#406a26", "#66583d", "#8c3949", "#3b7c96", "#be841a", "#344ca4", "#177266", "#92609c",
)
RUN_ID = re.compile(r"\d{8}_\d{6}")
STATUS_COLOR = {
    "Movement visible": "#225c77",
    "No clear movement": "#985717",
    "Limited tracking": "#835018",
    "No fresh tracking": "#667484",
}


@dataclass
class Panel:
    epoch: object
    positions: np.ndarray
    fresh: np.ndarray
    speed: np.ndarray
    yaw_rate: np.ndarray
    jumps: np.ndarray
    assesses: np.ndarray
    moving: np.ndarray
    status: str
    short: bool
    build: str = ""
    recording_status: str = ""

def panel_for(epoch, args):
    raw = epoch.review_poses
    positions = raw[:, :, :2] * (100 / epoch.world_units_per_m)
    fresh = np.isfinite(raw[:, :, 3])
    speed = np.full(fresh.shape, np.nan)
    yaw_rate = np.full(fresh.shape, np.nan)
    jumps = np.zeros(fresh.shape, dtype=bool)

    # Match the 0.8-second movement window and jump screen used for the
    # interaction analysis, with a value at each 5 Hz display sample.
    half_width = 2
    span = 2 * half_width
    if len(raw) >= 1 + span:
        indexes = np.arange(half_width, len(raw) - half_width)
        before, after = indexes - half_width, indexes + half_width
        elapsed = raw[after, :, 3] - raw[before, :, 3]
        valid = (elapsed >= .50) & (elapsed <= 1.10) & fresh[indexes]
        dt = np.where(valid, elapsed, np.nan)
        delta = minimum_image(positions[after] - positions[before], epoch.boundary_cm)
        speed_raw = np.linalg.norm(delta, axis=2) / dt
        yaw_raw = ((raw[after, :, 2] - raw[before, :, 2] + 180) % 360 - 180) / dt
        steps = minimum_image(np.diff(positions, axis=0), epoch.boundary_cm)
        fast_steps = np.linalg.norm(steps, axis=2) * SAMPLE_HZ > args.max_speed_cm_s
        contaminated = np.lib.stride_tricks.sliding_window_view(fast_steps, span, axis=0).any(axis=2)
        simultaneous = fast_steps.sum(axis=1) >= 3
        padded = np.pad(simultaneous, (SAMPLE_HZ, SAMPLE_HZ + 1))
        shared = np.lib.stride_tricks.sliding_window_view(padded, 2 * SAMPLE_HZ + 1).any(axis=1)
        contaminated |= shared[indexes, None] | (speed_raw > args.max_speed_cm_s)
        valid &= ~contaminated
        jumps[indexes] = contaminated
        jumps[1:] |= fast_steps
        speed[indexes] = np.where(valid, speed_raw, np.nan)
        yaw_rate[indexes] = np.where(valid, yaw_raw, np.nan)

    speed_active = speed >= args.speed_cm_s
    yaw_active = np.abs(yaw_rate) >= args.turn_deg_s
    translation = (
        (speed_active.sum(axis=0) / SAMPLE_HZ >= 1)
        & (np.where(speed_active, speed, 0).sum(axis=0) / SAMPLE_HZ >= 1)
    )
    turning = (
        (yaw_active.sum(axis=0) / SAMPLE_HZ >= 1)
        & (np.where(yaw_active, np.abs(yaw_rate), 0).sum(axis=0) / SAMPLE_HZ >= 15)
    )
    moving = translation | turning
    assessed = np.isfinite(speed) | np.isfinite(yaw_rate)
    assesses = assessed.sum(axis=0) >= 2 * SAMPLE_HZ
    if moving.any():
        status = "Movement visible"
    elif assesses.any():
        status = "No clear movement"
    elif fresh.any():
        status = "Limited tracking"
    else:
        status = "No fresh tracking"
    return Panel(epoch, positions, fresh, speed, yaw_rate, jumps, assesses, moving,
                 status, epoch.duration < args.short_s)


def day_text(day):
    return datetime.strptime(day, "%Y%m%d").strftime("%d %B %Y").lstrip("0")


def clock_text(run):
    text = run[9:]
    return f"{text[:2]}:{text[2:4]}:{text[4:6]}"


def message(canvas, x, y, text, size=9, fill=INK, bold=False):
    canvas.setFillColor(fill)
    canvas.setFont(BOLD if bold else FONT, size)
    canvas.drawString(x, y, text)


def aligned_right(canvas, x, y, text, size=9, fill=MUTED):
    canvas.setFillColor(fill)
    canvas.setFont(FONT, size)
    canvas.drawRightString(x, y, text)


def fitted(canvas, x, y, width, text, size, fill=MUTED):
    if canvas.stringWidth(text, FONT, size) > width:
        while text and canvas.stringWidth(text + "...", FONT, size) > width:
            text = text[:-1]
        text += "..."
    message(canvas, x, y, text, size, fill)


def line(canvas, x1, y1, x2, y2, color, width=0.65):
    canvas.setStrokeColor(color)
    canvas.setLineWidth(width)
    canvas.line(x1, y1, x2, y2)


def color_mix(color, white_share):
    return Color(*(c * (1 - white_share) + white_share for c in (color.red, color.green, color.blue)))


def graphic_box(canvas, x, y, w, h):
    canvas.setStrokeColor(BORDER)
    canvas.setLineWidth(.45)
    canvas.rect(x, y, w, h, fill=0, stroke=1)


def contiguous(points, eligible, forbidden):
    good = np.flatnonzero(eligible)
    if len(good) == 0:
        return []
    starts = np.r_[0, np.flatnonzero((np.diff(good) != 1) | forbidden[good[1:]]) + 1]
    ends = np.r_[starts[1:], len(good)]
    return [points[good[a:b]] for a, b in zip(starts, ends)]


def draw_path(canvas, path_points, color, width):
    if len(path_points) == 1:
        canvas.setFillColor(color)
        canvas.circle(*path_points[0], 1.05, stroke=0, fill=1)
        return
    path = canvas.beginPath()
    path.moveTo(*path_points[0])
    previous = None
    for px, py in path_points[1:]:
        point = (round(float(px), 2), round(float(py), 2))
        if point != previous:
            path.lineTo(*point)
            previous = point
    canvas.setStrokeColor(color)
    canvas.setLineWidth(width)
    canvas.drawPath(path)


def nice_scale(span):
    size = 10 ** math.floor(math.log10(span / 3))
    return max(f * size for f in (1, 2, 5, 10) if f * size <= span / 3)


def draw_trajectory(canvas, panel, x, y, w, h):
    pts = panel.positions
    finite = np.isfinite(pts).all(axis=2)
    if not finite.any():
        graphic_box(canvas, x, y, w, h)
        message(canvas, x + 7, y + h / 2, "No pose coordinates", 7, MUTED)
        return
    clean_points = pts[finite & ~panel.jumps]
    bounds_points = clean_points if len(clean_points) else pts[finite]
    mins, maxs = bounds_points.min(axis=0), bounds_points.max(axis=0)
    center = (mins + maxs) / 2
    span = max(4, float(np.max(maxs - mins)) * 1.13)
    # Keep one centimeter scale in both axes while using the available rectangle.
    ratio = min(w, h) / span
    mapped = (pts - center) * ratio + [x + w / 2, y + h / 2]
    canvas.saveState()
    clip = canvas.beginPath()
    clip.rect(x, y, w, h)
    canvas.clipPath(clip, stroke=0, fill=0)
    canvas.setLineCap(1)
    for rig, label in enumerate(RIG_COLORS):
        points = mapped[:, rig]
        bad = panel.jumps[:, rig].copy()
        if panel.epoch.boundary_cm is not None:
            raw_delta = np.abs(np.diff(pts[:, rig], axis=0))
            bad[1:] |= (raw_delta > panel.epoch.boundary_cm / 2).any(axis=1)
        color = HexColor(label)
        used = finite[:, rig] & ~panel.jumps[:, rig]
        fresh = used & panel.fresh[:, rig]
        for segment in contiguous(points, used, bad):
            draw_path(canvas, segment, color_mix(color, .76), .42)
        for segment in contiguous(points, fresh, bad):
            draw_path(canvas, segment, color, .64)
        if used.any():
            end = np.flatnonzero(fresh if fresh.any() else used)[-1]
            canvas.setFillColor(color if fresh.any() else color_mix(color, .65))
            canvas.circle(*points[end], 1.2, stroke=0, fill=1)
    canvas.restoreState()
    graphic_box(canvas, x, y, w, h)
    scale = nice_scale(span)
    line(canvas, x + 3, y - 4, x + 3 + ratio * scale, y - 4, INK, .64)
    message(canvas, x + 6 + ratio * scale, y - 6, f"{scale:g} cm", 6.1, MUTED)


def rgb(hex_color):
    return tuple(bytes.fromhex(hex_color[1:]))


def speed_image(panel, turn_threshold):
    # Bound image width without hiding a short burst in a long block.
    group = max(1, math.ceil(len(panel.positions) / 300))
    bins = np.arange(0, len(panel.positions), group)
    known = np.isfinite(panel.positions).all(axis=2)
    present = np.logical_or.reduceat(known, bins, axis=0)
    fresh = np.logical_or.reduceat(panel.fresh, bins, axis=0)
    jumps = np.logical_or.reduceat(panel.jumps, bins, axis=0)
    top_speed = np.maximum.reduceat(np.nan_to_num(panel.speed, nan=-1), bins, axis=0)
    turn = np.logical_or.reduceat(np.abs(panel.yaw_rate) >= turn_threshold, bins, axis=0)
    code = np.digitize(top_speed, (.5, 2, 5, 10, 20))
    palette = np.array([rgb(value) for value in SPEEDS], dtype=np.uint8)
    base = palette[code]
    base[~fresh] = rgb("#edf0f3")
    base[~present] = rgb("#ffffff")
    light_rows = base.copy()
    light_rows[turn] = rgb(TURN)
    base[jumps] = light_rows[jumps] = rgb(FLAG)
    pixels = np.empty((RIGS * 3, len(bins), 3), dtype=np.uint8)
    pixels[0::3] = pixels[1::3] = base.transpose(1, 0, 2)
    pixels[2::3] = light_rows.transpose(1, 0, 2)
    return Image.fromarray(pixels)


def draw_time_series(canvas, panel, x, y, w, h, args):
    canvas.drawImage(ImageReader(speed_image(panel, args.turn_deg_s)), x, y, width=w, height=h)
    graphic_box(canvas, x, y, w, h)
    for tick in (1, 4, 8, 12, 16):
        row = y + h - (tick - .5) * h / RIGS
        aligned_right(canvas, x - 5, row - 1.8, str(tick), 5.2)
    for rig, color in enumerate(RIG_COLORS):
        canvas.setFillColor(HexColor(color))
        canvas.rect(x - 3.2, y + h - (rig + 1) * h / RIGS, 2.15, h / RIGS, stroke=0, fill=1)
    message(canvas, x, y - 7, "0", 6.1, MUTED)
    aligned_right(canvas, x + w, y - 7, f"{panel.epoch.duration:g} s", 6.1)


def subtitles(panel):
    epoch = panel.epoch
    trial, step, _, _, phase = epoch.context
    loc = f"Trial {trial + 1}  /  Step {step + 1}"
    if phase == "preStimulus":
        loc += "  /  Lead-in"
    elif phase == "postStimulus":
        loc += "  /  Post-stimulus"
    experiment = experiment_name(epoch)
    if epoch.mode == "Swarm" and (("swarm" in epoch.config and epoch.config["swarm"] is None) or
                                  epoch.config.get("agentCount", epoch.config.get("numberOfLocusts")) == 0):
        experiment = "Blank control"
    elif epoch.mode == "Mirror":
        experiment = "Kannadi peer avatars  /  " + experiment.replace("×", " x ")
    elif epoch.mode == "Swarm":
        experiment = "Swarm  /  " + experiment.replace(" · standalone", "").replace(" · lead-in", "")
    elif epoch.mode == "Mixed":
        cfg = epoch.config
        count = cfg.get("agentCount")
        count_label = f"{count:g}" if isinstance(count, (int, float)) else "?"
        offsets = len(cfg.get("avatarCopyOffsets") or [])
        experiment = f"Kannadi  /  {count_label} generated  /  {offsets} copies/peer"
        if cfg.get("hideStationaryAnimals") is not None:
            experiment += "  /  " + ("Walking only" if cfg["hideStationaryAnimals"] else "Always visible")
    return loc, experiment


def draw_panel(canvas, panel, x, y, w, h, args):
    top = y + h
    color = HexColor(STATUS_COLOR[panel.status])
    canvas.setFillColor(white)
    canvas.setStrokeColor(BORDER)
    canvas.setLineWidth(.65)
    canvas.roundRect(x, y, w, h, 5, stroke=1, fill=1)
    canvas.setFillColor(color_mix(color, .90))
    canvas.roundRect(x + 1, top - 24, w - 2, 23, 4, stroke=0, fill=1)
    message(canvas, x + 7, top - 10, f"{clock_text(panel.epoch.run)}   B{panel.epoch.number + 1:02d}",
            8.7, INK, True)
    aligned_right(canvas, x + w - 7, top - 10, f"{panel.epoch.duration:g} s" + ("  SHORT" if panel.short else ""),
                  7.2, color)
    if args.replay_url:
        target = urlencode({"run": panel.epoch.run, "block": panel.epoch.number + 1})
        replay = f"{args.replay_url}#{target}"
        baseline = top - 10
        canvas.linkURL(replay, (x, y, x + w, top - 15), thickness=0)
        for label, left, url in (
            ("Open block", x + w - 181, replay),
            ("Open whole trial", x + w - 132, replay + "&span=trial"),
        ):
            message(canvas, left, baseline, label, 7.2, LINK)
            right = left + canvas.stringWidth(label, FONT, 7.2)
            canvas.setStrokeColor(LINK)
            canvas.setLineWidth(.45)
            canvas.line(left, baseline - 1.4, right, baseline - 1.4)
            canvas.linkURL(url, (left - 3, top - 15, right + 3, top - 1), thickness=0)
    loc, experiment = subtitles(panel)
    if panel.build:
        fitted(canvas, x + 7, top - 19, w * .53, loc, 6.8)
        name = panel.build.removeprefix("MATREX VR ").removesuffix(" Linux")
        if panel.recording_status in {"open", "failed"}:
            name += " / unsealed"
        fitted(canvas, x + w * .55, top - 19, w * .42, name, 6.4)
    else:
        fitted(canvas, x + 7, top - 19, w - 14, loc, 7.0)
    fitted(canvas, x + 7, top - 32, w - 14, experiment, 7.1, INK)
    meta = f"{panel.moving.sum()} moving  /  {panel.fresh.any(axis=0).sum()} fresh"
    fitted(canvas, x + 7, top - 42, w * .47, panel.status, 7.1, color)
    aligned_right(canvas, x + w - 7, top - 42, meta, 6.9)
    base = y + 13
    graph_h = h - 72
    message(canvas, x + 7, base + graph_h + 3, "XY path", 6.4, MUTED, True)
    time_x = x + w * .48 + 11
    message(canvas, time_x, base + graph_h + 3, "VR movement over time", 6.4, MUTED, True)
    draw_trajectory(canvas, panel, x + 7, base, w * .47 - 8, graph_h)
    draw_time_series(canvas, panel, time_x, base, x + w - time_x - 7, graph_h, args)


def day_header(canvas, day, page_in_day, pages, total):
    message(canvas, MARGIN, PAGE_H - 25, day_text(day), 18, INK, True)
    message(canvas, MARGIN, PAGE_H - 39, f"{total} blocks  /  page {page_in_day} of {pages}", 8, MUTED)
    aligned_right(canvas, PAGE_W - MARGIN, PAGE_H - 26, "Day index", 8, INK)
    canvas.linkRect("", "index", (PAGE_W - MARGIN - 65, PAGE_H - 30, PAGE_W - MARGIN, PAGE_H - 15), thickness=0)
    # The swatches link path colors to the per-rig rows in each speed plot.
    for index, value in enumerate(RIG_COLORS):
        x = PAGE_W - MARGIN - 17 * (RIGS - index)
        canvas.setFillColor(HexColor(value))
        canvas.rect(x, PAGE_H - 39, 5, 5, stroke=0, fill=1)
        message(canvas, x + 6, PAGE_H - 39, str(index + 1), 5.5, MUTED)


def draw_index(canvas, panels_by_day, empty_by_day, page_starts, args):
    canvas.bookmarkPage("index")
    canvas.addOutlineEntry("Day index", "index", 0)
    message(canvas, MARGIN + 4, PAGE_H - 40, "Kannadi trial movement atlas", 26, INK, True)
    all_panels = [p for panels in panels_by_day.values() for p in panels]
    message(canvas, MARGIN + 5, PAGE_H - 60,
            f"{len(all_panels)} recorded blocks across {len({p.epoch.run for p in all_panels})} runs  /  Click a date to jump to its panels.",
            11, MUTED)
    message(canvas, MARGIN + 5, PAGE_H - 76,
            "B counts blocks from the start of each run. One trial can include several blocks." +
            (" Open whole trial starts at the clicked block." if args.replay_url else ""), 9.5, MUTED)
    y = PAGE_H - 97
    columns = (28, 153, 219, 279, 376, 484, 581, 692, 765)
    headings = ("Recording date", "Runs", "Blocks", "Short", "No clear motion", "Limited input",
                "No fresh input", "No CSV", "Page")
    for x, label in zip(columns, headings):
        message(canvas, x + 4, y, label, 8.6, INK, True)
    y -= 14
    row_spacing = min(26, 283 / len(panels_by_day))
    for day, panels in sorted(panels_by_day.items()):
        counts = Counter(p.status for p in panels)
        canvas.setFillColor(HexColor("#f1f5f8"))
        canvas.rect(MARGIN + 4, y - 9, PAGE_W - 2 * (MARGIN + 4), 22, stroke=0, fill=1)
        row = (
            day_text(day), len({p.epoch.run for p in panels}), len(panels), sum(p.short for p in panels),
            counts["No clear movement"], counts["Limited tracking"], counts["No fresh tracking"],
            len(empty_by_day[day]), page_starts[day],
        )
        for x, item in zip(columns, row):
            message(canvas, x + 4, y - 1, str(item), 9, INK, x == columns[0])
        canvas.linkRect("", day, (MARGIN + 4, y - 9, PAGE_W - MARGIN - 4, y + 13), thickness=0)
        y -= row_spacing

    y -= 6
    message(canvas, MARGIN + 5, y, "How to read a panel", 13, INK, True)
    for text in (
        "XY paths share the block's world coordinates. Solid color marks fresh tracker input and pale color shows other recorded poses.",
        "The dot marks the last fresh pose. Each path panel has its own scale and paths break at wrap seams and abrupt jumps.",
        "The time series runs from rig 1 at the top to rig 16 at the bottom. Darker blue marks faster movement in cm/s.",
    ):
        y -= 15
        message(canvas, MARGIN + 5, y, text, 9.5, MUTED)
    y -= 20
    key = [
        ("#edf0f3", "Pose without fresh input"), (FRESH, "Fresh input / low speed"), (SPEEDS[3], "5-10 cm/s"),
        (SPEEDS[-1], "20+ cm/s"), (TURN, f"Turn {args.turn_deg_s:g}+ deg/s"), (FLAG, "Abrupt pose jump"),
    ]
    x = MARGIN + 5
    for color, label in key:
        canvas.setFillColor(HexColor(color))
        canvas.rect(x, y, 7, 7, stroke=0, fill=1)
        message(canvas, x + 10, y - .5, label, 8, MUTED)
        x += 22 + canvas.stringWidth(label, FONT, 8)
    y -= 25
    message(canvas, MARGIN + 5, y, "Screening markers", 13, INK, True)
    for text in (
        f"Short means under {args.short_s:g} s. No clear motion means at least one rig has 2 s of assessable data and none meets the movement rule.",
        f"The movement rule is 1 s at {args.speed_cm_s:g}+ cm/s with 1 cm of travel, or 1 s at {args.turn_deg_s:g}+ deg/s with 15 degrees of turning.",
        "Limited input means fresh input was present but there was too little assessable data. White plot cells have no recorded pose.",
        "Trial and step labels start at 1 on the cards. The CSV keeps the original zero-based indices and lists folders without pose CSVs.",
        "The screening markers describe the tracker record. Animal presence and operator intent require separate evidence.",
    ):
        y -= 15
        message(canvas, MARGIN + 5, y, text, 9.5, MUTED)
    canvas.showPage()


def panel_record(panel, page):
    epoch = panel.epoch
    def ids(values):
        return " ".join(f"VR{rig+1}" for rig in np.flatnonzero(values))
    trial, step, cumulative, config_file, phase = epoch.context
    cfg = epoch.config
    matrix = cfg.get("visibilityMatrix") or {}
    matrix_rows = matrix.get("rows") or []
    return {
        "date": epoch.day, "run": epoch.run, "block": epoch.number + 1, "pdf_page": page,
        "build": panel.build, "recording_status": panel.recording_status,
        "trial_csv_index": trial, "step_csv_index": step, "cumulative_csv_step": cumulative,
        "phase": phase, "mode": epoch.mode, "config_file": config_file, "settings": subtitles(panel)[1],
        "agent_count": cfg.get("agentCount"), "agent_speed": cfg.get("agentSpeed"),
        "avatar_copies_per_peer": len(cfg.get("avatarCopyOffsets") or []) if epoch.mode == "Mixed" else None,
        "hide_stationary_animals": cfg.get("hideStationaryAnimals"),
        "periodic_boundary": cfg.get("periodicBoundary"),
        "boundary_x": cfg.get("boundaryLengthX"), "boundary_z": cfg.get("boundaryLengthZ"),
        "seamless_periodic_view": cfg.get("seamlessPeriodicView"),
        "visibility_matrix_enabled": matrix.get("enabled"),
        "configured_peer_edges": (
            sum(bool(cell) for i, row in enumerate(matrix_rows) for j, cell in enumerate(row) if i != j)
            if matrix_rows else None
        ),
        "model": cfg.get("kannadiModelPath") or cfg.get("modelPath") or cfg.get("kannadiTilePrefab"),
        "run_offset_s": epoch.start, "duration_s": epoch.duration, "short": panel.short, "status": panel.status,
        "fresh_rigs": int(panel.fresh.any(axis=0).sum()), "assessable_rigs": int(panel.assesses.sum()),
        "moving_rigs": int(panel.moving.sum()), "moving_rig_ids": ids(panel.moving),
        "assessable_rig_ids": ids(panel.assesses), "jump_time_s": panel.jumps.any(axis=1).sum() / SAMPLE_HZ,
    }


def create_atlas(panels_by_day, empty_by_day, args):
    starts = {}
    next_page = 2
    for day, panels in sorted(panels_by_day.items()):
        starts[day] = next_page
        next_page += max(1, math.ceil(len(panels) / CARDS))
    canvas = Canvas(str(args.output / "kannadi_trial_atlas.pdf"), pagesize=(PAGE_W, PAGE_H), pageCompression=1)
    canvas.setTitle("Kannadi trial movement atlas")
    canvas.setAuthor("MATREX VR")
    draw_index(canvas, panels_by_day, empty_by_day, starts, args)
    gap_x, gap_y = 9, 8
    card_w = (PAGE_W - MARGIN * 2 - gap_x * (COLS - 1)) / COLS
    card_h = (PAGE_H - 77 - gap_y * (ROWS - 1)) / ROWS
    rows = []
    for day, panels in sorted(panels_by_day.items()):
        pages = max(1, math.ceil(len(panels) / CARDS))
        for page_index in range(pages):
            if page_index == 0:
                canvas.bookmarkPage(day)
                canvas.addOutlineEntry(day_text(day), day, 0)
            page = starts[day] + page_index
            day_header(canvas, day, page_index + 1, pages, len(panels))
            if not panels:
                message(canvas, MARGIN, PAGE_H - 96, "No recorded pose blocks for this date.", 12, MUTED)
            for i, panel in enumerate(panels[page_index * CARDS:(page_index + 1) * CARDS]):
                x = MARGIN + i % COLS * (card_w + gap_x)
                y = PAGE_H - 50 - (i // COLS) * (card_h + gap_y) - card_h
                draw_panel(canvas, panel, x, y, card_w, card_h, args)
                rows.append(panel_record(panel, page))
            footer = (("Click a plot to open its block  /  " if args.replay_url else "") +
                      f"B = block within run  /  SHORT < {args.short_s:g} s  /  XY in cm  /  Clock times from run-folder names")
            message(canvas, MARGIN, 14, footer, 7.2, MUTED)
            aligned_right(canvas, PAGE_W - MARGIN, 14, f"{page} / {next_page - 1}", 7.2, MUTED)
            canvas.showPage()
    canvas.save()
    pd.DataFrame(rows).to_csv(args.output / "block_review_index.csv", index=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", required=True, type=Path)
    parser.add_argument("--annotations", required=True, type=Path)
    inputs = parser.add_mutually_exclusive_group(required=True)
    inputs.add_argument("--data", type=Path, help="Local copy of the archived run folders")
    inputs.add_argument("--run-inventory", type=Path, help="Inventory from scan_archive.py")
    parser.add_argument("--output", required=True, type=Path)
    replay = parser.add_mutually_exclusive_group()
    replay.add_argument("--replay", type=Path, help="Local recording viewer HTML for file links.")
    replay.add_argument("--replay-url", help="Browser URL of the served recording viewer.")
    parser.add_argument("--speed-cm-s", type=float, default=.5)
    parser.add_argument("--turn-deg-s", type=float, default=10)
    parser.add_argument("--short-s", type=float, default=15)
    parser.add_argument("--max-speed-cm-s", type=float, default=100)
    args = parser.parse_args()
    if args.replay:
        args.replay_url = args.replay.resolve(strict=True).as_uri()
    elif args.replay_url:
        target = urlsplit(args.replay_url)
        if target.scheme not in {"http", "https"} or not target.netloc or target.fragment:
            parser.error("--replay-url requires an HTTP(S) URL without a fragment")
    args.output.mkdir(parents=True, exist_ok=True)
    panels_by_day, empty_by_day = defaultdict(list), defaultdict(list)
    if args.run_inventory:
        source_rows = pd.read_csv(args.run_inventory, keep_default_na=False).sort_values("run").to_dict("records")
    else:
        source_rows = [
            {"run": folder.name, "build": "", "pose_csvs": len(list(folder.glob("*.csv")))}
            for folder in sorted(args.data.iterdir()) if folder.is_dir() and RUN_ID.fullmatch(folder.name)
        ]
    for row in source_rows:
        run, build = row["run"], row["build"]
        day = run[:8]
        panels_by_day[day]
        run_annotations = args.annotations / run
        manifest = run_annotations / "recording_manifest.json"
        lifecycle = (json.loads(manifest.read_bytes()).get("lifecycle") or {}) if manifest.is_file() else {}
        epochs, audit = read_epochs(
            args.cache / run, run_annotations, args.speed_cm_s, args.max_speed_cm_s, include_review=True,
        )
        if args.run_inventory and len(audit) != row["pose_csvs"]:
            raise ValueError(f"{run}: cached {len(audit)} of {row['pose_csvs']} pose CSVs.")
        if not epochs:
            if row["pose_csvs"]:
                raise ValueError(f"{run} has a CSV and no pose cache. Run extract.py first.")
            empty_by_day[day].append((run, build))
        for epoch in epochs:
            panel = panel_for(epoch, args)
            panel.build = build
            panel.recording_status = lifecycle.get("status", "")
            panels_by_day[day].append(panel)
    create_atlas(panels_by_day, empty_by_day, args)
    pd.DataFrame(
        [{"date": date, "run_folder": run, "build": build}
         for date, runs in sorted(empty_by_day.items()) for run, build in runs],
        columns=("date", "run_folder", "build"),
    ).to_csv(args.output / "folders_without_pose_csv.csv", index=False)
    print(Counter(p.status for values in panels_by_day.values() for p in values))


if __name__ == "__main__":
    main()
