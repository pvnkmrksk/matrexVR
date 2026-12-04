#!/usr/bin/env python3
"""Export the archived example flight and population evidence for the Bogong visualisation."""

import argparse
import json
from pathlib import Path

import numpy as np
import pandas as pd

from evidence import POSE_COLUMNS, XYZ, read_ledger, rig_source, wrap_deg, yaw_rotate


PHASES = {"A": "Milky Way only", "B": "Milky Way and swarm", "C": "Swarm only", "D": "Blank"}
PANEL_TREATMENTS = {
    "PerpendicularSwarm_90": (90, 30, "03a10a5913"),
    "PerpendicularSwarm_neg90": (-90, 30, "ae0e3d5bd0"),
    "PerpendicularSwarm_90_noflap": (90, 0, "df5d2b3702"),
    "PerpendicularSwarm_neg90_noflap": (-90, 0, "450fd39ccf"),
}
TRACE_COLUMNS = ["t_s", "right_m", "forward_m", "yaw_deg", "yaw_unwrapped_deg", "flight_detected", "starts_segment"]
WINDOW_COLUMNS = ["start_s", "end_s", "yaw_deg", "R", "flight_fraction"]
GAP_SECONDS = .25


def records(frame):
    """Convert pandas scalar values, dates and missing values to JSON-compatible records."""
    return json.loads(frame.to_json(orient="records", double_precision=12))


def read_table(folder, path, **kwargs):
    return pd.read_csv(folder / path, **kwargs)


def archive_pose(source):
    columns = set(POSE_COLUMNS) - {"skyboxId", "GameObjectRotX", "GameObjectRotZ"}
    data = pd.read_csv(source, usecols=lambda col: col in columns, on_bad_lines="skip", low_memory=False)
    data["stamp"] = pd.to_datetime(data["Current Time"], format="mixed", errors="coerce")
    for col in [*XYZ, "GameObjectRotY", "CurrentStep"]:
        data[col] = pd.to_numeric(data[col], errors="coerce")
    data["flight"] = data["flightDetected"].astype(str).str.strip().str.lower().eq("true")
    return data.dropna(subset=["stamp", *XYZ, "GameObjectRotY"]).sort_values("stamp", kind="stable")


def phase_pose(data, row, reference, units_per_metre):
    start = pd.Timestamp(row.wall_start)
    end = start + pd.Timedelta(seconds=row.duration)
    d = data.loc[data.CurrentStep.eq(row.step) & data.stamp.ge(start) & data.stamp.lt(end)]
    d = d.drop_duplicates("stamp", keep="last")
    if len(d) < 2:
        raise ValueError(f"Insufficient archived frames for {row.name}")
    time = (d.stamp - start).dt.total_seconds().to_numpy()
    position = d[XYZ].to_numpy()
    local = yaw_rotate(position - position[0], -reference) / units_per_metre
    yaw = wrap_deg(d.GameObjectRotY.to_numpy() - reference)
    flight = d.flight.to_numpy()
    elapsed = np.diff(time, append=time[-1])
    weights = np.where(elapsed <= GAP_SECONDS, elapsed, 0)
    return time, local, yaw, flight, weights


def trace(time, local, yaw, flight, first, last, hz):
    """Keep archived observations at a fixed display cadence plus each gap boundary."""
    indices = np.flatnonzero((time >= first) & (time <= last))
    if len(indices) < 2:
        raise ValueError(f"Insufficient archived frames in {first:g}–{last:g} seconds")
    bins = np.floor((time[indices] - first) * hz).astype(int)
    boundaries = np.r_[True, np.diff(time[indices]) > GAP_SECONDS]
    previous_boundary = np.r_[boundaries[1:], True]
    keep = boundaries | previous_boundary | np.r_[True, np.diff(bins) > 0]
    unwrapped = np.rad2deg(np.unwrap(np.deg2rad(yaw[indices])))
    sampled = indices[keep]
    return [
        [round(float(t), 4), round(float(x), 4), round(float(z), 4), round(float(y), 3), round(float(u), 3), bool(f), bool(b)]
        for t, (x, _, z), y, u, f, b in zip(time[sampled], local[sampled], yaw[sampled],
                                             unwrapped[keep], flight[sampled], boundaries[keep])
    ]


def circular_seconds(yaw, weighted_flight):
    weights, edges = np.histogram(yaw, bins=np.arange(-180, 181, 15), weights=weighted_flight)
    total = weighted_flight.sum()
    vector = np.sum(weighted_flight * np.exp(1j * np.deg2rad(yaw))) / total if total else None
    mean = float(wrap_deg(np.rad2deg(np.angle(vector)))) if vector is not None else None
    return {
        "edges_deg": edges.tolist(), "flight_seconds": np.round(weights, 4).tolist(),
        "mean_deg": mean, "R": abs(vector) if vector is not None else None,
    }


def windows(extracted, reference, duration):
    return [
        [int(r.time), min(int(r.time) + 15, round(float(duration), 3)),
         round(float(wrap_deg(r.heading - reference)), 3) if pd.notna(r.heading) else None,
         round(float(r.R), 5) if pd.notna(r.R) else None,
         round(float(r.flight), 5) if pd.notna(r.flight) else None]
        for r in extracted.sort_values("time").itertuples()
    ]


def example(study, report, research, presentation, clip_start, clip_seconds, hz):
    ledger, configs = read_ledger(study)
    selected = ledger.loc[presentation]
    if clip_start + clip_seconds > selected.duration:
        raise ValueError(f"Excerpt exceeds the duration of presentation {presentation}")
    pair_columns = ["B_id", "A_id", "C_id", "D_id", "cycle", "visit", "night", "paired_90", "balanced", "AnimalID", "unit"]
    linked = read_table(research, "cycles/cycle-ledger.csv.gz", usecols=pair_columns)
    hero = linked.loc[linked.B_id.eq(presentation)].iloc[0]
    cycles = linked.loc[linked.unit.eq(hero.unit) & linked.visit.eq(hero.visit)].sort_values("cycle")
    if set(cycles.cycle) != set(range(1, len(cycles) + 1)):
        raise ValueError(f"Incomplete cycle sequence for presentation {presentation}")
    source = rig_source(selected, study / "Raw recordings")
    data = archive_pose(source)
    archive_root = (study / "Raw recordings").resolve()
    settings = configs[selected.configuration_id]["settings"]
    units_per_metre = settings["swarm"]["worldUnitsPerMetre"]
    if not units_per_metre > 0:
        raise ValueError("Invalid scale in the consumed swarm configuration")
    extracted = read_table(research, "cycles/15-second-heading-windows.csv.gz",
                           usecols=["presentation_id", "time", "heading", "R", "flight"])
    source_events = read_table(report, "whole-trial/individual/late-turn-events.csv")
    output = []
    for pair in cycles.itertuples():
        a = ledger.loc[pair.A_id]
        b = ledger.loc[pair.B_id]
        reference = float(b.reference_deg)
        phases = {}
        for phase in PHASES:
            index = getattr(pair, f"{phase}_id")
            if pd.isna(index):
                continue
            row = ledger.loc[int(index)]
            phase_summary = {
                "id": int(index), "step": int(row.step), "label": PHASES[phase],
                "start_local": str(row.wall_start), "duration_s": float(row.duration),
                "config_id": str(row.configuration_id), "flight_fraction": float(row.screen_flight),
                "heading_R": float(row.screen_R),
                "mean_yaw_world_deg": float(row.screen_heading) % 360,
                "mean_yaw_deg": float(wrap_deg(row.screen_heading - reference)),
                "absolute_error_to_swarm_deg": float(abs(wrap_deg(row.screen_heading - b.target_deg))),
                "reference_step": int(row.reference_step) if pd.notna(row.reference_step) else None,
                "swarm_present": phase in {"B", "C"},
                "target_deg": float(wrap_deg(row.target_deg - reference)) if pd.notna(row.target_deg) else None,
                "windows": windows(extracted[extracted.presentation_id.eq(index)], reference, row.duration),
            }
            if phase in {"A", "B"}:
                time, local, yaw, flight, weights = phase_pose(data, row, reference, units_per_metre)
                phase_summary.update(
                    trace=trace(time, local, yaw, flight, 0, row.duration, hz),
                    circular=circular_seconds(yaw, weights * flight),
                    raw_frame_count=len(time),
                    raw_sample_seconds=float(weights.sum()),
                    raw_flight_seconds=float((weights * flight).sum()),
                    raw_log_gap_count=int(np.sum(np.diff(time) > GAP_SECONDS)),
                )
                if pair.B_id == presentation:
                    phase_summary["clip_trace"] = trace(time, local, yaw, flight,
                                                        clip_start, clip_start + clip_seconds, 60)
            phases[phase] = phase_summary
        events = source_events[source_events.presentation_id.eq(pair.B_id)]
        output.append({
            "cycle": int(pair.cycle), "illustrated": bool(pair.B_id == presentation),
            "pair_passed_90s": bool(pair.paired_90), "complete_five_cycle_cohort": bool(pair.balanced),
            "reference_world_deg": reference, "swarm_world_deg": float(b.target_deg),
            "swarm_deg": float(wrap_deg(b.target_deg - reference)),
            "B_minus_A_deg": float(wrap_deg(b.screen_heading - a.screen_heading)),
            "B_toward_swarm_deg": float(abs(wrap_deg(a.screen_heading - b.target_deg))
                                        - abs(wrap_deg(b.screen_heading - b.target_deg))),
            "phases": phases, "matched_late_events": records(events),
        })
    full_events = read_table(report, "whole-trial/qualifying-turns.csv")
    phase_ids = {phase["id"] for cycle in output for phase in cycle["phases"].values()}
    whole_moth = ledger[ledger.filter_animal_id.eq(hero.AnimalID)]
    focus = next(cycle for cycle in output if cycle["illustrated"])
    clip = np.asarray(focus["phases"]["B"]["clip_trace"], dtype=float)
    error = np.abs(wrap_deg(clip[:, 3] - focus["swarm_deg"]))
    steps = np.linalg.norm(np.diff(clip[:, 1:3], axis=0), axis=1)
    distance = steps[clip[1:, 6] == 0].sum()
    resolved_source = source.resolve()
    return {
        "animal_id": str(hero.AnimalID), "night": str(hero.night), "run": str(selected.run),
        "rig": str(selected.rig), "scene": str(selected.scene), "visit": int(hero.visit),
        "archive_pose": str(resolved_source.relative_to(archive_root)) if resolved_source.is_relative_to(archive_root) else source.name,
        "archived_presentations_for_animal": len(whole_moth), "recorded_rig_sessions_for_animal": whole_moth.unit.nunique(),
        "tracking_build": str(data.trackingImplementation.dropna().iloc[0]),
        "presentation_id": presentation, "hero_cycle": int(hero.cycle),
        "clip": {"recording_start_s": clip_start, "recording_seconds": clip_seconds,
                 "playback_speed": .25, "playback_seconds": clip_seconds / .25,
                 "virtual_distance_m": float(distance), "first_observed_s": float(clip[0, 0]),
                 "last_observed_s": float(clip[-1, 0]), "first_error_deg": float(error[0]),
                 "last_error_deg": float(error[-1]), "min_error_deg": float(error.min())},
        "sample_hz": hz, "trace_columns": TRACE_COLUMNS, "window_columns": WINDOW_COLUMNS,
        "angle_convention": "0° is the A-derived reference for each cycle, with positive angles clockwise to the right.",
        "position_convention": "Logged Unity horizontal position, rotated into the cycle reference and translated to each phase’s first frame. Metres are virtual at the consumed config scale. Heading is closed-loop, forward translation is autopiloted.",
        "circular_convention": "Raw recorded yaw during detected flight. Frames are weighted by the next frame interval and gaps over 250 ms are excluded. Window vectors and whole-phase screen summaries come from the archived analysis tables.",
        "path_units_per_metre": float(units_per_metre), "swarm_agents": int(selected.agents),
        "observer_autopilot_speed_m_s": settings["autopilotSpeed"] / units_per_metre,
        "flap_hz": float(selected.flap_hz), "swarm_density_m3": float(selected.density_m3),
        "swarm_speed_setting_m_s": float(selected.agent_speed) / units_per_metre,
        "cycles": output, "qualifying_turns": records(full_events[full_events.presentation_id.isin(phase_ids)]),
        "cycles_closer_to_swarm": sum(c["B_toward_swarm_deg"] > 0 for c in output),
    }


def four_panels(report):
    headings = read_table(report, "four-panel-animal-headings.csv")
    statistics = read_table(report, "four-panel-reproduction.csv")
    groups = []
    for line in records(statistics):
        folder = line["folder"]
        side, flaps, config = PANEL_TREATMENTS[folder]
        members = headings[headings.folder.eq(folder)].drop(columns="folder")
        if line["n"] != len(members):
            raise ValueError(f"Archived cohort count differs from the number of row-level headings: {folder}")
        mean = line["mean_deg"]
        groups.append({**line, "swarm_deg": side, "flap_hz": flaps, "agents": 150,
                       "config_id": config, "ci95_deg": [mean + line["ci_low_offset_deg"], mean + line["ci_high_offset_deg"]],
                       "moths": records(members)})
    return groups


def population(report, research):
    f = report / "flapping-check"
    mw = f / "mw-baseline"
    cycles = research / "cycles"
    history = research / "review/history"
    analysis_tables = {
        "matched_coverage": (mw, "coverage.csv"),
        "flapping_contrasts": (f, "flapping-contrasts.csv"),
        "measured_sky_only_contrasts": (mw, "MW-control-contrasts.csv"),
        "drift_adjusted_projection": (mw, "drift-adjusted-effects.csv"),
        "covariate_adjusted_projection": (mw, "covariate-adjusted-effects.csv"),
        "matched_sky_windows_deg": (mw, "matched-sky-window-contrasts-deg.csv"),
        "strict_MW_R20_projection": (mw, "minimum-MW-R-0.20-sensitivity.csv"),
        "filter_decomposition": (research / "flip", "staged-decomposition.csv"),
        "history_counts": (history, "exposure-history-counts.csv"),
        "history_contrasts": (history, "exposure-history-contrasts.csv"),
        "calendar_contingency": (research / "review/skeptic", "calendar-model-sensitivity.csv"),
        "stellar_controls": (report, "stellar-sensitivity.csv"),
        "stellar_vs_blank_paired": (report, "stellar-sky-vs-blank.csv"),
        "stellar_moths": (report, "stellar-matched-animal-controls.csv"),
        "cycle_coverage": (cycles, "cycle-coverage.csv"),
        "cycle_contrasts": (cycles, "cycle-contrasts.csv"),
        "whole_phase_cycle_contrasts": (cycles, "whole-phase-contrasts.csv"),
        "late_turn_counts": (report / "whole-trial/individual", "moth-counts-and-holding.csv"),
    }
    return {"four_panels": four_panels(report), **{key: records(read_table(*path)) for key, path in analysis_tables.items()}}


def chronology(research):
    archive = research / "archive"
    configs = read_table(archive, "configuration-chronology.csv")
    folders = read_table(archive, "folder-chronology-and-counts.csv")
    milestones = [
        ("Fixed angular", "092523087f"), ("Field trajectory replay", "1b8c70c06b"),
        ("World size, aligned", "c97ccb2f56"), ("Left flap", "ae0e3d5bd0"),
        ("Right flap", "03a10a5913"), ("Left static", "450fd39ccf"),
        ("Reduced-density right flap", "9ac8b43cf2"), ("Right static", "df5d2b3702"),
    ]
    output = []
    for label, config in milestones:
        rows = configs.loc[configs.configuration_id.eq(config) & configs.block.eq("swarm + sky")]
        if len(rows) != 1:
            raise ValueError(f"Missing unique effective chronology for {config}")
        output.append({"label": label, **records(rows)[0]})
    description = json.loads((research / "report-context.json").read_text())["archive"]
    return {
        "summary": description["chronology"], "transfer_verified": description["snapshot"],
        "transfer": json.loads((archive / "transfer-snapshot.json").read_text()),
        "night_definition": "Experiment nights are labelled with the evening date, including subsequent pre-noon records.",
        "configuration_milestones": output,
        "folders": records(folders.drop(columns="source_drive_id")),
        "all_effective_configs": records(configs),
        "magnetic_archive_check": json.loads((archive / "magnetic-evidence-search.json").read_text()),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study", required=True, type=Path, help="Private study root containing Raw recordings and results")
    parser.add_argument("--out", required=True, type=Path, help="Path to the output JSON")
    parser.add_argument("--presentation", required=True, type=int, help="Swarm-plus-sky presentation to illustrate")
    parser.add_argument("--clip-start", type=float, required=True)
    parser.add_argument("--clip-seconds", type=float, required=True)
    parser.add_argument("--sample-hz", type=float, default=2)
    args = parser.parse_args()
    if args.clip_start < 0 or args.clip_seconds <= 0 or args.sample_hz <= 0:
        parser.error("Clip start must be nonnegative and clip length and sample rate must be positive")
    report = args.study / "results/experiment-report"
    research = args.study / "results/research-report"
    packet = {
        "schema_version": 1,
        "example": example(args.study, report, research, args.presentation, args.clip_start, args.clip_seconds, args.sample_hz),
        "population": population(report, research), "chronology": chronology(research),
    }
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(packet, ensure_ascii=False, allow_nan=False, separators=(",", ":")) + "\n")
    print(f"Exported {packet['example']['animal_id']} with {len(packet['example']['cycles'])} cycles to {args.out}")


if __name__ == "__main__":
    main()
