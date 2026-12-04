"""Publish the offline Bogong flight film, slide renders and replay atlas."""

import argparse
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import quote
import xml.etree.ElementTree as ET
from zipfile import ZipFile


CINEMA = Path("cinema")
FILM = CINEMA / "Bogong flight.mp4"
CAPTIONS = CINEMA / "Bogong flight.vtt"
DECK = Path("deck/Bogong flight reconstruction.pptx")
CURATED = {"flap-right", "sky-matched", "flap-left", "static-right", "static-left", "recorded-replay"}


def require_file(path):
    if not path.is_file() or path.stat().st_size == 0:
        raise FileNotFoundError(f"Missing or empty atlas asset: {path}")
    return path


def load_json(path):
    return json.loads(require_file(path).read_text(encoding="utf-8"))


def video_probe(path):
    raw = subprocess.check_output([
        "ffprobe", "-v", "error", "-show_entries",
        "stream=codec_type,codec_name,width,height,nb_frames,duration", "-of", "json", str(require_file(path)),
    ])
    streams = json.loads(raw)["streams"]
    videos = [stream for stream in streams if stream["codec_type"] == "video"]
    if len(videos) != 1 or videos[0]["codec_name"] != "h264":
        raise ValueError(f"{path}: expected one H.264 video stream")
    return videos[0], streams


def validate_clip(path, meta):
    video, _ = video_probe(path)
    if int(video["nb_frames"]) != meta["frame_count"]:
        raise ValueError(f"{path}: clip frame count does not match the capture packet")
    if abs(float(video["duration"]) - meta["frame_count"] / meta["fps"]) > .065:
        raise ValueError(f"{path}: clip playback duration does not match the capture packet")
    return video


def asset_url(path):
    return quote(Path(path).as_posix(), safe="/")


def verified_cases(visual):
    manifest = load_json(visual / "coverage-video.json")
    if manifest["errors"]:
        raise ValueError(f"Case render errors: {manifest['errors']}")
    native = {case["case"]: case for case in load_json(visual / "native-media.json")}
    roster = []
    for case in manifest["cases"]:
        key, meta = case["key"], case["metadata"]
        human = Path(f"clips/{key}.mp4")
        poster = Path(f"stills/{key}.png")
        validate_clip(visual / human, meta)
        require_file(visual / poster)
        item = {field: meta[field] for field in ("id", "run", "rig", "mode", "start", "seconds", "speed", "configuration_id")}
        item.update(key=key, title=case["title"], curated=key in CURATED, human=asset_url(human), poster=asset_url(poster))
        if key in native:
            record = native[key]
            video = validate_clip(visual / record["video"], meta)
            width, height = record["native_width"], record["native_height"]
            scale, remainder = divmod(video["width"], width)
            if remainder or scale < 1 or video["height"] != height * scale:
                raise ValueError(f"Native LED video does not preserve the saved pixel geometry: {key}")
            require_file(visual / record["still"])
            item.update(native=asset_url(record["video"]), nativePoster=asset_url(record["still"]),
                        faceOrder=record["face_order"], nativeWidth=width, nativeHeight=height)
        roster.append(item)
    if not roster:
        raise ValueError("The replay case manifest is empty")
    return roster


def verified_film(visual):
    video, streams = video_probe(visual / FILM)
    if not any(stream["codec_type"] == "audio" for stream in streams):
        raise ValueError("The main film is missing its narration audio stream")
    caption_text = require_file(visual / CAPTIONS).read_text(encoding="utf-8-sig")
    if not caption_text.startswith("WEBVTT") or " --> " not in caption_text:
        raise ValueError("The film caption file requires WebVTT cues")
    poster = CINEMA / "flap-right.png"
    require_file(visual / poster)
    return {"video": asset_url(FILM), "poster": asset_url(poster), "captions": asset_url(CAPTIONS),
            "captionsText": caption_text, "deck": asset_url(DECK), "duration": float(video["duration"])}


def verified_slides(visual):
    receipt = load_json(visual / CINEMA / "work/story-receipt.json")
    expected_count = receipt["slide_count"]
    if type(expected_count) is not int or expected_count < 1:
        raise ValueError("The story receipt requires a positive slide_count")
    slides = {}
    for path in (visual / CINEMA / "slides").glob("slide-*.png"):
        match = re.fullmatch(r"slide-(\d+)\.png", path.name)
        if match is None or int(match[1]) in slides:
            raise ValueError(f"Unexpected or duplicate slide filename: {path.name}")
        slides[int(match[1])] = require_file(path)
    if set(slides) != set(range(1, expected_count + 1)):
        raise ValueError(f"Expected contiguous slides 1–{expected_count} in cinema/slides, found {sorted(slides)}")
    return [asset_url(slides[i].relative_to(visual)) for i in range(1, expected_count + 1)]


def validate_deck(visual, expected_count):
    deck_path = require_file(visual / DECK)
    with ZipFile(deck_path) as package, package.open("ppt/presentation.xml") as presentation:
        count = len(ET.parse(presentation).findall("./{*}sldIdLst/{*}sldId"))
    if count != expected_count:
        raise ValueError(f"{deck_path}: expected {expected_count} slides from the story receipt, found {count}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--visual", required=True, type=Path, help="Private Flight visualization directory")
    visual = parser.parse_args().visual.resolve()
    film = verified_film(visual)
    slides = verified_slides(visual)
    validate_deck(visual, len(slides))
    cases = verified_cases(visual)
    data = {"film": film, "cases": cases, "slides": slides}
    (visual / "atlas-data.js").write_text(f"window.bogongAtlas={json.dumps(data, ensure_ascii=False)};\n", encoding="utf-8")
    template = Path(__file__).with_name("atlas.html").read_text(encoding="utf-8")
    if (visual / "trajectory-study/index.html").is_file():
        template = template.replace("<!-- trajectory-presentation -->", '<a href="trajectory-study/index.html">Animated experiment chronology and flight paths</a>')
    (visual / "index.html").write_text(template, encoding="utf-8")
    print(f"Published {film['duration']:.1f} s of captioned film, {len(cases)} replay cases and {len(slides)} rendered slides.")


if __name__ == "__main__":
    main()
