"""Summarize and animate matched positions for the chronology population sequence."""

import json
from math import ceil, floor
import shutil
import subprocess

import numpy as np
import pandas as pd
from PIL import Image, ImageDraw, ImageFont

from chronology_population import CASE, COHORTS, HERO, MAX_GAP, SECONDS, GRID
from evidence import wrap_deg


SIZE = (1280, 720)
INK, IVORY = "#10131a", "#f5f0e7"
SOFT, GRID_COLOR, RULE = "#b6bccb", "#2a3343", "#384051"
SKY, SWARM, STATIC = "#adbfff", "#f6b56f", "#a0c9bf"
DARK_SKY, DARK_B = "#3b4c6c", "#624933"
FPS = 24
MOVIE_SECONDS = 34


def align(room, heading):
    """Orient logged east/forward axes to archived A mean while preserving handedness."""
    theta = np.deg2rad(heading)[..., None, None]
    x, z = np.moveaxis(room, -1, 0)
    cos, sin = np.cos(theta), np.sin(theta)
    return np.stack((cos*x - sin*z, sin*x + cos*z), axis=-1)


def sample_examples(included, rng):
    """Select up to eight distinct examples per cohort for the first two panels."""
    picks = []
    for cohort in COHORTS:
        group = included.loc[included.cohort.eq(cohort)]
        forced = group[group.B_id.eq(HERO)]
        ids = set(forced.AnimalID)
        picks.extend(forced.index)
        by_night = [list(rng.permutation(subset.index)) for _, subset in group.groupby("night", sort=True)]
        while any(by_night) and len(ids) < 8:
            for queue in by_night:
                while queue:
                    idx = queue.pop()
                    animal = included.loc[idx, "AnimalID"]
                    if animal not in ids:
                        ids.add(animal)
                        picks.append(idx)
                        break
                if len(ids) >= 8:
                    break
    return picks


def percentile(values):
    return [float(v) for v in np.percentile(values, [2.5, 97.5])]


def draw_nights(group, diff, rng, draws=12000):
    a = pd.crosstab(group.AnimalID, group.night)
    b = group.assign(gain=diff).pivot_table(index="AnimalID", columns="night", values="gain", aggfunc="sum", fill_value=0)
    counts = rng.multinomial(a.shape[1], np.repeat(1/a.shape[1], a.shape[1]), size=draws)
    n = counts @ a.to_numpy().T
    total = counts @ b.reindex(index=a.index, columns=a.columns, fill_value=0).to_numpy().T
    mean = np.divide(total, n, out=np.zeros_like(total, dtype=float), where=n>0)
    return mean.sum(axis=1) / (n>0).sum(axis=1)


def signed_bearing(vector):
    return float(np.degrees(np.arctan2(vector[0], vector[1])))


def summarize(report, included, aligned, rng, target_rng):
    groups, intervals, target_intervals, moth_endpoints = [], [], [], []
    for cohort in COHORTS:
        rows = included[included.cohort.eq(cohort)]
        candidates = report[report.cohort.eq(cohort)]
        choices = rows.index.to_numpy()
        by_animal = [aligned[ids].mean(axis=0) for ids in rows.groupby("AnimalID").groups.values()]
        mean = np.mean(by_animal, axis=0)
        direction = int(rows.relative_offset_deg.iloc[0] / 90)
        displacement_difference = aligned[choices, 1, -1] - aligned[choices, 0, -1]
        difference = direction * displacement_difference[:, 0]
        bootstrap = draw_nights(rows, difference, rng)
        intervals.append(bootstrap)
        all_targets = wrap_deg(rows.target_deg.to_numpy() - rows.A_screen_heading.to_numpy())
        target_offset = wrap_deg(all_targets - direction * 90)
        theta = np.deg2rad(all_targets)
        measured_targets = np.column_stack((np.sin(theta), np.cos(theta)))
        actual_difference = np.sum(displacement_difference * measured_targets, axis=1)
        actual_bootstrap = draw_nights(rows, actual_difference, target_rng)
        target_intervals.append(actual_bootstrap)
        endpoints = (rows.assign(toward_m=difference, toward_archived_target_m=actual_difference)
                     .groupby("AnimalID", as_index=False)
                     .agg(toward_m=("toward_m", "mean"), toward_archived_target_m=("toward_archived_target_m", "mean"),
                          pairs=("B_id", "size")))
        endpoints = endpoints.rename(columns={"AnimalID": "animal"}).assign(cohort=cohort)
        moth_endpoints.append(endpoints[["animal", "cohort", "toward_m", "pairs", "toward_archived_target_m"]])
        cross_track = float(endpoints.toward_m.mean())
        assert np.isclose(cross_track, direction * (mean[1, -1, 0] - mean[0, -1, 0]))
        groups.append({
            "cohort": cohort, "swarm_relative_nominal_deg": direction * 90, "config_id": CASE[cohort],
            "recording_nights": rows.night.nunique(), "moths": rows.AnimalID.nunique(), "included_pairs": len(rows),
            "recorded_candidate_pairs": len(candidates), "recorded_known_animals": candidates.loc[candidates.known_id, "AnimalID"].nunique(),
            "A_end_m": mean[0, -1].tolist(), "B_end_m": mean[1, -1].tolist(),
            "A_endpoint_course_deg": signed_bearing(mean[0, -1]), "B_endpoint_course_deg": signed_bearing(mean[1, -1]),
            "cross_track_excess_toward_swarm_m": cross_track,
            "cross_track_night_bootstrap_95_m": percentile(bootstrap),
            "excess_along_archived_target_m": float(endpoints.toward_archived_target_m.mean()),
            "archived_target_night_bootstrap_95_m": percentile(actual_bootstrap),
            "mean_abs_target_offset_from_nominal_deg": float(np.mean(np.abs(target_offset))),
            "max_abs_target_offset_from_nominal_deg": float(np.max(np.abs(target_offset))),
            "pairs_over_10_deg_from_nominal_target": int(np.count_nonzero(np.abs(target_offset) > 10)),
            "mean_paths": np.around(mean, 4).tolist(),
        })
    effects = np.array([group["cross_track_excess_toward_swarm_m"] for group in groups])
    weighted = .5 * (intervals[0] - intervals[2] + intervals[1] - intervals[3])
    side_contrasts = effects[:2] - effects[2:]
    actual_effects = np.array([group["excess_along_archived_target_m"] for group in groups])
    actual_weighted = .5 * (target_intervals[0] - target_intervals[2] + target_intervals[1] - target_intervals[3])
    contrasts = {
        "right_flap_minus_static_m": float(side_contrasts[0]), "right_night_bootstrap_95_m": percentile(intervals[0] - intervals[2]),
        "left_flap_minus_static_m": float(side_contrasts[1]), "left_night_bootstrap_95_m": percentile(intervals[1] - intervals[3]),
        "equal_side_flap_minus_static_m": float(side_contrasts.mean()), "equal_side_night_bootstrap_95_m": percentile(weighted),
        "equal_side_along_archived_target_m": float((actual_effects[:2] - actual_effects[2:]).mean()),
        "equal_side_along_archived_target_night_bootstrap_95_m": percentile(actual_weighted),
    }
    return groups, contrasts, pd.concat(moth_endpoints, ignore_index=True)


def font(size, serif=False, bold=False):
    path = ("/System/Library/Fonts/Supplemental/STIXTwoText.ttf" if serif else
            ("/System/Library/Fonts/Supplemental/Arial Bold.ttf" if bold else "/System/Library/Fonts/HelveticaNeue.ttc"))
    try:
        return ImageFont.truetype(path, size)
    except OSError:
        fallback = "DejaVuSerif.ttf" if serif else "DejaVuSans.ttf"
        return ImageFont.truetype(fallback, size)


class PopulationAnimation:
    def __init__(self, total_moths, total_pairs, group_summary, room, angles, subset, speed):
        self.total_moths = total_moths
        self.total_pairs = total_pairs
        self.groups = group_summary
        self.room = room
        self.angles = angles
        self.subset = subset
        self.speed = speed
        self.hero = int(np.flatnonzero(subset.B_id.eq(HERO))[0])
        self.means = np.array([g["mean_paths"] for g in self.groups])
        self.small = font(17)
        self.body = font(20)
        self.lead = font(24)
        self.label = font(18, bold=True)
        self.axes = font(13)
        self.title = font(59, serif=True)
        self.section = font(33, serif=True)
        self.strong = font(25, bold=True)
        self.end = np.linalg.norm(room, axis=-1).max()
        self.plot_scale = min(228 / max(self.end, 1), .22)
        self.plot_center = np.array([480, 389])
        self.atlas_bg = self.draw_atlas_background()
        self.summary_bg, self.summary_maps = self.draw_summary_background()

    def canvas(self):
        image = Image.new("RGB", SIZE, INK)
        return image, ImageDraw.Draw(image)

    def header(self, draw, title, subtitle):
        draw.text((64, 46), title, font=self.title, fill=IVORY)
        draw.text((66, 116), subtitle, font=self.body, fill=SOFT)

    def atlas_xy(self, room):
        return self.plot_center + np.asarray(room) * [self.plot_scale, -self.plot_scale]

    def draw_atlas_background(self):
        image, d = self.canvas()
        d.line((890, 158, 890, 628), fill=RULE)
        for mark in range(-1500, 1501, 500):
            px, py = self.atlas_xy([mark, mark])
            if 63 < px < 860:
                d.line((px, 162, px, 620), fill=GRID_COLOR)
            if 161 < py < 622:
                d.line((72, py, 863, py), fill=GRID_COLOR)
        x, y = 94, 604
        length = 500 * self.plot_scale
        d.line((x, y, x + length, y), fill=SOFT, width=2)
        d.line((x, y-4, x, y+4), fill=SOFT, width=2)
        d.line((x+length, y-4, x+length, y+4), fill=SOFT, width=2)
        d.text((x, y+12), "500 virtual m", font=self.axes, fill=SOFT)
        d.text((932, 292), "Milky Way only", font=self.lead, fill=SKY)
        d.text((932, 329), "Milky Way and swarm", font=self.lead, fill=SWARM)
        d.text((932, 403), "ID261", font=self.section, fill=IVORY)
        d.text((932, 448), "Same moth as the", font=self.body, fill=SOFT)
        d.text((932, 475), "immersive comparison", font=self.body, fill=SOFT)
        d.line((932, 534, 1207, 534), fill=RULE)
        d.text((932, 554), f"{len(self.subset)} sampled pairs", font=self.label, fill=IVORY)
        d.text((932, 582), "Drawn across recording nights", font=self.small, fill=SOFT)
        d.text((933, 610), f"{self.speed:g} m/s virtual forward speed", font=self.small, fill=SOFT)
        return image

    def timeline(self, draw, seconds):
        start, stop, y = 66, 1214, 669
        progress = start + (stop-start)*seconds/SECONDS
        draw.line((start, y, stop, y), fill=RULE, width=2)
        draw.line((start, y, progress, y), fill=SKY, width=2)
        draw.ellipse((progress-4, y-4, progress+4, y+4), fill=IVORY)
        draw.text((start, y+9), "Phase onset", fill=SOFT, font=self.axes)
        draw.text((stop, y+9), f"{SECONDS} s", fill=SOFT, font=self.axes, anchor="ra")
        draw.text(((start+stop)/2, y+8), f"{seconds:.0f} s from phase onset", fill=IVORY, font=self.small, anchor="ma")

    def trace(self, draw, xy, amount, colors, widths):
        i = min(int(amount), len(xy)-1)
        pts = [tuple(p) for p in xy[:i+1]]
        if i < len(xy)-1 and amount > i:
            pts.append(tuple(xy[i] + (amount-i)*(xy[i+1]-xy[i])))
        if len(pts) > 1:
            draw.line(pts, fill=colors, width=widths, joint="curve")
        return pts[-1]

    def room_frame(self, seconds, rotation, align_caption=False):
        image = self.atlas_bg.copy()
        d = ImageDraw.Draw(image)
        if align_caption:
            self.header(d, "Line up the sky bearings", "Rotate each pair until its preceding Milky Way mean points up. The logged curves keep their shape.")
            d.text((932, 178), "A mean bearing", font=self.section, fill=IVORY)
            d.text((932, 224), "0° is up after rotation", font=self.body, fill=SKY)
        else:
            self.header(d, "Many flights, one virtual room", "The recorded paths share scene axes. Each phase starts at the same plotted origin.")
            d.text((932, 178), "Room axes", font=self.section, fill=IVORY)
            d.text((932, 224), "+Z is up in the VR scene", font=self.body, fill=SOFT)
        axis_color = SKY if align_caption else SOFT
        d.line((105, 228, 105, 182), fill=axis_color, width=2)
        d.polygon([(105, 174), (100, 185), (110, 185)], fill=axis_color)
        d.text((115, 177), "A · 0°" if align_caption else "+Z", font=self.axes, fill=axis_color)
        xy = self.atlas_xy(align(self.room, wrap_deg(self.angles) * rotation))
        for idx, pair in enumerate(xy):
            if idx == self.hero:
                continue
            for track, color in zip(pair, (DARK_SKY, DARK_B)):
                self.trace(d, track, seconds, color, 1)
        for track, color in zip(xy[self.hero], (SKY, SWARM)):
            endpoint = self.trace(d, track, seconds, color, 3)
            x, y = endpoint
            if seconds > 1:
                d.ellipse((x-3, y-3, x+3, y+3), fill=color)
        origin_x, origin_y = self.plot_center
        d.ellipse((origin_x-4, origin_y-4, origin_x+4, origin_y+4), fill=IVORY)
        self.timeline(d, seconds)
        return image

    def draw_summary_background(self):
        image, d = self.canvas()
        self.header(d, "Average virtual flight paths", f"{self.total_moths} moths · {self.total_pairs:,} matched A/B pairs · 150 agents in each swarm treatment")
        d.text((66, 155), "A · Milky Way only", font=self.small, fill=SKY)
        d.text((246, 155), "B · Flapping swarm", font=self.small, fill=SWARM)
        d.text((422, 155), "B · Static swarm", font=self.small, fill=STATIC)
        d.text((1214, 155), "0° Milky Way reference points up in all panels", font=self.small, fill=SOFT, anchor="ra")
        y_high = max(100, ceil(self.means[..., 1].max()/100)*100)
        y_low = min(-50, floor(self.means[..., 1].min()/50)*50)
        xmax = max(70, ceil(np.abs(self.means[...,0]).max()/25)*25)
        scale = min(150 / (y_high-y_low), 162 / xmax)
        mapping = []
        for i, group in enumerate(self.groups):
            x, y = 66+590*(i%2), 190+221*(i//2)
            heading = group['cohort'].replace('flap', 'flapping').replace('static', 'static wings')
            d.line((x, y+38, x+552, y+38), fill=RULE)
            d.text((x, y), heading, font=self.section, fill=IVORY)
            d.text((x+552, y+10), f"{group['moths']} moths · {group['included_pairs']} pairs", font=self.small, fill=SOFT, anchor="ra")
            tx, ty = x+188, y+63+y_high*scale
            def to_xy(position, tx=tx, ty=ty, scale=scale):
                return [tx, ty] + np.asarray(position)*[scale, -scale]
            for j in range(0, y_high+1, 100):
                _, py = to_xy([0,j])
                d.line((x+12, py, x+353, py), fill=GRID_COLOR)
                d.text((x+7, py), str(j), font=self.axes, fill=SOFT, anchor="rm")
            d.line((tx, y+58, tx, y+63+(y_high-y_low)*scale), fill=RULE)
            d.ellipse((tx-3, ty-3, tx+3, ty+3), fill=IVORY)
            d.line((x+382, y+62, x+382, y+193), fill=RULE)
            d.text((x+407, y+72), "B − A toward swarm", font=self.small, fill=SOFT)
            d.text((x+407, y+153), f"Nominal swarm {group['swarm_relative_nominal_deg']:+d}°", font=self.small,
                   fill=SWARM if 'flap' in group['cohort'] else STATIC)
            mapping.append((to_xy(self.means[i]), x, y))
        d.text((66, 648), "Virtual metres. Each moth contributes its average across paired phases. Treatment nights differ.", font=self.small, fill=SOFT)
        return image, mapping

    def summary_frame(self, seconds):
        image = self.summary_bg.copy()
        d = ImageDraw.Draw(image)
        for i, (xy, x, y) in enumerate(self.summary_maps):
            col = SWARM if 'flap' in self.groups[i]['cohort'] else STATIC
            for path, c in zip(xy, (SKY, col)):
                px, py = self.trace(d, path, seconds, c, 3)
                if seconds > 1:
                    d.ellipse((px-3,py-3,px+3,py+3), fill=c)
            at = int(seconds)
            value = (self.means[i,1,at,0] - self.means[i,0,at,0]) * self.groups[i]['swarm_relative_nominal_deg'] / 90
            d.text((x+407, y+102), f"{value:+.0f} m", font=self.strong, fill=col)
        self.timeline(d, seconds)
        return image

    def frame(self, t):
        if t < 10:
            return self.room_frame(min(1, t/8)*SECONDS, 0)
        if t < 16:
            fraction = np.clip((t-10)/4.5, 0, 1)
            eased = fraction * fraction * (3 - 2*fraction)
            return self.room_frame(SECONDS, eased, True)
        return self.summary_frame(min(1, (t-16)/12)*SECONDS)


def encode(scene, out):
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        raise FileNotFoundError("FFmpeg is required to encode the population film")
    output = out / "population-trajectories.mp4"
    temp = output.with_name("population-trajectories.encoding.mp4")
    cmd = [ffmpeg,"-hide_banner","-loglevel","error","-y","-f","rawvideo","-pix_fmt","rgb24","-s:v",
           f"{SIZE[0]}x{SIZE[1]}","-r",str(FPS),"-i","-","-c:v","libx264","-crf","17","-preset","medium",
           "-pix_fmt","yuv420p","-movflags","+faststart",str(temp)]
    with subprocess.Popen(cmd, stdin=subprocess.PIPE) as encoder:
        for idx in range(FPS * MOVIE_SECONDS):
            encoder.stdin.write(scene.frame(idx / FPS).tobytes())
        encoder.stdin.close()
        if encoder.wait() != 0:
            raise RuntimeError("Population trajectory film did not encode")
    temp.replace(output)


def render(out, report, eligible, room_paths, units, speed, size_m, summary_only=False):
    included = eligible[eligible.status.eq("Included")]
    if HERO not in set(included.B_id):
        raise ValueError(f"The illustrative A/B pair was not present: {HERO}")
    aligned = align(room_paths, eligible.A_screen_heading.to_numpy())
    assert np.allclose(room_paths[included.index, :, 0], 0)
    assert np.allclose(np.linalg.norm(room_paths[included.index], axis=-1),
                       np.linalg.norm(aligned[included.index], axis=-1), rtol=2e-6)
    group_summary, contrasts, endpoints = summarize(report, included, aligned, np.random.default_rng(42), np.random.default_rng(142))
    picks = sample_examples(included, np.random.default_rng(261))
    subset = included.loc[picks]
    heroes = included[included.B_id.eq(HERO)].iloc[0]
    moth_count = included.AnimalID.nunique()
    pair_count = len(included)
    content = {
        "sample_seconds": GRID.tolist(), "phase_order": ["A", "B"], "axis_order": ["right_m", "forward_m"],
        "media": {"seconds": MOVIE_SECONDS, "width": SIZE[0], "height": SIZE[1], "fps": FPS,
                  "chapters": [{"title":"Common virtual room axes", "start_s":0},
                               {"title":"Rotate to each A bearing", "start_s":10},
                               {"title":"Matched average virtual paths", "start_s":16}]},
        "units": {"units_per_metre": units, "virtual_autopilot_speed_m_s": speed/units},
        "swarm": {"agents_per_treatment": 150, "spawn_dimensions_m_xyz": size_m, "density_agents_per_m3": 150 / float(np.prod(size_m))},
        "start_frame": "Each phase is translated to its own recorded onset. Room axes are Unity scene +X (right), +Z (up on plot).",
        "alignment": "Both phases of each pair are rotated by minus the archived A circular heading (A_screen_heading). The running experimental A estimate that set the nominal ±90° swarm angle is retained separately.",
        "sample_rule": "File positions are linearly resampled to common 1-second points from phase onset. Both phases extend through 225 s and pass the same gap and position checks.",
        "selection_rule": f"Verified archival ID; exact 150-agent perpendicular A/B protocol; ≥90% flight across A and B separately and within late A, early B and late B (last/first 60 s with ≥54 s sampled); no heading straightness screen. Both pose streams must be complete from 0 to {SECONDS} s with no gap over {MAX_GAP} s and no position discontinuity over 3 m per raw interval.",
        "qualifiers": "Position is autopiloted at fixed virtual speed with moth-steered yaw. Curves show virtual displacement for tethered moths, including short nonflight intervals. A starts with a heading reset and B continues from the preceding phase. A points up by construction, so forward displacement of the mean also reflects registration and angular spread. Treatment nights differ.",
        "weights": "First average the included A/B pairs within each ID, then average the resulting paths with each ID weighted equally within treatment.",
        "cross_track_endpoint": "Swarm-side sign × (mean B right displacement minus mean A right displacement) at 225 s. Positive is toward the nominal swarm side. The interval resamples recording nights and recomputes paired means per ID; its interpretation is descriptive.",
        "target_sensitivity": "The same B minus A endpoint is also projected onto each pair's exact archived swarm direction before averaging within moth. This accounts for differences between the trial's online target reference and the full-phase archived A mean.",
        "on_screen_subset": "Up to eight pairs from distinct moths per cell, randomly ordered within night (fixed seed 261) and sampled round-robin across nights, with ID261 included by design. Subsampling applies only to the initial individual-path display.",
        "moths": moth_count, "pairs": pair_count, "hero": {"animal_id": heroes.AnimalID, "A_id": int(heroes.A_id), "B_id": HERO,
                                                                    "cohort": heroes.cohort, "cycle": int(heroes.cycle), "night": heroes.night},
        "illustrated_pairs": json.loads(subset[['AnimalID','cohort','night','cycle','A_id','B_id']].to_json(orient='records')),
        "cohorts": group_summary, "flapping_contrasts": contrasts,
    }
    (out / "population-trajectories.json").write_text(json.dumps(content, ensure_ascii=False, allow_nan=False, separators=(',',':')) + '\n')
    summary_rows = [{k:v for k,v in group.items() if k != "mean_paths"} for group in group_summary]
    pd.DataFrame(summary_rows).to_csv(out / "population-trajectories-summary.csv", index=False)
    endpoints.to_csv(out / "population-moth-endpoints.csv", index=False)
    endpoints.to_json(out / "population-moth-endpoints.json", orient="records", double_precision=12)
    if summary_only:
        print(f"Exported {len(endpoints)} distinct moth endpoints from {pair_count} matched pairs", flush=True)
        return
    scene = PopulationAnimation(moth_count, pair_count, group_summary, room_paths[picks], subset.A_screen_heading.to_numpy(), subset, speed/units)
    scene.room_frame(SECONDS, 0).save(out / "population-trajectories-overview.png")
    scene.room_frame(SECONDS, 1, True).save(out / "population-trajectories-aligned.png")
    scene.summary_frame(SECONDS).save(out / "population-trajectories.png")
    encode(scene, out)
    print(f"Rendered {MOVIE_SECONDS} s from {pair_count} pairs and {moth_count} moths in {out}", flush=True)
