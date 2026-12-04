"""Encode six native LED faces from a verified capture receipt."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path
import subprocess

from PIL import Image


def encode(visual,case,captures):
    key,meta=case["key"],case["metadata"]
    directory=captures/key
    count=len(list(directory.glob("frame-*.png")))
    if count!=meta["frame_count"]:
        raise ValueError(f"{key}: expected {meta['frame_count']} native frames, found {count}.")
    order=meta["faces"] or "DFRBLU"
    width,height=meta["panel_width"] or 64,meta["panel_height"] or 64
    with Image.open(directory/"frame-00000.png") as im:
        if im.size!=(width*len(order),height):
            raise ValueError(f"{key}: unexpected native size {im.size} for {order}.")
    target=visual/"clips"/f"{key}-led.mp4"
    temporary=visual/"work"/f"{key}-led.encoding.mp4"
    subprocess.run(["ffmpeg","-v","error","-nostdin","-y","-threads","2","-framerate",str(meta["fps"]),
        "-i",str(directory/"frame-%05d.png"),"-vf","scale=iw*3:ih*3:flags=neighbor",
        "-c:v","libx264","-preset","fast","-crf","17","-pix_fmt","yuv420p","-movflags","+faststart",str(temporary)],
        check=True)
    temporary.replace(target)
    still=visual/"stills"/f"{key}-led.png"
    temporary_still=visual/"work"/f"{key}-led.encoding.png"
    index=min(meta["frame_count"]-1,int((case.get("poster",case["seconds"]*.68))*meta["fps"]/meta["speed"]))
    with Image.open(directory/f"frame-{index:05d}.png") as im:
        im.resize((im.width*3,im.height*3),Image.Resampling.NEAREST).save(temporary_still)
    temporary_still.replace(still)
    result=dict(case=key,archive_frame_count=count,face_order=order,native_width=width*len(order),native_height=height,
                still=str(still.relative_to(visual)),video=str(target.relative_to(visual)))
    receipt=directory/"render-receipt.json"
    if receipt.is_file():
        result["render"]=json.loads(receipt.read_text())
    return result


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--visual",required=True,type=Path)
    parser.add_argument("--captures",type=Path,help="Read completed frames from this directory instead of work/native.")
    parser.add_argument("--manifest",type=Path,help="Write the validated media manifest to this path.")
    parser.add_argument("--select",nargs="+")
    a=parser.parse_args()
    visual=a.visual.resolve()
    captures=a.captures or visual/"work/native"
    cases=json.loads((visual/"coverage-stills.json").read_text())["cases"]
    (visual/"clips").mkdir(exist_ok=True)
    requested=[c for c in cases if c.get("native") and (not a.select or c["key"] in a.select)]
    with ThreadPoolExecutor(max_workers=3) as pool:
        native=list(pool.map(lambda c:encode(visual,c,captures),requested))
    path=a.manifest or visual/"native-media.json"
    if a.select and path.exists():
        existing={c["case"]:c for c in json.loads(path.read_text())}
        existing.update({c["case"]:c for c in native})
        native=[existing[c["key"]] for c in cases if c["key"] in existing]
    path.write_text(json.dumps(native,indent=2)+"\n")
    print(f"Encoded {len(native)} native six-face movies.")


if __name__=="__main__":
    main()
