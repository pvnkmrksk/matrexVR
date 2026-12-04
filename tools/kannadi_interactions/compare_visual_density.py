"""Count reconstructed Kannadi copies and recorded Swarm agents around matched focal views."""

import argparse
import base64
import json
from pathlib import Path
import re
import zlib

import matplotlib

matplotlib.use("Agg")

import matplotlib.pyplot as plt
import numpy as np

from analyze import minimum_image
from avatar_encounters import arena_boundary, geometry_at_seconds, prepare_seconds, write_csv
from compare_stages import COLORS, complete_trials
from peer_responses import recorded_poses, read_catalog
from virtual_kannadi_traces import plot_swarm, style


METRICS = (("bodies", "All bodies"), ("moving", "Moving bodies"), ("moving_sources", "Distinct moving tracks"))
SPEED = 1.0


def swarm_poses(path, mapping, block, seconds, hz):
    agents = block["generated"]
    positions = np.full((seconds, len(block["rigs"]), agents, 2), np.nan)
    channels = mapping.get(block["key"], {})
    for column, rig in enumerate(block["rigs"]):
        chunk = channels.get(f"VR{rig}") or channels.get("Shared")
        if not chunk:
            continue
        packed = re.search(r'="([^"]+)";', (path / "recording-data" / f"{chunk}.js").read_text())[1]
        for tick, points in json.loads(zlib.decompress(base64.b64decode(packed))):
            second, remainder = divmod(tick, hz)
            if not remainder and second < seconds and len(points) == 2 * agents:
                positions[second, column] = np.reshape(points, (agents, 2))
    return positions


def velocities(positions, bounds, times):
    return minimum_image(np.diff(positions, axis=0), bounds) / np.diff(times, axis=0)[..., None]


def counts(relative, yaw, speed, radius, half_angle):
    distance = np.linalg.norm(relative, axis=-1)
    # Rig yaw is clockwise from +Z. Each source axis can contain several copies.
    heading = yaw[..., None, None]
    ahead = relative[..., 0] * np.sin(heading) + relative[..., 1] * np.cos(heading)
    close = distance <= radius
    if half_angle < 180:
        close &= ahead >= distance * np.cos(np.deg2rad(half_angle))
    moving = close & (speed[..., None] >= SPEED)
    return (close.sum(axis=(-1, -2)), moving.sum(axis=(-1, -2)), moving.any(axis=-1).sum(axis=-1))


def measure_pair(directory, swarm_directory, mapping, swarm, kannadi, hz, radii, front, walking_only):
    raw_swarm, raw_kannadi = [recorded_poses(directory, block) for block in (swarm, kannadi)]
    samples = [prepare_seconds(raw, block, block, hz) for raw, block in ((raw_swarm, swarm), (raw_kannadi, kannadi))]
    s, k = samples
    seconds = min(len(s["pos"]), len(k["pos"]))
    sl = slice(0, seconds - 1)
    k_fresh = k["continuous"][sl] & np.isfinite(k["yaw"][sl])
    support = s["continuous"][sl] & k_fresh.all(axis=1, keepdims=True) & np.isfinite(s["yaw"][sl])

    # Actual visual positions are rendered positions. Only the displacement
    # used for world speed unwraps the seam when the rendered arena is hard-wrapped.
    k_raw = raw_kannadi[:seconds * hz:hz]
    s_raw = raw_swarm[:seconds * hz:hz]
    k_vel = velocities(k["pos"][:seconds], arena_boundary(kannadi), k_raw[..., 3])
    k_speed = np.linalg.norm(k_vel, axis=-1)
    k_at = {name: k[name][sl] for name in ("pos", "yaw")}
    k_relative, gaps = geometry_at_seconds(k_at, kannadi, k_fresh)
    k_relative[~np.isfinite(gaps)] = np.nan

    positions = swarm_poses(swarm_directory, mapping, swarm, seconds, hz)
    s_relative = positions[sl] - s["pos"][sl, :, None]
    bounds = (swarm.get("swarmPreview") or {}).get("boundary")
    s_vel = minimum_image(np.diff(positions, axis=0), None if bounds is None else np.array(bounds))
    s_speed = np.linalg.norm(s_vel, axis=-1)  # The swarm chunks use fixed one-second slots.
    support &= np.isfinite(s_speed).all(axis=-1)
    if walking_only:
        s_vel_focal = velocities(s["pos"][:seconds], arena_boundary(swarm), s_raw[..., 3])
        support &= (np.linalg.norm(s_vel_focal, axis=-1) >= SPEED) & (k_speed >= SPEED)
    supported = int(support.sum())
    if not supported:
        return []

    rows = []
    for angle in (front, 180):
        for radius in radii:
            for name, relative, heading, speed in (
                ("Swarm", s_relative[..., None, :], s["yaw"][sl], s_speed),
                ("Kannadi", k_relative, k["yaw"][sl], np.broadcast_to(k_speed[:, None, :], k_relative.shape[:3])),
            ):
                values = counts(relative, np.deg2rad(heading), speed, radius, angle)
                rows.append(dict(run=swarm["run"], trial=swarm["trial"], condition=name, radius_cm=radius,
                                 half_angle_deg=angle, focal_seconds=supported,
                                 **{key: float(value[support].mean()) for (key, _), value in zip(METRICS, values)}))
    return rows


def paired_values(rows, key, radius, angle):
    selected = [r for r in rows if r["radius_cm"] == radius and r["half_angle_deg"] == angle]
    return np.asarray([[row[key] for row in selected if row["condition"] == condition] for condition in ("Swarm", "Kannadi")])


def plot(path, rows, radius, front, walking_only):
    fig, axes = plt.subplots(1, 3, figsize=(11.8, 4.8), dpi=165)
    fig.subplots_adjust(left=.075, right=.98, top=.72, bottom=.225, wspace=.32)
    trials = len({(r["run"], r["trial"]) for r in rows})
    runs = len({r["run"] for r in rows})
    fig.text(.075, .931, "How many locust bodies are in front?", fontsize=18, fontweight="bold", color="#182c3d")
    moments = "matched focal walking seconds" if walking_only else "all matched focal seconds"
    fig.text(.075, .866, f"Within {radius:g} cm and ±{front:g}° of body heading · {trials} paired trials across {runs} runs · {moments}",
             fontsize=9.5, color="#466071")
    for ax, (key, title) in zip(axes, METRICS):
        groups = paired_values(rows, key, radius, front)
        ax.set_title(title, loc="left", fontsize=11, fontweight="bold", color="#182c3d")
        ax.set_xticks([0, 1], ["Swarm", "Kannadi"])
        ax.set_xlim(-.55, 1.55)
        ax.set_ylim(0, max(1, groups.max() * 1.13))
        ax.set_ylabel("Mean count per focal second", color="#466071", fontsize=9)
        style(ax)
        fig.canvas.draw()
        for i, (group, color) in enumerate(zip(groups, COLORS[1:])):
            ax.annotate(f"{np.median(group):.1f}", (i, np.median(group)), xytext=(34, 0), textcoords="offset points",
                        ha="left", va="center", fontsize=9, color=color, fontweight="bold")
            plot_swarm(ax, i, group, color, width=.63, clearance=4, max_steps=25, size=10)
    fig.text(.075, .081, "Each dot is a paired trial. Swarm comes from each focal’s recorded agent positions. Kannadi uses its wrapped peer copies.",
             color="#466071", fontsize=8.8)
    fig.text(.075, .041, "Moving means at least 1 cm/s in world coordinates. Multiple copies of the same peer are one track.",
             color="#466071", fontsize=8.8)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--swarm-stage", type=Path, required=True, help="Output directory from portable_swarm.py.")
    parser.add_argument("--run", action="append", required=True, help="Run ID. Repeat to pool complete runs.")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--radius", type=float, default=20, help="Plotted radius in cm. CSV also includes 10, 20 and 30 cm.")
    parser.add_argument("--front-angle", type=float, default=60, help="Half-angle in degrees of the forward sector.")
    parser.add_argument("--focal-walking-only", action="store_true", help="Require the matched focal to be walking in both scenes.")
    args = parser.parse_args()
    if not np.isfinite(args.radius) or args.radius <= 0 or not 0 < args.front_angle < 180:
        parser.error("Use a positive radius and a forward half-angle between 0 and 180 degrees.")
    catalog = read_catalog(args.catalog)
    rows = []
    for run in dict.fromkeys(args.run):
        _, trials = complete_trials(catalog, run)
        mapping = json.loads((args.swarm_stage / f"{run}.json").read_text())
        first = len(rows)
        for _, swarm, kannadi in trials:
            rows.extend(measure_pair(args.catalog.parent, args.swarm_stage, mapping, swarm, kannadi, catalog["hz"],
                                     sorted({10., 20., 30., args.radius}), args.front_angle, args.focal_walking_only))
        measured = len({row["trial"] for row in rows[first:]})
        print(f"{run}: {measured} of {len(trials)} trials with matched views", flush=True)
    if not rows:
        parser.error("No matched focal seconds with recorded Swarm frames and Kannadi tracking.")
    args.output.mkdir(parents=True, exist_ok=True)
    write_csv(args.output / "visual-density-trials.csv", rows)
    plot(args.output / "visual-density.png", rows, args.radius, args.front_angle, args.focal_walking_only)


if __name__ == "__main__":
    main()
