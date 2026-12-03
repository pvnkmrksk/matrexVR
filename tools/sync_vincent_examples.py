#!/usr/bin/env python3
"""Regenerate the Vincent dot sequence starters shipped in StreamingAssets."""

import argparse
import hashlib
import tempfile
from pathlib import Path

from build_vincent_dot_barrage import ROOT, write_bundle


def sync(check):
    destination = ROOT / 'Assets/StreamingAssets'
    with tempfile.TemporaryDirectory() as work:
        bundle = Path(work) / 'bundle'
        write_bundle(bundle, 'archive', 'hour', None, 1)
        cfg = bundle / 'config'
        assets = {}
        for folder in ('Examples/Vincent', 'Models/Vincent', 'Models/Vincent2025',
                       'Photosphere/Vincent', 'Sequences/VincentDots'):
            for source in sorted((cfg / folder).rglob('*')):
                if source.is_file():
                    assets[source.relative_to(cfg)] = source.read_bytes()
        directories = {parent for rel in assets for parent in rel.parents if parent != Path('.')}
        templates = {'.json': 'Examples/Rugosity/sequence-terrain-following-walk.json.meta',
                     '.glb': 'Models/Examples/AnimatedMorphCube.glb.meta',
                     '.png': 'Photosphere/adaminaby.png.meta'}
        for rel in sorted(directories | set(assets)):
            meta = Path(str(rel) + '.meta')
            if rel in directories and (destination / meta).is_file():
                continue
            template = 'Models/Examples.meta' if rel in directories else templates[rel.suffix]
            lines = (destination / template).read_text().splitlines()
            guid = hashlib.sha256(('matrex-vincent/' + rel.as_posix()).encode()).hexdigest()[:32]
            assets[meta] = ('\n'.join('guid: '+guid if line.startswith('guid:') else line.rstrip()
                                    for line in lines)+'\n').encode()
        mismatches = []
        for rel, data in assets.items():
            path = destination / rel
            if path.exists() and path.read_bytes() == data:
                continue
            if check:
                mismatches.append(str(rel))
            else:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
        if mismatches:
            raise SystemExit('Regenerate shipped Vincent assets: ' + ', '.join(mismatches))
        print(f'Verified {len([r for r in assets if r.suffix != ".meta"])} experiment, model, sky and sequence files.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true', help='Compare shipped files without writing')
    sync(parser.parse_args().check)
