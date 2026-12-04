"""Add local MP4 tracks to the already-authored PowerPoint poster slides."""

import argparse
from copy import deepcopy
import json
from pathlib import Path
import re
import subprocess
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED
from lxml import etree

NS = {
    "p":"http://schemas.openxmlformats.org/presentationml/2006/main",
    "a":"http://schemas.openxmlformats.org/drawingml/2006/main",
    "r":"http://schemas.openxmlformats.org/officeDocument/2006/relationships",
    "pr":"http://schemas.openxmlformats.org/package/2006/relationships",
    "ct":"http://schemas.openxmlformats.org/package/2006/content-types",
    "p14":"http://schemas.microsoft.com/office/powerpoint/2010/main",
}
SPEC="{DAA4B4D4-6D71-4841-9C94-3DE7FCFB9230}"
MEDIA="http://schemas.microsoft.com/office/2007/relationships/media"


def tag(name):
    prefix,local=name.split(":")
    return f"{{{NS[prefix]}}}{local}"


def item(parent,name,**attrs):
    return etree.SubElement(parent,tag(name),attrs)


def patch_slide(slide,rels,movie,autoplay=False):
    pictures=slide.findall(".//"+tag("p:pic"))
    if len(pictures)!=1 or slide.find(tag("p:timing")) is not None:
        raise ValueError("Movie slide requires exactly one preauthored poster and no existing timing.")
    picture=pictures[0]
    # PDF export and viewers that skip media must still show the scientific frame.
    # Keep a regular picture behind the playable shape, reusing the same image relationship.
    tree=picture.getparent()
    backdrop=deepcopy(picture)
    ids=[int(node.get("id")) for node in slide.iter(tag("p:cNvPr")) if node.get("id","").isdigit()]
    backdrop_props=backdrop.find(".//"+tag("p:cNvPr"))
    backdrop_props.set("id",str(max(ids)+1))
    backdrop_props.set("name","Poster frame")
    tree.insert(tree.index(picture),backdrop)
    nv=picture.find(tag("p:nvPicPr"))
    props=nv.find(tag("p:cNvPr"))
    item(props,"a:hlinkClick",action="ppaction://media")
    nvprops=nv.find(tag("p:nvPr"))
    video=item(nvprops,"a:videoFile")
    video.set(tag("r:link"),"rIdBogongVideo")
    extensions=item(nvprops,"p:extLst")
    ext=item(extensions,"p:ext",uri=SPEC)
    content=item(ext,"p14:media")
    content.set(tag("r:embed"),"rIdBogongMedia")
    target=f"../media/{movie.name}"
    item(rels,"pr:Relationship",Id="rIdBogongVideo",Type=NS["r"]+"/video",Target=target)
    item(rels,"pr:Relationship",Id="rIdBogongMedia",Type=MEDIA,Target=target)

    timing=etree.Element(tag("p:timing"))
    tail=slide.find(tag("p:extLst"))
    slide.insert(list(slide).index(tail),timing) if tail is not None else slide.append(timing)
    roots=item(timing,"p:tnLst")
    top=item(roots,"p:par")
    root=item(top,"p:cTn",id="1",dur="indefinite",restart="never",nodeType="tmRoot")
    children=item(root,"p:childTnLst")
    node=item(item(children,"p:video"),"p:cMediaNode",vol="0")
    clock=item(node,"p:cTn",id="2",fill="hold",display="0")
    item(item(clock,"p:stCondLst"),"p:cond",delay="0" if autoplay else "indefinite")
    item(item(node,"p:tgtEl"),"p:spTgt",spid=props.get("id"))


def serialize(root):
    return etree.tostring(root, encoding="utf-8",xml_declaration=True,standalone=True)


def embed(original,target,request,visual):
    movies=json.loads(request.read_text())
    numbers=[int(m["slide"]) for m in movies]
    if len(numbers)!=len(set(numbers)) or target.exists():
        raise ValueError("The destination must be new and each movie needs its own slide.")
    with ZipFile(original) as source:
        filenames=set(source.namelist())
        types=etree.fromstring(source.read("[Content_Types].xml"))
        if not any(node.get("Extension")=="mp4" for node in types):
            item(types,"ct:Default",Extension="mp4",ContentType="video/mp4")
        patches={"[Content_Types].xml":serialize(types)}
        media={}
        for number,request in zip(numbers,movies):
            candidate=visual/request["file"]
            if not candidate.is_file() or candidate.suffix.lower()!=".mp4" or not re.fullmatch(r"[a-z0-9-]+\.mp4",candidate.name):
                raise FileNotFoundError(candidate)
            probe=subprocess.check_output(["ffprobe","-v","error","-select_streams","v:0","-show_entries",
                                           "stream=codec_name","-of","csv=p=0",str(candidate)],text=True)
            if probe.strip()!="h264":
                raise ValueError(f"Expected a complete H.264 movie: {candidate}")
            slide=f"ppt/slides/slide{number}.xml"
            rels=f"ppt/slides/_rels/slide{number}.xml.rels"
            slide_doc=etree.fromstring(source.read(slide))
            relations=etree.fromstring(source.read(rels))
            patch_slide(slide_doc,relations,candidate,request.get("autoplay",False))
            patches[slide]=serialize(slide_doc)
            patches[rels]=serialize(relations)
            name="ppt/media/"+candidate.name
            if name in filenames:
                raise ValueError(f"{name} collides with existing PowerPoint media.")
            media[name]=candidate
        with ZipFile(target,"x",compression=ZIP_DEFLATED) as result:
            for name in source.namelist():
                result.writestr(name,patches[name] if name in patches else source.read(name))
            for name,file in media.items():
                result.write(file,name,compress_type=ZIP_STORED)
    with ZipFile(target) as copy:
        if copy.testzip():
            raise IOError("Presentation container did not pass ZIP verification.")
        for number in numbers:
            root=etree.fromstring(copy.read(f"ppt/slides/slide{number}.xml"))
            if not root.xpath(".//p14:media",namespaces=NS):
                raise ValueError(f"No embedded movie for slide {number}.")
    print(f"Packaged {len(media)} local MP4 files across {len(numbers)} slides.")


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--visual",required=True,type=Path)
    parser.add_argument("--draft",type=Path)
    parser.add_argument("--target",type=Path)
    parser.add_argument("--requests",type=Path)
    args=parser.parse_args()
    work=args.visual/"work/deck"
    embed(args.draft or work/"candidate.pptx",args.target or work/"candidate-media.pptx",
          args.requests or work/"movie-slides.json",args.visual)


if __name__=="__main__":
    main()
