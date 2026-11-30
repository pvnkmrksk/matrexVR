#!/usr/bin/env python3
"""Check moving ant-height eye trajectories in the packaged macOS player."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import csv
import math
from pathlib import Path
import struct

import numpy as np

from test_forest_floor_player import (
    EXPERIMENTS, LAYOUTS, launch_experiment, lines, load, packaged_rows, require, save, verify_cues,
)

EYE_CM = 1.7
RUN_SECONDS = 19
SPEED_CM_S = 12
BEACON_XZ = np.array([100., 220.])


def upper_ground(path, xz, forward, sideways):
    """Interpolate the highest Blender triangle at each recorded horizontal position."""
    with path.open("rb") as f:
        magic, vertices, indices = struct.unpack("<4sII", f.read(12))
        require(magic == b"FF01" and indices % 3 == 0, f"Unexpected mesh header in {path}")
        xyz = np.fromfile(f, dtype="<f4", count=vertices * 8).reshape(-1, 8)[:, :3]
        triangles = np.fromfile(f, dtype="<u4").reshape(-1, 3)
        require(triangles.size == indices, f"Unexpected mesh length in {path}")
    along = xyz[:, (0, 2)] @ forward
    across = xyz[:, (0, 2)] @ sideways
    point_along = xz @ forward
    point_across = xz @ sideways
    # Search only triangles intersecting the route corridor. Keep overlapping
    # faces so a vertical ray can choose the top surface even at overhangs.
    across_tri = across[triangles]
    mask = (across_tri.min(axis=1) <= point_across.max() + .01) & (
        across_tri.max(axis=1) >= point_across.min() - .01)
    tri = triangles[mask]
    a, b, c = np.stack((along[tri], across[tri]), axis=2).transpose(1, 0, 2)
    lo = np.minimum(np.minimum(a, b), c) - .01
    hi = np.maximum(np.maximum(a, b), c) + .01
    ab, ac = b - a, c - a
    determinant = ab[:, 0] * ac[:, 1] - ab[:, 1] * ac[:, 0]
    heights = xyz[tri, 1]
    result = np.empty(len(xz))
    for j, point in enumerate(zip(point_along, point_across)):
        candidates = np.all((lo <= point) & (hi >= point), axis=1) & (abs(determinant) > 1e-10)
        delta = np.asarray(point) - a[candidates]
        dy, dx = ab[candidates], ac[candidates]
        u = (delta[:, 0] * dx[:, 1] - delta[:, 1] * dx[:, 0]) / determinant[candidates]
        v = (dy[:, 0] * delta[:, 1] - dy[:, 1] * delta[:, 0]) / determinant[candidates]
        barycentric = np.column_stack((1 - u - v, u, v))
        valid = (barycentric >= -1e-5).all(axis=1)
        require(valid.any(), f"No Blender surface at X/Z {xz[j]} in {path.name}")
        result[j] = (heights[candidates][valid] * barycentric[valid]).sum(axis=1).max()
    return result


def read_trajectory(run, entry):
    rows = []
    for path in run.glob("*VR1_*.csv"):
        with path.open(encoding="utf-8-sig", newline="") as file:
            for row in csv.DictReader(file):
                if row["presentationId"] == entry["id"]:
                    rows.append([float(row[key]) for key in
                                 ("monotonicTime", "GameObjectPosX", "GameObjectPosY", "GameObjectPosZ")])
    result = np.asarray(rows)
    require(len(result) > 100 and np.isfinite(result).all(), "Missing or non-finite trajectory")
    require((np.diff(result[:, 0]) > 0).all(), "Non-monotonic timestamps")
    result[:, 0] -= result[0, 0]
    return result


def walk(app, assets, output, identity, export, condition, slug, title, direction):
    goal = BEACON_XZ * np.array([-1 if direction == "Left" else 1, 1])
    forward = goal / np.linalg.norm(goal)
    sideways = np.array([forward[1], -forward[0]])
    heading = math.degrees(math.atan2(*goal))
    sequence, documents = packaged_rows(assets, slug, title, condition)
    for doc in documents:
        doc["initialRotation"]["y"] = heading
        doc.update(autopilotEnabled=True, autopilotSpeed=SPEED_CM_S)
    path = output / direction.lower() / slug
    run, creating, _ = launch_experiment(app, assets, path, identity, sequence, documents,
                                         RUN_SECONDS, use_private_rows=True)
    manifest = load(run / "recording_manifest.json")["lifecycle"]
    require(manifest["status"] == "finalized" and manifest["writersDrained"], f"Unsealed recording {run}")
    require(load(run / "config_manifest.json")["complete"], f"Incomplete archive {run}")
    entries = lines(run / "presentations.jsonl")
    require([entry["authoredRow"] for entry in entries] == list(range(4)), f"Unexpected sequence order {run}")
    states = lines(run / "rugosity_states.jsonl")
    records = []
    for (code, layout, scene), doc, entry in zip(LAYOUTS, documents, entries):
        require(entry["scene"] == scene and entry["config"] == doc, f"Unexpected private trial input {scene}")
        applied = [state for state in states if state["scene"] == scene]
        require(applied and verify_cues(applied[-1]["settings"], condition, layout, slug),
                f"{scene}: real trail did not apply packaged roles")
        trajectory = read_trajectory(run, entry)
        t, x, eye, z = trajectory.T
        xz = trajectory[:, (1, 3)]
        progress = xz @ forward
        lateral = np.abs(xz @ sideways).max()
        require(lateral <= .15 and progress[0] < 2 and (np.diff(progress) >= -.001).all()
                and 210 <= progress[-1] <= 238 and 17.5 <= t[-1] <= 20,
                f"{direction}/{slug}/{code}: unexpected walk, {progress[0]:.2f}–{progress[-1]:.2f} cm, "
                f"cross-track {lateral:.3f} cm over {t[-1]:.1f} s")
        ground = np.zeros_like(eye) if condition == 2 else upper_ground(export / f"{layout}.mesh", xz, forward, sideways)
        expected = ground + EYE_CM
        error = abs(eye - expected).max()
        require(error <= .01, f"{direction}/{slug}/{code}: elevation error {error:.5f} cm")
        table = path / f"{code}-trajectory.csv"
        np.savetxt(table, np.column_stack((t, x, z, eye, expected)), delimiter=",", fmt="%.9f",
                   header="elapsed_s,x_cm,z_cm,recorded_eye_cm,expected_eye_cm", comments="")
        records.append(dict(direction=direction, experiment=slug, layout=code, frames=len(t),
                            elapsedSeconds=t[-1], travelCm=progress[-1], maxCrossTrackCm=lateral,
                            maxEyeErrorCm=error, minEyeCm=eye.min(), maxEyeCm=eye.max(),
                            trajectory=str(table.relative_to(output)), buildGuid=creating["buildGuid"]))
    print(f"{direction} · {title} · all four layouts passed", flush=True)
    return records


def plot_trajectories(output, records, plane_heights):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.lines import Line2D

    figure, axes = plt.subplots(4, 2, figsize=(11, 9.7), sharex=True, sharey=True)
    figure.subplots_adjust(top=.80, bottom=.075, left=.115, right=.97, hspace=.29, wspace=.13)
    for index, (code, layout, _) in enumerate(LAYOUTS):
        for col, direction in enumerate(("Left", "Right")):
            ax = axes[index, col]
            panel = [r for r in records if r["layout"] == code and r["direction"] == direction]
            ax.axhline(plane_heights[layout], color="#9080ac", ls=(0, (1, 3)), lw=1.5)
            for record in panel:
                t, _, _, eye, expected = np.loadtxt(output / record["trajectory"],
                                                    delimiter=",", skiprows=1).T
                mode = record["experiment"]
                if mode == EXPERIMENTS[0][0]:
                    ax.plot(t, expected, color="#a2b7ba", lw=3, zorder=2)
                    ax.plot(t, eye, color="#116f65", lw=1.3, zorder=3)
                elif mode == EXPERIMENTS[1][0]:
                    ax.plot(t, eye, color="#76888e", lw=.9, zorder=1)
                else:
                    # Stagger the symbols so both traces can be seen where they coincide.
                    marker, offset, color = ("o", 13, "#a85c21") if mode == EXPERIMENTS[2][0] else ("s", 38, "#633d80")
                    ax.plot(t[offset::55], eye[offset::55], ls="none", marker=marker, ms=3.0,
                            color=color, markeredgecolor="white", markeredgewidth=.4, zorder=4)
            ax.text(.02, .87, code, transform=ax.transAxes, fontsize=11, weight="bold", color="#163a3e")
            ax.spines[["top", "right"]].set_visible(False)
            ax.grid(axis="y", color="#dce8e7")
            if index == 0:
                ax.set_title(f"Toward {direction.lower()} beacon", loc="left", fontsize=13, weight="semibold")
    handles = [
        Line2D([], [], lw=3, color="#a2b7ba", label="Blender height + 1.7 cm"),
        Line2D([], [], lw=1.3, color="#116f65", label="Terrain-following walk"),
        Line2D([], [], lw=.9, color="#76888e", label="Flat level walk"),
        Line2D([], [], ls="none", marker="o", color="#a85c21", label="Level gaze over terrain"),
        Line2D([], [], ls="none", marker="s", color="#633d80", label="Terrain-following over flat ground"),
        Line2D([], [], lw=1.5, ls=(0, (1, 3)), color="#9080ac", label="Visible plane in fourth experiment"),
    ]
    figure.text(.068, .96, "Eye elevation on straight walks toward the forest beacons",
                fontsize=19, weight="bold", color="#163a3e")
    worst = max(r["maxEyeErrorCm"] for r in records)
    figure.text(.068, .921, f"Recorded macOS player · 32 walks · largest absolute elevation error {worst:.4f} cm",
                fontsize=11, color="#415c60")
    figure.legend(handles=handles, loc="upper left", bbox_to_anchor=(.058, .90), ncol=3, frameon=False, fontsize=9.6)
    figure.supxlabel("Time from first recorded frame (s)", fontsize=11)
    figure.supylabel("Eye and plane elevation relative to runway (cm)", x=.044, fontsize=11)
    figure.savefig(output / "eye-trajectories.png", dpi=180)
    plt.close(figure)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True)
    parser.add_argument("--blender-export", type=Path, required=True)
    parser.add_argument("--geometry-report", type=Path, required=True,
                        help="TerrainTreatmentValidation results.json with per-layout visible plane elevations")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--revision", required=True, help="Full source SHA of the clean player")
    args = parser.parse_args()
    app, output = args.app.resolve(), args.output.resolve()
    assets = app / "Contents/Resources/Data/StreamingAssets"
    identity = load(assets / "player_build_info.json")
    require(identity["sourceRevision"] == args.revision and identity["sourceTreeDirty"] is False,
            "The player must match the clean requested revision")
    footprint = load(args.geometry_report)["footprint"]
    planes = {item["layout"]: item["planeCm"] for item in footprint}
    require(set(planes) == {layout for _, layout, _ in LAYOUTS}, "Missing baked plane heights")
    output.mkdir(parents=True, exist_ok=False)
    records = []
    try:
        # Keep at most two standalone players open and isolate their profiles and archives.
        with ThreadPoolExecutor(max_workers=2) as pool:
            for condition, (slug, title) in enumerate(EXPERIMENTS, 1):
                jobs = [pool.submit(walk, app, assets, output, identity, args.blender_export,
                                    condition, slug, title, direction) for direction in ("Left", "Right")]
                for job in jobs:
                    records.extend(job.result())
        plot_trajectories(output, records, planes)
    finally:
        save(output / "results.json", dict(sourceRevision=args.revision, unity=identity["unityVersion"],
                                           walks=records, passed=len(records) == 32))


if __name__ == "__main__":
    main()
