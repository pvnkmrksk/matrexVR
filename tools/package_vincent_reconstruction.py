#!/usr/bin/env python3
"""Package the two runnable Vincent profiles and optional curated native previews."""

import argparse
import tempfile
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from build_vincent_reconstruction import BLANK_FILE, ROOT, SOURCES, donors, read_json
from test_vincent_reconstruction import verify


def bundle_files(path, launcher):
    # These are generated experiment inputs. Exclude Control, RunData and operator metadata.
    for folder in ('config','manifests','source_configs'):
        for file in sorted((path/folder).rglob('*')):
            if file.is_file():
                yield file
    for name in ('design.json','trial_manifest.csv',launcher):
        yield path/name


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--study', choices=('reconstruction','dots'), default='reconstruction')
    ap.add_argument('--archive',type=Path,required=True,help='Generated 48-site archival preview')
    ap.add_argument('--thesis32',type=Path,required=True,help='Generated 32-member thesis preview')
    ap.add_argument('--out',type=Path,required=True,help='New ZIP file')
    ap.add_argument('--preview',action='append',type=Path,default=[],help='A rendered guide or validation note to include')
    args=ap.parse_args()
    if args.out.exists():
        ap.error('Use a new ZIP path')
    args.out.parent.mkdir(parents=True,exist_ok=True)
    readme = ROOT/'docs/vincent-reconstruction.md'
    entries={'docs/vincent-reconstruction.md':readme}
    audit = verify
    launcher = 'Open Vincent reconstruction.command'
    if args.study == 'dots':
        from build_vincent_dot_barrage import LAUNCHER
        from test_vincent_dot_barrage import verify as audit_dots
        launcher, audit = LAUNCHER, audit_dots
        readme = ROOT/'docs/vincent-dot-barrage.md'
        entries['docs/vincent-dot-barrage.md'] = readme
        for name in ('build_vincent_dot_barrage.py','vincent_dot_assets.py','test_vincent_dot_barrage.py',
                     'test_vincent_dot_assets.py','open_vincent_dot_barrage.command'):
            entries['tools/'+name] = ROOT/'tools'/name
    for name in ('build_vincent_reconstruction.py','test_vincent_reconstruction.py',
                 'vincent_band_assets.py','vincent_environment.py','open_vincent_reconstruction.command',
                 'build_locust_cue_pilot.py','score_locust_cue_pilot.py','swarm_barrage_assets.py','locust_cue_assets.py',
                 'plot_vincent_gait.py','export_vincent_locust.py','test_vincent_band_assets.py','package_vincent_reconstruction.py',
                 'vincent_data/locust-2025.npz','vincent_data/README.md'):
        entries['tools/'+name]=ROOT/'tools'/name
    inputs=[p for p,_ in donors().values()] + list(SOURCES.values()) + [
        BLANK_FILE, ROOT/'Assets/StreamingAssets/Examples/System/fictrac-four-cameras.example.json',
        ROOT/'Assets/Prefabs/Locust/locust diffuse1.jpg', ROOT/'Assets/Prefabs/Locust/Locust.blend1']
    for file in inputs:
        entries[str(file.relative_to(ROOT))]=file
    for mode,path in [('archive',args.archive),('thesis32',args.thesis32)]:
        audit(path)
        if read_json(path/'design.json')['population']!=mode:
            ap.error(f'{path} must have population mode {mode}')
        for file in bundle_files(path, launcher):
            entries[f'{mode}/{file.relative_to(path)}']=file
    for file in args.preview:
        key=f'previews/{file.name}'
        if key in entries or not file.is_file():
            ap.error(f'Missing or duplicate preview {file}')
        entries[key]=file
    with tempfile.TemporaryDirectory(dir=args.out.parent) as tmp:
        target=Path(tmp)/'profiles.zip'
        with ZipFile(target,'w',compression=ZIP_DEFLATED,compresslevel=5) as z:
            root_readme = readme.read_text().replace('../tools/vincent_data/README.md','tools/vincent_data/README.md')
            z.writestr('README.md',root_readme.replace('](vincent-reconstruction.md)','](docs/vincent-reconstruction.md)'))
            for name,file in entries.items():
                z.write(file,name)
        with ZipFile(target) as z:
            if z.testzip() is not None or any(z.read(name)!=file.read_bytes() for name,file in entries.items()):
                raise ValueError('Packaged study differs from its verified input')
        target.rename(args.out)
    print(f'{args.out} · {len(entries)+1} files')


if __name__=='__main__':
    main()
