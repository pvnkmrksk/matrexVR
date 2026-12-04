"""Verify the completed film, PPTX and study evidence, then publish the offline viewer."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import re
import subprocess
from urllib.parse import quote
from xml.etree import ElementTree as ET
from zipfile import ZipFile

HERE=Path(__file__).resolve().parent


def read(path):
    return json.loads(path.read_text())


def digest(data):
    return hashlib.sha256(data).hexdigest()


def seconds(stamp):
    hours,minutes,sec=stamp.split(":")
    return 3600*int(hours)+60*int(minutes)+float(sec)


def publish(visual):
    output=visual/"trajectory-study"
    assets=output/"assets"
    work=output/"work"
    story=read(work/"story-receipt.json")
    film=read(work/"film-receipt.json")
    data=read(assets/"population-trajectories.json")
    endpoints=read(assets/"population-moth-endpoints.json")
    individual=read(assets/"id261-evidence.json")
    groups=read(assets/"chronology.json")
    assert len({c["id"] for r in groups["items"] for c in r["configurations"]})==38
    assert len(individual["phases"])==22 and sorted(set(p["cycle"] for p in individual["phases"] if p["cycle"]))==[1,2,3,4,5]
    assert len(set(m["animal"] for m in endpoints))==data["moths"]==311
    assert sum(m["pairs"] for m in endpoints)==data["pairs"]==1397
    for g in data["cohorts"]:
        cell=[m["toward_m"] for m in endpoints if m["cohort"]==g["cohort"]]
        assert len(cell)==g["moths"] and abs(sum(cell)/len(cell)-g["cross_track_excess_toward_swarm_m"])<1e-6
    with (assets/"id261-phase-summary.csv").open() as stream:
        assert len(list(csv.DictReader(stream)))==22
    with (assets/"population-trajectories-cohort.csv").open() as stream:
        assert sum(r["status"]=="Included" for r in csv.DictReader(stream))==1397
    movie=output/"Bogong trajectories.mp4"
    probe=json.loads(subprocess.check_output(["ffprobe","-v","error","-show_streams","-show_chapters","-of","json",str(movie)]))
    streams=probe["streams"]
    assert [s["codec_name"] for s in streams[:3]]==["h264","aac","mov_text"]
    assert (streams[0]["width"],streams[0]["height"])==(1920,1080)
    assert int(streams[0]["nb_frames"])==film["frames"]
    assert len(probe["chapters"])==len(film["chapters"])==len(story["scenes"])==story["slide_count"]
    deck=output/"Bogong trajectories.pptx"
    assert Path(read(work/"package-validation.json")["deliveredPath"]).resolve()==deck.resolve()
    with ZipFile(deck) as ppt:
        assert ppt.testzip() is None
        assert len(ET.fromstring(ppt.read("ppt/presentation.xml")).findall("./{*}sldIdLst/{*}sldId"))==story["slide_count"]
        assert {k.rsplit("/",1)[1] for k in ppt.namelist() if k.startswith("ppt/media/") and k.endswith(".mp4")}=={Path(q["file"]).name for q in story["media"]}
        for q in story["media"]:
            src=visual/q["file"]
            assert digest(ppt.read("ppt/media/"+src.name))==digest(src.read_bytes())
            assert ET.fromstring(ppt.read(f'ppt/slides/slide{q["slide"]}.xml')).find(".//{*}media") is not None
    chapters=[]
    for i,(piece,s,c) in enumerate(zip(film["chapters"],story["scenes"],probe["chapters"]),1):
        assert piece["id"]==s["id"] and c["tags"]["title"]==s["title"]
        assert abs(float(c["start_time"])-piece["start"])<.01
        poster=f"slides/slide-{i:02}.png"
        assert (output/poster).is_file()
        moving=s.get("video")
        chapters.append(dict(id=s["id"],title=s["title"],poster=poster,start=piece["start"],movie=quote("../"+moving) if moving else None))
    vtt=(output/"Bogong trajectories.vtt").read_text().strip().split("\n\n")[1:]
    cues=[]
    for block in vtt:
        timing,*lines=block.splitlines()
        a,b=map(seconds,timing.split(" --> "));cues.append([a,b,"\n".join(lines)])
    assert len(cues)==film["captions"] and all(0<=a<b<=film["seconds"] for a,b,_ in cues)
    (output/"chapters.js").write_text("window.trajectoryStudy="+json.dumps(dict(chapters=chapters,cues=cues),ensure_ascii=False)+";\n")
    (output/"index.html").write_bytes((HERE/"chronology_viewer.html").read_bytes())
    # The study index is private generated HTML, and some copies already include the entry.
    index=visual.parent/"index.html"
    content=index.read_text()
    link='<a href="Flight%20visualization/trajectory-study/index.html">Animated experiment chronology and flight paths</a>'
    if link not in content:
        marker='<nav aria-label="Main reports">'
        if marker not in content:raise ValueError("Study report navigation not found")
        index.write_text(content.replace(marker,marker+"\n"+link,1))
    print(f'{len(chapters)} slides, {len(story["media"])} embedded movies, {film["seconds"]:.2f} seconds, {len(cues)} captions. Verified {len(endpoints)} animal endpoints.',flush=True)


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--visual",required=True,type=Path)
    publish(p.parse_args().visual.resolve())
