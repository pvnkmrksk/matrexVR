"""Publish a self-contained browser explorer for the bounded Kannadi analysis."""

import argparse
from pathlib import Path

from plotly.offline import get_plotlyjs


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--analysis", required=True, type=Path)
    args = parser.parse_args()
    directory = args.analysis
    data = (directory / "explorer_payload.json").read_text().replace("</", "<\\/")
    review_path = directory / "avatar_review.json"
    review = review_path.read_text().replace("</", "<\\/") if review_path.exists() else "{}"
    script = Path(__file__).with_name("bounded_explorer.js").read_text()
    html = """<!doctype html>
<html lang="en"><meta charset="UTF-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Kannadi trial explorer</title>
<style>
:root {font-family: system-ui,sans-serif;color:#142838;background:#f2f6f7}
[hidden]{display:none!important}
body {margin:0} header, main {max-width:1430px;margin:auto;padding:20px 20px 0}
h1 {margin:0 0 5px;font-size:28px} p {margin:6px 0;color:#526773;font-size:14px}
.controls{display:flex;flex-wrap:wrap;gap:14px;align-items:end;margin:15px 0 12px}
label{display:flex;flex-direction:column;gap:4px;font-size:12px;font-weight:650}
select,button,input{font:inherit} select{max-width:min(420px,85vw);padding:7px;background:white;border:1px solid #c8d6dd;border-radius:5px}
.grid{display:grid;grid-template-columns:minmax(320px, .75fr) minmax(500px, 1.25fr);gap:14px}
.panel{padding:10px 12px;background:white;border:1px solid #d7e1e6;border-radius:8px;min-width:0}
.panel h2{margin:4px 0 6px;font-size:16px}
#elapsed{width:min(330px,85vw)}
#summary{height:325px} #traces{height:580px} #xy{height:500px}
#coverage{font-size:13px;color:#51636e} #fullscreen-note{font-size:12px}
#aggregate{margin-top:14px} details{font-size:13px;line-height:1.55;padding:12px 0 18px}
.review{margin-bottom:14px} .review h2{margin-bottom:6px}
.review button{cursor:pointer;background:#f4f8fa;color:#185471;border:1px solid #bfced5;border-radius:4px;padding:4px 8px;white-space:nowrap}
.review table{border-collapse:collapse;font-size:13px;width:100%} .review th,.review td{text-align:left;padding:6px 8px;border-bottom:1px solid #e6edf0}
.episode-table{overflow:auto;max-height:178px;margin:6px 0}
.review .controls,.panel .controls{margin:8px 0}
#encounter{min-height:1.4em;font-size:13px;font-weight:650;color:#253b49}
#gap-panel{margin-top:14px} #gap{height:225px}
@media(max-width:890px){.grid{grid-template-columns:1fr} #xy{height:400px} #traces{height:510px}}
</style>
<script>__PLOTLY__</script>
<header>
<h1>Kannadi trial explorer</h1>
<p>Inspect bounded trials across a recording day, then follow the same elapsed time in the arena and metric plots.</p>
<div class="controls">
<label>Recording date<select id="day"></select></label>
<label>Run<select id="run"></select></label>
<label>Trial block<select id="trial"></select></label>
<label>Baseline<select id="baseline"><option value="bands">Whole-trial swaps</option><option value="localBands">60 s local swaps</option></select></label>
<label>Metric view<select id="metric-view"><option value="peer">Peer coordination</option><option value="swarm">Swarm direction</option><option value="avatar">Reconstructed peer avatars</option></select></label>
</div>
<p id="settings"></p><p id="coverage"></p>
</header>
<main>
<section class="panel review" id="review" hidden>
<h2>Close-avatar blocks</h2>
<div class="controls"><label>Below both 95% swap bands<select id="review-block"></select></label>
<label>Focal → source pair<select id="episode-pair"></select></label>
<label>Episode list<select id="episode-filter"><option value="all">All qualifying episodes</option><option value="focal">Selected focal rig</option><option value="seam">Closest point across seam</option></select></label></div>
<p id="review-score"></p>
<p id="pair-score" hidden></p>
<div class="episode-table" id="episode-table" hidden>
<table><thead><tr><th>Block time</th><th>Focal → source</th><th>Observed close</th><th>Expected close · whole / local</th><th>Closest copy</th></tr></thead><tbody id="episodes"></tbody></table>
</div>
<p id="review-note"></p>
</section>
<div class="grid">
<section class="panel">
<h2>Arena paths</h2>
<div class="controls">
<label>Arena view<select id="arena-view"><option value="map">Time-colored paths</option><option value="focal">Focal rig and avatar copies</option></select></label>
<label>Rig<select id="rig"><option value="all">All tracked rigs</option></select></label>
<label id="copy-control" hidden>Peer copies<select id="copy-filter"><option value="source">Highlighted source</option><option value="all">All eligible sources</option></select></label>
<label>Elapsed time <span id="time-label"></span><input id="elapsed" type="range" min="0" max="0" value="0" step="1"></label>
<button id="play" type="button" aria-label="Play elapsed time">Play</button>
<button id="pin-copy" type="button" hidden>Pin this copy</button>
</div>
<p id="fullscreen-note"></p>
<p id="encounter" hidden aria-live="polite"></p>
<div id="xy" aria-label="Time-colored X and Z trajectories"></div>
</section>
<section class="panel"><h2>Within-trial metrics</h2><p>Observed in blue, 95% pointwise swap band in gray. Click a time bin to move the arena cursor.</p><div id="traces"></div></section>
</div>
<section class="panel" id="gap-panel" hidden><h2>Focal rig’s nearest avatar over time</h2>
<p>Click a point to move the arena cursor. Swap medians use the nearest eligible copy in each draw. Pin a copy to add its own gap over time.</p><div id="gap"></div></section>
<section class="panel" style="margin-top:14px"><h2>Cube-to-cube movement alignment</h2>
<p>Each cell shows simultaneous velocity cosine minus the swap median. Cells require at least 20 seconds of simultaneous walking.</p><div id="matrix" style="height:380px"></div></section>
<section class="panel" id="aggregate">
<h2>Across trials on the selected date</h2><p>Each point is a trial-block mean in run order. Vertical bars show its own swap reference. Click a point to open that block.</p>
<div class="controls"><label>Metric<select id="aggregate-metric"></select></label>
<label>Time axis<select id="summary-time"><option value="clock">Run clock</option><option value="order">Block order</option></select></label></div>
<div id="summary"></div>
</section>
<details><summary>Measurements and coverage</summary>
<p>Fresh tracking is screened for jumps. “Walking” uses at least 0.5 cm/s. Order is the length of the mean unit velocity; distance uses the nearest tracked peer center across the periodic boundary. Toward and away use a 45° cone around that peer bearing. “Along swarm” uses the same cone about the configured mean direction μ. The dotted 25% line is the uniform-direction reference.</p>
<p>The swaps shift each rig’s walking and paused pose sequences separately, preserving which rigs were tracked and walking at each second. Local swaps stay within 60-second portions. The bands compare temporal coordination within a block. Realized generated-swarm positions and screen visibility are outside these measurements, so peer distances describe the tracked centers and swarm measures use configured direction.</p>
<p>The reconstructed peer-avatar view uses the recorded copy offsets plus peer roots on 20 November. Walking-only blocks use the measured walking mask as a proxy for visibility. The actual renderer, camera frustum and occlusion remain unverified.</p>
</details>
</main>
<script id="data" type="application/json">__DATA__</script>
<script id="avatar-data" type="application/json">__AVATAR__</script>
<script>__EXPLORER__</script>
</html>
"""
    (directory / "kannadi_trial_explorer.html").write_text(
        html.replace("__PLOTLY__", get_plotlyjs()).replace("__DATA__", data)
        .replace("__AVATAR__", review).replace("__EXPLORER__", script)
    )


if __name__ == "__main__":
    main()
