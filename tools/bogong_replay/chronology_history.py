"""Export the verified acquisition timeline and steering endpoints for the trajectory study."""

import argparse
from collections import defaultdict
import csv
from datetime import date, datetime, timedelta
import gzip
import json
from pathlib import Path
import os


SOURCES = {
    "ledger": "experiment-report/presentations.csv.gz",
    "family": "research-report/archive/recording-family-counts.csv",
    "configuration": "research-report/archive/configuration-chronology.csv",
    "time": "experiment-report/whole-trial/time-band-comparisons.csv",
    "late": "experiment-report/whole-trial/individual/moth-counts-and-holding.csv",
    "polar": "experiment-report/four-panel-reproduction.csv",
    "stellar": "experiment-report/stellar-controls.csv",
    "sky_blank": "experiment-report/stellar-sky-vs-blank.csv",
    "contrast": "experiment-report/flapping-check/flapping-contrasts.csv",
    "assay": "research-report/model/assay-calibration.csv",
}


def read_csv(path):
    opener = gzip.open if path.suffix == ".gz" else open
    with opener(path, "rt", newline="") as source:
        return list(csv.DictReader(source))


def number(row, field):
    return float(row[field]) if row[field] else None


def counts(rows):
    stages = ("flight_evaluable", "flew", "flight_pass", "straight", "stable_pair", "changed", "has_known_cue", "toward")
    return dict(presentations=len(rows), rigRecordings=len({row["unit"] for row in rows}),
                sessions=len({row["run"] for row in rows}), nights=len({row["night"] for row in rows}),
                verifiedAnimalIds=len({row["filter_animal_id"] for row in rows if row["filter_animal_id"]}),
                **{stage: len({row["unit"] for row in rows if row[stage] == "True"}) for stage in stages})


def timing(row):
    if not row:
        return None
    estimate = number(row, "effect_deg")
    interval = [number(row, "lo95"), number(row, "hi95")]
    return dict(kind="time_matched_sky", seconds=[int(row["start_s"]), int(row["stop_s"])],
                estimate=estimate, unit="degrees more approach to the target than in matched sky-only windows",
                interval95=interval if interval[0] is not None else None,
                rigRecordings=int(row["paired_rigs"]), presentations=int(row["paired_presentations"]), nights=int(row["nights"]),
                intervalReason=("No evaluable matching for this comparison" if estimate is None else
                                "Fewer than three recording nights" if interval[0] is None else None))


def turn_count(row):
    if not row or not int(row["matched_units"]):
        return None
    interval = [number(row, "lo95"), number(row, "hi95")]
    return dict(kind="any_matched_late_turn", swarm=int(row["swarm_turned"]), sky=int(row["sky_turned"]),
                matchedUnits=int(row["matched_units"]), identifiedMoths=int(row["matched_known_moths"]),
                unlabelledRigRecordings=int(row["matched_unlabelled_units"]), nights=int(row["nights"]),
                identityBasis="Archived animal IDs or resolved same-night metadata IDs, with a rig recording fallback",
                interval95=interval if interval[0] is not None else None,
                unit="difference in the proportion with at least one qualifying late turn")


def polar_result(row):
    mean = float(row["mean_deg"])
    return dict(kind="whole_phase_circular_mean", estimate=mean, unit="degrees from each moth’s Milky Way reference",
                interval95=[mean + float(row["ci_low_offset_deg"]), mean + float(row["ci_high_offset_deg"])],
                intervalMethod="Moth-level circular interval within the panel",
                moths=int(row["n"]), resultant=float(row["R"]),
                referenceReconstruction=dict(mean=float(row["screenshot_mean_deg"]), moths=int(row["screenshot_n"])))


def chronology(study, out):
    results = study / "results"
    paths = {name: results / relative for name, relative in SOURCES.items()}
    table = {name: read_csv(path) for name, path in paths.items()}
    presentations = defaultdict(list)
    for row in table["ledger"]:
        if row["eligible"] == "True":
            presentations[row["configuration_id"]].append(row)
    config = {row["configuration_id"]: row for row in table["configuration"] if row["first_eligible_night"]}
    family = {row["family"]: row["source_configurations"].split(" | ") for row in table["family"]}
    windows = {(row["configuration_id"], int(row["start_s"]), int(row["stop_s"])): row for row in table["time"]}
    events = {row["configuration_id"]: row for row in table["late"]}
    polar_folders = dict(zip(("03a10a5913", "ae0e3d5bd0", "df5d2b3702", "450fd39ccf"),
                             ("PerpendicularSwarm_90", "PerpendicularSwarm_neg90", "PerpendicularSwarm_90_noflap", "PerpendicularSwarm_neg90_noflap")))
    polar = {row["folder"]: row for row in table["polar"]}
    stages = []

    def link(path):
        return Path(os.path.relpath(path, out)).as_posix()

    def stage(key, title, status, ids, summary, conclusion, examples=()):
        if isinstance(ids, str):
            ids = family[ids]
        rows = [row for config_id in ids for row in presentations[config_id]]
        nights = sorted({row["night"] for row in rows})
        item = dict(id=key, title=title, status=status, firstNight=nights[0], lastNight=nights[-1], nights=nights,
                    lastLocalPresentation=max(row["wall_start"] for row in rows), counts=counts(rows),
                    summary=summary, conclusion=conclusion, configurations=[], visuals=[])
        if ids[0] in polar_folders:
            item["referencePanel"] = polar_result(polar[polar_folders[ids[0]]])
        for config_id in ids:
            source = config[config_id]
            crows = presentations[config_id]
            cohort = counts(crows)
            if cohort["rigRecordings"] != int(source["rig_recordings"]) or len(crows) != int(source["plausible_presentations"]):
                raise ValueError(f"Configuration counts disagree for {config_id}.")
            main = timing(windows.get((config_id, 0, 225)))
            bands = [timing(windows[k]) for k in ((config_id, 0, 60), (config_id, 60, 120), (config_id, 60, 225)) if k in windows]
            item["configurations"].append(dict(
                id=config_id, label=source["configuration_label"], phase=source["phase"], block=source["block"],
                firstNight=source["first_eligible_night"], lastNight=source["last_eligible_night"],
                counts=cohort, agents=number(source, "agents"), apparentDiameterDeg=number(source, "angular_size_deg"),
                wingbeatHz=number(source, "flap_hz"), densityPerM3=number(source, "density_m3"),
                targetOffsetDeg=number(source, "swarm_offset_deg"), targetEvidence=source["target_evidence"],
                configEvidence=source["config_evidence"], configNames=source["source_config_paths"],
                matchedSky=main, selectedTimeWindows=bands,
                lateTurns=turn_count(events.get(config_id)),
            ))
        for case, description in examples:
            visual = study / "Flight visualization" / "stills" / f"{case}-led.png"
            if visual.is_file():
                item["visuals"].append(dict(path=link(visual), description=description))
        stages.append(item)
        return item

    stage("apparatus", "Landmarks and gain checks", "apparatus_checks", "Bar/tree and gain trials",
          "Bar and tree scenes checked visual tracking, apparatus operation and gain. Three usable configuration groups are preserved.",
          "These were apparatus and landmark controls. There was no swarm or paired swarmward endpoint to test.")
    early_sky = stage("early-sky", "Projected sky controls", "control", "Sky-only controls before ABCD",
          "The early sky controls established usable heading records under several sky geometries and gains.",
          "In rendered sky geometry 1, the 12 qualifying heading units on three nights were dispersed (R = 0.172, night-rotation p = 0.609). This geometry spans three nights beginning October 7. A larger sky cohort acquired over the season showed repeatable orientation.",
          (("sky-matched", "An example of the later sky-only geometry"),))
    stage("dots64", "64 leftward dots, apparent size held fixed", "inconclusive", ["2d1db39e6f"],
          "A 2° stimulus with a programmed −90° offset tested a visible cross-flow without the sky during the swarm phase.",
          "Matched-window approach was −5.95° on 20 rigs from one night. The late-turn count was 13/19 in each arm. A population interval across nights is unavailable.",
          (("angular-64", "Archive configuration illustration. Individual generators were not logged for this example."),))
    stage("early-blank", "Uniform backgrounds for the dot trials", "control", ["22b9167a23", "ec8e1251c6"],
          "Two early no-swarm baselines are archived for the fixed-angle directional tests.",
          "The blank sets a comparator for spontaneous turns. These baseline blocks had no visible directional target.")
    stage("dots100", "100 fixed-angle dots in three viewing conditions", "inconclusive",
          ["092523087f", "c68761e316", "23d056eb62", "f4cf2d049e"],
          "The 2° dots appeared with the sky at a 0° offset, alone after the same 0° pairing, and alone in a −90° test. An additional swarm-only configuration lacked a resolved animal-relative target.",
          "Aligned dots plus sky gave +7.88° on 27 rigs over two nights, with 14/23 vs 16/23 in the matched late-turn comparison. Aligned dots alone gave +2.59° on 21 rigs over two nights. Both estimates lack night intervals. The 100-dot leftward condition had no evaluable time-matched comparison.",
          (("angular-100", "Archive configuration illustration of aligned dots"), ("angular-100-directional", "Archive configuration illustration of the −90° dots")))
    stage("field-replay", "Recorded field trajectories", "steering_untestable", "Recorded trajectory replay",
          "The Selwyn October 7 trajectory file was replayed with and without a projected sky. Ten of 12 rig recordings showed flight and eight passed the flight screen.",
          "Recorded headings and replay trajectories can be visualized. A matching per-exposure fixed target and sky comparator are unavailable for this steering endpoint, leaving no qualifying matched contrast.",
          (("field-replay-mw", "Opening stimulus reconstructed from archived field tracks"),
           ("recorded-replay", "Example from a recorded population stream")))
    stage("extra-sky", "Further sky-only runs", "control", ["6b6ad77e08", "f73dd422da"],
          "Long runs used the live-sky preset at two programmed phase durations before and during the first aligned blocks.",
          "These configurations add sky-only coverage. They supply no matched social cue treatment of their own.")
    abcd_sky = stage("abcd-sky", "Individual Milky Way references in ABCD", "control", ["83e8a7677c", "9f96f24d01", "e63589f9fa"],
          "Each cycle used the moth’s projected-sky bearing to set a subsequent swarm direction. Early logged phase variants are included here.",
          "Across the season, 70 qualifying heading units under the most common rendered sky geometry concentrated near 119° in apparatus coordinates (R = 0.337, night-rotation p = 0.0035). This cross-archive geometry result includes early sky-only assays. Geographical or uniquely stellar attribution requires controlled cue rotation.",
          (("sky-matched", "Recorded rig pose and archived sky textures in an ABCD control"),))
    stage("aligned", "150 aligned world-size moths", "limited_association", ["c97ccb2f56", "a94b531dfc"],
          "The new world-size moth geometry grows in the image as agents approach. Here the swarm and Milky Way reference were aligned, with 30 Hz flapping.",
          "With the sky, time-matched approach was +4.58° [0.66°, 9.30°] over 225 seconds. The 60–225 second estimate includes zero. Without the sky the estimate was −2.98° [−7.61°, 0.45°]. Alignment by itself cannot distinguish the two directional cues when they agree.",
          (("aligned", "Reconstructed swarm when the programmed direction is aligned"),))
    abcd_blank = stage("abcd-blank", "Blank phases in the four-condition cycles", "control", ["23be352e16"],
          "The blank phase removed the swarm and projected sky texture while retaining the rendered environment.",
          "Among 397 identified paired moths on 23 nights, headings were more repeatable with the sky than with blank (p ≈ 0.000083). The corresponding difference in group vectors was inconclusive (p = 0.474).",
          (("blank", "Example of blank phase lighting and terrain"),))
    stage("left-flap", "150 leftward flapping moths", "limited_association", ["ae0e3d5bd0", "1076973303"],
          "The program placed the swarm −90° from the Milky Way reference to separate the two cue directions.",
          "The whole-phase group bearing was −8.90° (111 moths). In 127 matched rigs on seven nights, approach over 0–225 seconds averaged +0.48° [−2.19°, 3.34°]. The 60–120 second interval showed a transient +4.35° [0.57°, 7.57°].",
          (("flap-left", "Recorded rig and reconstructed flapping swarm"),))
    stage("right-flap", "150 rightward flapping moths", "limited_association", ["03a10a5913", "c831c5cf10"],
          "The same world-size stimulus and flapping frequency were tested +90° from the Milky Way reference.",
          "The whole-phase group bearing was +28.78° (66 moths). The first minute approached the swarm +4.95° [1.72°, 7.76°] beyond matched sky. The 0–225 second estimate was −1.32° [−5.37°, 2.28°]. Matched late turns occurred in 47/62 moths with the swarm and 46/62 in sky controls.",
          (("flap-right", "Recorded rig and reconstructed flapping swarm"),))
    stage("left-static", "150 leftward moths with static wings", "control", ["450fd39ccf", "d9faa308e4"],
          "The −90° scene kept the moving agents and set the wingbeat frequency to 0 Hz.",
          "The whole-phase mean was +1.63° (72 moths). Matched-window approach was +1.51° [0.40°, 2.59°] over 225 seconds in 69 rigs. A near-zero group mean can coexist with a small time-window effect.",
          (("static-left", "Recorded rig and reconstructed moving agents with fixed wing angles"),))
    reduced = stage("right-reduced", "75 rightward flapping moths", "inconclusive", ["9ac8b43cf2", "31b80bbede"],
          "The same 4 m cube held half as many flapping moths, at +90°. The first two nights were November 13–14. The protocol resumed on November 18 after the final right-static runs.",
          "With sky, matched-window approach was +2.65° [−6.13°, 18.34°] in 43 rigs on three nights. Late turns occurred in 26/41 matched units with the swarm and 28/41 in sky controls. The 75/150 flapping density contrast is confounded by their disjoint nights.",
          (("reduced", "Recorded rig and reduced-density stimulus"),))
    static = stage("right-static", "150 rightward moths with static wings", "control", ["df5d2b3702", "f59b183bb3"],
          "The +90° scene kept 150 moving moths and set the wingbeat frequency to 0 Hz. Some November 18 recordings were altered, so the exact polar comparison uses verified identities and phases.",
          "The whole-phase mean was −4.05° (55 moths). The 0–225 second matched estimate was +1.05° [−3.49°, 3.77°] in 56 rigs on four nights. This recording block provides a same-density wing control on different nights from 150 flapping.",
          (("static-right", "Recorded rig and reconstructed moving agents with fixed wing angles"),))
    stellar = {row["scope"]: row for row in table["stellar"]}
    early_sky["stellarControl"] = stellar["Rendered sky geometry 1"]
    abcd_sky["crossArchiveStellarControl"] = stellar["Rendered sky geometry 2"]
    abcd_blank["pairedSkyBlank"] = next(row for row in table["sky_blank"] if float(row["heading_R_min"]) == 0)
    same_last_night = reduced["lastNight"] == static["lastNight"]
    if not same_last_night or not reduced["lastLocalPresentation"] > static["lastLocalPresentation"]:
        raise ValueError("The claimed final recording order differs from the ledger.")
    last_night = reduced["lastNight"]
    final_static = [row for key in ("df5d2b3702", "f59b183bb3") for row in presentations[key] if row["night"] == last_night]
    final_reduced = [row for key in ("9ac8b43cf2", "31b80bbede") for row in presentations[key] if row["night"] == last_night]
    end_static = max(datetime.fromisoformat(row["wall_start"]) + timedelta(seconds=float(row["duration"])) for row in final_static)
    first_reduced = min(datetime.fromisoformat(row["wall_start"]) for row in final_reduced)
    if end_static >= first_reduced:
        raise ValueError("The final-night static and reduced-density windows overlap in the ledger.")
    assigned = {case["id"] for item in stages for case in item["configurations"]}
    if assigned != set(config):
        raise ValueError(f"Timeline configuration coverage differs. Unassigned: {sorted(set(config) - assigned)}")
    contrast = next(row for row in table["contrast"] if row["comparison"] == "Both sides, equally weighted" and float(row["min_straightness"]) == 0)
    return dict(dateBasis="Local acquisition night assigned by a noon boundary. Date spans may contain gaps.",
                countBasis="Rig recordings are unique run × scene × rig units. Repeated presentations and rigs are distinct from verified animal IDs. Flight and heading thresholds count each rig once if at least one eligible block passes. Flight pass uses the audit's ≥90% gate and straight means circular resultant R ≥ 0.50 after passing flight.",
                intervalBasis="Matched-sky intervals resample recording nights. Whole-phase circular intervals describe headings within a condition and use a different denominator from matched-sky estimates.",
                linkBasis="Source and visual paths are relative to chronology.json.",
                finalNight=dict(acquisitionNight=last_night, finalStaticSwarmEndLocal=end_static.isoformat(),
                                firstResumedReducedSwarmStartLocal=first_reduced.isoformat()),
                items=sorted(stages, key=lambda s: s["firstNight"]),
                designLimit="The fixed-angle to world-size comparison changed several features together, including size behavior, wing geometry and timing. The archive provides no factorial test of looming alone.",
                interpretation=dict(status="limited_association", equalSideWholePhaseDegrees=number(contrast, "mean_angle_delta_deg"),
                    interval95=[number(contrast, "angle_lo95_deg"), number(contrast, "angle_hi95_deg")],
                    sharedNights=int(contrast["shared_nights"]), matchedEndpoints=table["assay"],
                    conclusion="The strongest result is a flap-associated shift in average orientation at matched density. Near-zero matched steering and baseline-screen sensitivity limit a causal interpretation. This archive supports neither sustained 90° following nor a general conclusion that every earlier treatment failed."),
                sources={name: link(path) for name, path in paths.items()})


def plot(archive, output):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.dates as mdates
    import matplotlib.pyplot as plt

    items = archive["items"]
    plt.rcParams.update({"font.family": "DejaVu Sans", "font.size": 10, "axes.spines.top": False, "axes.spines.right": False})
    colors = dict(apparatus_checks="#666b78", control="#506686", steering_untestable="#7d6873",
                  inconclusive="#987144", limited_association="#17746c")
    fig, axis = plt.subplots(figsize=(11.0, 7.15))
    for y, item in enumerate(items):
        days = [date.fromisoformat(day) for day in item["nights"]]
        color = colors[item["status"]]
        axis.plot([days[0], days[-1]], [y, y], color=color, alpha=.30, lw=2, zorder=1)
        axis.scatter(days, [y] * len(days), color=color, s=22, zorder=2)
    axis.set_yticks(range(len(items)), [item["title"] for item in items])
    axis.invert_yaxis()
    axis.xaxis.set_major_locator(mdates.WeekdayLocator(byweekday=mdates.TH, interval=1))
    axis.xaxis.set_major_formatter(mdates.DateFormatter("%d %b"))
    axis.grid(axis="x", color="#e4e6eb", zorder=0)
    axis.tick_params(axis="both", length=0, pad=8)
    axis.spines["left"].set_visible(False)
    axis.spines["bottom"].set_color("#afb3bb")
    fig.text(.05, .96, "How the Bogong experiments changed over the season", fontsize=18, fontweight="bold")
    fig.text(.05, .921, "Each point marks an eligible acquisition night in 2026", fontsize=11, color="#525967")
    fig.text(.05, .037, "The 75-agent protocol resumed on the last night, after the final 150-agent static-wing exposures.", fontsize=9, color="#525967")
    fig.subplots_adjust(left=.44, right=.97, top=.88, bottom=.105)
    fig.savefig(output / "chronology-timeline.png", dpi=200, facecolor="white")
    plt.close(fig)

    selected = [(s["title"], c["block"], c["matchedSky"]) for s in items for c in s["configurations"]
                if c["matchedSky"] and c["matchedSky"]["estimate"] is not None and c["block"] == "swarm + sky"]
    fig, axis = plt.subplots(figsize=(11, 4.7))
    axis.axvline(0, color="#a6adb9", lw=1)
    for y, (_, _, row) in enumerate(selected):
        if row["interval95"]:
            axis.hlines(y, *row["interval95"], color="#17746c", lw=2)
        axis.scatter([row["estimate"]], [y], s=43, facecolor="#17746c" if row["interval95"] else "white",
                     edgecolor="#17746c", zorder=3)
        axis.text(1.015, y, f"{row['rigRecordings']} rigs · {row['nights']} nights", ha="left", va="center",
                  transform=axis.get_yaxis_transform(), color="#525967", fontsize=9)
    axis.set_yticks(range(len(selected)), [title for title, _, _ in selected])
    axis.invert_yaxis()
    axis.set_xlabel("Additional approach to the programmed direction versus matched sky (°)")
    axis.set_ylim(len(selected) - .55, -.45)
    axis.tick_params(axis="y", length=0, pad=8)
    axis.spines["left"].set_visible(False)
    axis.grid(axis="x", color="#edf0f3")
    fig.text(.045, .95, "Approach over 225 seconds of swarm exposure", fontsize=17, fontweight="bold")
    fig.text(.045, .894, "Swarm with sky · positive angles point toward the programmed swarm direction", fontsize=10, color="#525967")
    fig.text(.045, .04, "Intervals resample acquisition nights. Open points indicate fewer than three nights. Recorded trajectory replay had no matched endpoint.", fontsize=9, color="#525967")
    fig.subplots_adjust(left=.40, right=.83, top=.83, bottom=.19)
    fig.savefig(output / "chronology-matched-effects.png", dpi=200, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study", required=True, type=Path)
    parser.add_argument("--out", type=Path)
    parser.add_argument("--plots", action="store_true", help="Render static figures with Matplotlib.")
    args = parser.parse_args()
    study = args.study.resolve()
    output = (args.out or study / "Flight visualization" / "trajectory-study" / "assets").resolve()
    output.mkdir(parents=True, exist_ok=True)
    data = chronology(study, output)
    if args.plots:
        plot(data, output)
        data["figures"] = ["chronology-timeline.png", "chronology-matched-effects.png"]
    path = output / "chronology.json"
    temporary = path.with_suffix(".json.tmp")
    temporary.write_text(json.dumps(data, ensure_ascii=False, indent=2, allow_nan=False) + "\n")
    temporary.replace(path)
    print(f"{len(data['items'])} chronological items in {path}")


if __name__ == "__main__":
    main()
