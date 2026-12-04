"""Cross-check the delivered deck, captioned film, case atlas and acquisition evidence."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
from xml.etree import ElementTree as ET
from zipfile import ZipFile


def sha(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(chunk)
    return h.hexdigest()


def verify(visual):
    cinema=visual/'cinema'
    work=cinema/'work'
    read=lambda p: json.loads(p.read_text())
    deck=visual/'deck/Bogong flight reconstruction.pptx'
    published=read(work/'package-validation.json')
    assert sha(deck)==published['finalSha256']
    assert published['packageIntegrity']['status']=='pass'
    assert published['presentationLayout']['warning_count']==0 and published['presentationLayout']['finding_count']==0
    story=read(work/'story-receipt.json')
    film=read(work/'film-receipt.json')
    ids=[row['id'] for row in story['scenes']]
    assert ids[:4]==['sky','species','conflict','protocol']
    assert ids.index('wings')<ids.index('swarm')<ids.index('track')<ids.index('full')<ids.index('repeats')<ids.index('means')<ids.index('summary')<ids.index('vector')<ids.index('routes')
    assert len(set(ids))==story['slide_count']
    assert len(list((cinema/'slides').glob('slide-*.png')))==story['slide_count']
    assert [s['id'] for s in story['scenes'] if s['narration']]==[c['id'] for c in film['chapters']]
    ns={'p':'http://schemas.openxmlformats.org/presentationml/2006/main','a':'http://schemas.openxmlformats.org/drawingml/2006/main',
        'r':'http://schemas.openxmlformats.org/officeDocument/2006/relationships','pr':'http://schemas.openxmlformats.org/package/2006/relationships',
        'p14':'http://schemas.microsoft.com/office/powerpoint/2010/main'}
    configs=read(visual/'figures/verified-configurations.json')
    with ZipFile(deck) as ppt:
        assert ppt.testzip() is None
        original=visual/'figures/original-polar-figure.jpg'
        source_hash=sha(original)
        assert any(hashlib.sha256(ppt.read(f)).hexdigest()==source_hash for f in ppt.namelist() if f.startswith('ppt/media/') and f.lower().endswith(('.jpg','.jpeg')))
        ledger=[]
        for i,k in enumerate(ids,1):
            slide=ET.fromstring(ppt.read(f'ppt/slides/slide{i}.xml'))
            if k.startswith('appendix-ledger-'):
                table=slide.find('.//a:tbl',ns); assert table is not None
                for tr in table.findall('a:tr',ns)[1:]:
                    ledger.append(''.join(n.text or '' for n in tr.find('a:tc',ns).findall('.//a:t',ns)))
        assert sorted(ledger)==sorted(r['configuration_id'] for r in configs)
        for movie in story['media']:
            i=movie['slide']
            video=visual/movie['file']
            slide=ET.fromstring(ppt.read(f'ppt/slides/slide{i}.xml'))
            pictures=slide.findall('.//p:pic',ns)
            assert len(pictures)==2 and len(slide.findall('.//p14:media',ns))==1
            assert pictures[0].find('.//p:cNvPr',ns).get('name')=='Poster frame'
            rels=ET.fromstring(ppt.read(f'ppt/slides/_rels/slide{i}.xml.rels'))
            clip=next(r.get('Target') for r in rels if r.get('Id')=='rIdBogongMedia')
            assert hashlib.sha256(ppt.read('ppt/'+clip.removeprefix('../'))).hexdigest()==sha(video)
    front=read(cinema/'cinema-media.json')
    for sample in front:
        lights=sample['render']['lights']
        assert any(l['type']=='Directional' and l['active'] and abs(l['intensity']-.1)<1e-6 for l in lights)
    assert {q['id'] for q in front}=={7072,7073}
    mb=read(work/'figure-values.json')
    assert len(mb['broadSky']['points'])==417
    assert len(mb['groups'])==4 and [g['n'] for g in mb['groups']]==[66,111,55,72]
    probe=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-show_chapters','-of','json',str(cinema/'Bogong flight.mp4')]))
    video,audio,cc=probe['streams'][:3]
    assert (video['width'],video['height'])==(1920,1080)
    assert (video['codec_name'],audio['codec_name'],cc['codec_name'])==('h264','aac','mov_text')
    assert int(video['nb_frames'])==film['frames'] and len(probe['chapters'])==len(film['chapters'])
    assert (cinema/'Bogong flight.vtt').read_text().count(' --> ')==film['captions']
    assert (visual/'index.html').is_file() and (visual/'atlas-data.js').is_file()
    print(f'{len(ids)} slides, {len(story["media"])} embedded movies, {len(ledger)} configurations, '
          f'{len(film["chapters"])} film chapters, {film["seconds"]:.2f} seconds.')

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--visual',type=Path,required=True)
    verify(p.parse_args().visual)
