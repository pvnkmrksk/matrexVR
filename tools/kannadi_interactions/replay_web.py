"""Render the replay shell using only the standard library."""

import json
from pathlib import Path

SOURCE = Path(__file__).parent
CATALOG = "catalog.json"
PEER_REVIEW = "peer-response-review.json"
PEER_PLOT = "peer-response-review.png"
NEIGHBOR_PLOT = "nearest-neighbor-distance.png"
STAGE_PLOT = "stage-comparison.png"
VIRTUAL_PLOT = "virtual-kannadi.png"
VIRTUAL_TRACES = "virtual-kannadi-traces.png"
VIRTUAL_MEDIANS = "virtual-kannadi-trace-medians.png"
VIRTUAL_MEANS = "virtual-kannadi-trace-means.png"
BLANK_PEER_PLOT = "blank-kannadi-peers.png"
BLANK_PEER_TRACES = "blank-kannadi-traces.png"
BLANK_PEER_REPLAY = "blank-kannadi-example.json"
EGO_PEERS = "egocentric-peers.json"
STOP_FRONT_PLOT = "stop-front-paired.png"
STOP_FRONT_MAP = "stop-front-three-body-lengths.png"
START_FRONT_PLOT = "start-front-paired.png"
START_FRONT_MAP = "start-front-three-body-lengths.png"
INTERACTION_VALIDATION_PLOT = "matrex-interaction-validation.png"
INTERACTION_DIRECTION_PLOT = "matrex-interaction-direction.png"
BLANK_PEER_CONTROLS_PLOT = "matrex-blank-peer-controls.png"
BLANK_PEER_CONTROLS_DATA = "matrex-blank-peer-controls.json"
ANALYSIS_PLOTS = (NEIGHBOR_PLOT, STAGE_PLOT, VIRTUAL_PLOT, VIRTUAL_TRACES, VIRTUAL_MEDIANS, VIRTUAL_MEANS,
                  BLANK_PEER_PLOT, BLANK_PEER_TRACES, BLANK_PEER_REPLAY, EGO_PEERS, STOP_FRONT_PLOT, STOP_FRONT_MAP,
                  START_FRONT_PLOT, START_FRONT_MAP, INTERACTION_VALIDATION_PLOT, INTERACTION_DIRECTION_PLOT,
                  BLANK_PEER_CONTROLS_PLOT, BLANK_PEER_CONTROLS_DATA)


def publish_catalog(directory, catalog):
    target = directory / CATALOG
    temp = target.with_suffix(".writing")
    temp.write_text(json.dumps(catalog, allow_nan=False))
    temp.replace(target)


def inline_json(value):
    return json.dumps(value, allow_nan=False).replace("</", "<\\/")


def render_viewer(catalog, events="{}", peer_review=None, analysis_plots=()):
    template = (SOURCE / "recording_viewer.html").read_text()
    scripts = {
        "JS": "recording_viewer.js", "COLLECTIVE": "collective_viewer.js",
        "GLOBAL_REPLAY": "global_replay.js", "METRIC_WORKER": "collective_worker.js",
        "IMPORT": "replay_import.js", "SUMMARY": "pooled_summary.js", "PEER_REVIEW": "peer_response_viewer.js",
        "PEER_CONTROL_STATS": "peer_control_stats.js",
        "FOCAL_CONTROL_STATS": "focal_controls.js",
        "BLANK_REPLAY_JS": "blank_peer_replay.js",
        "EGO_PEER_JS": "ego_peer_viewer.js",
    }
    for token, name in scripts.items():
        script = "" if token == "IMPORT" and catalog.get("offline") else (SOURCE / name).read_text()
        template = template.replace("{{" + token + "}}", script)
    return (template.replace("{{CATALOG}}", inline_json(catalog))
            .replace("{{EVENTS}}", events.replace("</", "<\\/"))
            .replace("{{PEER_DATA}}", inline_json(peer_review))
            .replace("{{NEIGHBOR_PLOT}}", NEIGHBOR_PLOT if NEIGHBOR_PLOT in analysis_plots else "")
            .replace("{{STAGE_PLOT}}", STAGE_PLOT if STAGE_PLOT in analysis_plots else "")
            .replace("{{VIRTUAL_PLOT}}", VIRTUAL_PLOT if VIRTUAL_PLOT in analysis_plots else "")
            .replace("{{VIRTUAL_TRACES}}", VIRTUAL_TRACES if VIRTUAL_TRACES in analysis_plots else "")
            .replace("{{VIRTUAL_MEDIANS}}", VIRTUAL_MEDIANS if VIRTUAL_MEDIANS in analysis_plots else "")
            .replace("{{VIRTUAL_MEANS}}", VIRTUAL_MEANS if VIRTUAL_MEANS in analysis_plots else "")
            .replace("{{BLANK_PEER_PLOT}}", BLANK_PEER_PLOT if BLANK_PEER_PLOT in analysis_plots else "")
            .replace("{{BLANK_PEER_TRACES}}", BLANK_PEER_TRACES if BLANK_PEER_TRACES in analysis_plots else "")
            .replace("{{BLANK_PEER_REPLAY}}", BLANK_PEER_REPLAY if BLANK_PEER_REPLAY in analysis_plots else "")
            .replace("{{EGO_PEERS}}", EGO_PEERS if EGO_PEERS in analysis_plots else "")
            .replace("{{STOP_FRONT_PLOT}}", STOP_FRONT_PLOT if STOP_FRONT_PLOT in analysis_plots else "")
            .replace("{{STOP_FRONT_MAP}}", STOP_FRONT_MAP if STOP_FRONT_MAP in analysis_plots else "")
            .replace("{{START_FRONT_PLOT}}", START_FRONT_PLOT if START_FRONT_PLOT in analysis_plots else "")
            .replace("{{START_FRONT_MAP}}", START_FRONT_MAP if START_FRONT_MAP in analysis_plots else "")
            .replace("{{INTERACTION_VALIDATION_PLOT}}", INTERACTION_VALIDATION_PLOT
                     if INTERACTION_VALIDATION_PLOT in analysis_plots else "")
            .replace("{{INTERACTION_DIRECTION_PLOT}}", INTERACTION_DIRECTION_PLOT
                     if INTERACTION_DIRECTION_PLOT in analysis_plots else "")
            .replace("{{BLANK_PEER_CONTROLS_PLOT}}", BLANK_PEER_CONTROLS_PLOT
                     if BLANK_PEER_CONTROLS_PLOT in analysis_plots else "")
            .replace("{{BLANK_PEER_CONTROLS_DATA}}", BLANK_PEER_CONTROLS_DATA
                     if BLANK_PEER_CONTROLS_DATA in analysis_plots else ""))


def refresh_viewer(path, peer_review=None, analysis_plots=()):
    """Keep the saved catalog and events while serving the current UI."""
    html = path.read_text()

    def embedded(script_id):
        prefix = f'<script type="application/json" id="{script_id}">'
        _, found, content = html.partition(prefix)
        return content.split("</script>", 1)[0] if found else None

    catalog = embedded("catalog")
    return render_viewer(json.loads(catalog), embedded("events-data") or "{}", peer_review, analysis_plots) if catalog else html
