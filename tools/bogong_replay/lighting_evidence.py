"""Summarize measured frame differences and archive provenance for the Bogong lighting check."""

import argparse
import json
from pathlib import Path

import matplotlib.pyplot as plt
import numpy as np
from PIL import Image

from lighting_serialized import checksum, for_capture


GAMMA_Y = np.array([.2126, .7152, .0722])


def load_json(path):
    return json.loads(path.read_text())


def read_rgb(path):
    with Image.open(path) as image:
        return np.array(image.convert("RGB"))


def pixel_median(image):
    return round(float(np.median(image @ GAMMA_Y)), 2)


def quantify(work, key):
    pilot = work / "lighting-pilot"
    old = read_rgb(work / "native" / key / "frame-00000.png")
    replayed_old = read_rgb(pilot / f"{key}-legacy" / "frame-00000.png")
    camera_only = read_rgb(pilot / f"{key}-corrected" / "frame-00000.png")
    historical = read_rgb(pilot / f"{key}-historical" / "frame-00000.png")
    if not np.array_equal(old, replayed_old):
        raise ValueError(f"Earlier native reference could not be reproduced for {key}.")
    panel_width = old.shape[1] // 6
    output = {}
    for column, face in enumerate("DFRBLU"):
        pixels = np.s_[:, column * panel_width:(column + 1) * panel_width]
        old_median, camera_median, new_median = [pixel_median(image[pixels]) for image in (old, camera_only, historical)]
        light_change = np.abs((camera_only[pixels] @ GAMMA_Y) - (historical[pixels] @ GAMMA_Y)).mean()
        output[face] = dict(earlier_median=old_median, camera_only_median=camera_median,
                            archived_light_median=new_median, mean_absolute_lighting_change=round(float(light_change), 2),
                            lighting_only_pixel_equality=bool(np.array_equal(camera_only[pixels], historical[pixels])))
    return output


def plot(work, output):
    pilot = work / "lighting-pilot"
    figure, axes = plt.subplots(2, 2, figsize=(11, 6.7), facecolor="white")
    figure.subplots_adjust(left=.085, right=.985, bottom=.08, top=.88, wspace=.024, hspace=.06)
    figure.suptitle("Acquisition lighting changes the terrain, while the archived sky stays fixed",
                   fontsize=15, fontweight="bold", y=.985)
    for col, label in enumerate(("Earlier scene light  ·  1.0", "Archived player light  ·  0.1")):
        axes[0, col].set_title(label, fontsize=11, loc="left", pad=7)
    for row, (key, label) in enumerate((("sky-matched", "Milky Way only"), ("flap-right", "Milky Way + flapping"))):
        for col, mode in enumerate(("forward", "historical-forward")):
            axes[row, col].imshow(read_rgb(pilot / f"{key}-{mode}" / "frame-00000.png"))
            axes[row, col].set_axis_off()
        axes[row, 0].text(-.04, .5, label, fontsize=10, rotation=90, transform=axes[row, 0].transAxes,
                          va="center", ha="right", color="#27413c")
    figure.text(.085, .027, "Gamma-space Unity reconstruction at phase time 162 s. The two columns share camera, pose, and sky texture.",
                color="#49635d", fontsize=9)
    figure.savefig(output, dpi=185, facecolor=figure.get_facecolor())
    plt.close(figure)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--visual", required=True, type=Path)
    args = parser.parse_args()
    visual = args.visual.resolve()
    work = visual / "work"
    output = visual / "cinema"
    output.mkdir(exist_ok=True)
    sources = []
    for case in load_json(visual / "coverage-stills.json")["cases"]:
        key, meta = case["key"], case["metadata"]
        if not case.get("native"):
            continue
        lighting = for_capture(meta)
        sky = []
        for file in filter(None, meta["sky_files"]):
            file = Path(file)
            archive = load_json(file.with_suffix(".json"))
            if checksum(file) != archive["imageSha256"]:
                raise ValueError(f"Archived panorama failed its checksum for {key}.")
            sky.append(dict(file=str(file), sha256=archive["imageSha256"], colorSpace=archive["colourSpace"],
                            unityVersion=archive["unityVersion"], description=archive["description"]))
        record = dict(case=key, id=meta["id"], rig=meta["rig"], source_pose=meta["pose"],
                      source_configuration=meta["config"], sky=sky, packed_scene=lighting)
        if key in ("sky-matched", "flap-right", "blank", "swarm-only"):
            record["pilot_rgb_code_comparison"] = quantify(work, key)
        sources.append(record)
    result = dict(
        scene_source_reference="78c7ee0e",
        pixel_statistics="BT.709 weighted RGB code values on 8-bit Gamma PNGs, not physical luminance.",
        cases=sources,
    )
    (output / "lighting-evidence.json").write_text(json.dumps(result, indent=2) + "\n")
    plot(work, output / "lighting-comparison.png")


if __name__ == "__main__":
    main()
