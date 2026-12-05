#!/usr/bin/env python3
"""Check reference JSON, scene/file wiring and key safety constraints without Unity."""
import json
import re
import hashlib
import math
import argparse
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SA = ROOT / 'Assets/StreamingAssets'
TEMPLATES = SA / 'Templates'
scenes = set(re.findall(r'enabled: 1\s+path: Assets/Scenes/([^\n]+)\.unity', (ROOT / 'ProjectSettings/EditorBuildSettings.asset').read_text()))
def validate(obj, path):
    if obj.get('uniformSkyColor') is not None:
        assert all(isinstance(obj['uniformSkyColor'].get(k), (int,float)) and
                   math.isfinite(obj['uniformSkyColor'][k]) and 0 <= obj['uniformSkyColor'][k] <= 1
                   for k in ('r','g','b')), (path, 'uniformSkyColor RGB uses 0–1, not 0–255')
    if obj.get('trajectoryFile'):
        assert (SA / obj['trajectoryFile']).is_file(), (path, 'trajectoryFile')
    if 'playback' in obj:
        playback = obj['playback']
        assert playback.get('speed', 1) > 0 and playback.get('maxGapSeconds', .1) > 0, path
        assert playback.get('startTimeSeconds', 0) >= 0, path
    if obj.get('nearClipMetres') is not None:
        assert obj['nearClipMetres'] > 0, path
    if obj.get('nearClipPlane') is not None:
        assert obj['nearClipPlane'] > 0, path
    if obj.get('farClipPlane') is not None:
        assert obj['farClipPlane'] > (obj.get('nearClipPlane') or 0), path
    if obj.get('worldUnitsPerMetre') is not None:
        assert obj['worldUnitsPerMetre'] > 0, path
    ranges = {'windowSeconds': (1, 300), 'maxWindowSeconds': (1, 300), 'flightWindowSeconds': (.2, 30),
              'flightVarianceThreshold': (0, 1000000), 'flightConfirmationSeconds': (0, 30),
              'flightVarianceHysteresis': (0, 1), 'updateIntervalSeconds': (.1, 60),
              'aggressiveness': (.001, 1), 'maxStepRadians': (.000001, 10), 'maxOffsetRadians': (.000001, 10),
              'settleSeconds': (0, 300), 'toleranceDegPerSecond': (0, 1000000)}
    for key, value in (obj.get('autoTrimSettings') or {}).items():
        if key in ('flightCheckEnabled', 'noiseAware'):
            assert isinstance(value, bool), (path, key)
        elif key == 'centerStatistic':
            assert value in ('mean', 'median'), (path, key)
        else:
            assert key in ranges and isinstance(value, (int, float)) and not isinstance(value, bool) and ranges[key][0] <= value <= ranges[key][1], (path, key)
    if any(name in obj for name in ('preStimulus', 'stimulus', 'postStimulus')):
        assert set(obj) <= {'preStimulus', 'stimulus', 'postStimulus', 'title', 'comments', 'description', '_comment'}, path
        assert obj.get('stimulus', {}).get('enabled', True), path
        for name in ('preStimulus', 'stimulus', 'postStimulus'):
            phase = obj.get(name)
            if not phase or not phase.get('enabled', name == 'stimulus'):
                continue
            assert phase.get('durationSeconds', 0) > 0, (path, name)
            if phase.get('headingReference', {}).get('enabled'):
                assert name == 'preStimulus', (path, name)
            validate(phase, str(path) + ':' + name)
        return
    if obj.get('swarm') is not None:
        validate(obj['swarm'], str(path) + ':swarm')
    if 'sequences' in obj:
        source_only = obj.get('sourceBuildOnly', False)
        assert isinstance(source_only, bool), (path, 'sourceBuildOnly must be boolean')
        if source_only:
            assert (SA / 'Examples') in Path(path).parents and obj.get('_comment'), (path, 'Only documented Examples may opt into source-only scene checks')
        loop_start = obj.get('loopStartIndex', 0)
        assert isinstance(loop_start, int) and not isinstance(loop_start, bool) and loop_start >= 0, (path, 'loopStartIndex')
        if loop_start:
            assert loop_start < len(obj['sequences']) and not obj.get('randomise', False), (path, 'loopStartIndex requires an existing row and fixed order')
        for step in obj['sequences']:
            if source_only:
                assert (ROOT / 'Assets/Scenes' / (step['sceneName'] + '.unity')).is_file(), (path, step['sceneName'])
            else:
                resolved_scene = 'Kannadi' if step['sceneName'] == 'Swarm' else step['sceneName']
                assert resolved_scene in scenes, (path, step['sceneName'])
            assert step['duration'] > 0, path
            assert isinstance(step.get('autoTrim', False), bool), path
            validate(step, str(path) + ':sequence')

            for key in ['configFile', 'design']:
                if key in step['parameters']:
                    assert (SA / step['parameters'][key]).is_file(), (path, key)
    if 'headingReference' in obj:
        reference = obj['headingReference']
        assert isinstance(reference.get('enabled', False), bool), path
        assert isinstance(reference.get('measureDuringPresentation', False), bool), path
        assert isinstance(reference.get('saveAs', ''), str), path
        if reference.get('enabled', False):
            assert reference.get('startOffsetSeconds', 0) >= 0, path
        if reference.get('enabled', False):
            assert reference.get('windowSeconds', 180) > 0, path
    if 'telemetry' in obj and obj['telemetry'].get('enabled', True):
        telemetry = obj['telemetry']
        assert 1 <= telemetry.get('port', 9880) <= 65535, path
        assert 0 < telemetry.get('rateHz', 20) <= 240, path
        assert telemetry.get('port', 9880) not in [rig['zmqPort'] for rig in obj['configs']], path
    if 'configs' in obj:
        target = obj.get('targetFrameRate', 120)
        assert target == -1 or target > 0, path
        assert 0 <= obj.get('vSyncCount', 0) <= 4, path
        ids = [rig['vrId'] for rig in obj['configs']]
        assert len(ids) == len(set(ids)), path
        for rig in obj['configs']:
            assert rig['sphereDiameter'] > 0, path
            assert set(rig['displayOrder']) <= set('RBLFUD'), path
    if 'stimuli' in obj:
        assert obj['stimuli'], path
        for stimulus in obj['stimuli']:
            assert stimulus['duration'] > 0 and stimulus['frequency'] > 0, path
            assert 0 <= stimulus['contrast'] <= 1 and 0 <= stimulus['dutyCycle'] <= 1, path
            assert stimulus['rotationAxis'] in ['Yaw', 'Pitch', 'Roll'], path
            if 'waveform' in stimulus and stimulus['waveform'] is not None:
                assert stimulus['waveform'] in ['Sine', 'Square', 'Sawtooth', 'Checkerboard', 'RandomDots'], path
            if 'contrastCurve' in stimulus and stimulus['contrastCurve'] is not None:
                assert stimulus['contrastCurve'] in ['linear', 'legacy'], path
            if 'resetPhase' in stimulus:
                assert isinstance(stimulus['resetPhase'], bool), path
    if obj.get('objects') is not None:
        for scene_obj in obj['objects']:
            if scene_obj.get('targetSizeMeters') is not None:
                assert isinstance(scene_obj['targetSizeMeters'], (int, float)) and not isinstance(scene_obj['targetSizeMeters'], bool) and scene_obj['targetSizeMeters'] > 0, path
            if 'enableCollider' in scene_obj and scene_obj['enableCollider'] is not None:
                assert isinstance(scene_obj['enableCollider'], bool), path
    if obj.get('vrConfigs') is not None:
        indexes = [vr['vrIndex'] for vr in obj['vrConfigs']]
        assert all(isinstance(index, int) and not isinstance(index, bool) and index >= 1 for index in indexes), path
        assert len(indexes) == len(set(indexes)), path
        assert all(vr.get('watchIndex') is None or vr['watchIndex'] >= 1 for vr in obj['vrConfigs']), path
    if 'aglHeight' in obj:
        assert obj['aglHeight'] >= 0 and obj['windSpeed'] >= 0, path
    if 'autopilotSpeed' in obj:
        assert isinstance(obj.get('autopilotEnabled', False), bool), path
        assert obj['autopilotSpeed'] >= 0, path
    if 'agentVisual' in obj:
        assert obj['agentVisual'] in ['ScenePrefab', 'Bogong'], path
    if 'dimension' in obj:
        assert obj['dimension'] in ['2D', '3D'], path
    if 'directionDistribution' in obj:
        assert obj['directionDistribution'] in ['Legacy', 'VonMises'], path
    if obj.get('headingReferenceId'):
        assert obj.get('useHeadingReference') is True, path
    if 'density' in obj and obj['density'] is not None:
        assert obj['density'] >= 0, path
    if 'locustSpeedStdDev' in obj:
        assert obj['locustSpeedStdDev'] >= 0, path
    for name in ['agentCount', 'agentSpeed', 'agentSpeedStdDev', 'locoSpeed']:
        if obj.get(name) is not None:
            assert isinstance(obj[name], (int, float)) and not isinstance(obj[name], bool) and math.isfinite(obj[name]) and obj[name] >= 0, path
            if name == 'agentCount':
                assert isinstance(obj[name], int), path
    if 'volumeHalfExtentMetres' in obj and obj['volumeHalfExtentMetres'] is not None:
        assert obj['volumeHalfExtentMetres'] > 0, path
    if 'preserveBoundaryOvershoot' in obj:
        assert isinstance(obj['preserveBoundaryOvershoot'], bool), path
    if 'spawnVolumeSize' in obj:
        size = obj['spawnVolumeSize']
        assert size is None or all(size[key] > 0 for key in ['x', 'y', 'z']), path
    if 'bogongVisual' in obj:
        visual = obj['bogongVisual']
        assert visual['sizeMode'] in ['World', 'Angular'], path
        assert visual['size'] > 0 and visual['angularSizeDegrees'] > 0, path
        assert 0 <= visual['metallic'] <= 1 and 0 <= visual['smoothness'] <= 1, path
        assert visual['flickerFrequencyHz'] >= 0 and 0 <= visual['flickerDutyCycle'] <= 1, path
        assert visual.get('shape', 'Dot') in ['Dot', 'Moth'], path
        if visual.get('shape') == 'Moth':
            assert all(visual.get(k, 1) > 0 for k in ['bodyLengthMetres', 'bodyDiameterMetres', 'wingSpanMetres']), path
            assert visual.get('flapFrequencyHz', 30) >= 0 and 0 <= visual.get('wingOpacity', .25) <= 1, path
    if 'nightSky' in obj:
        sky = obj['nightSky']
        assert -90 <= sky.get('latitude', 47.6896) <= 90, path
        assert -180 <= sky.get('longitude', 9.1881) <= 180, path
        assert 1 <= sky.get('updateIntervalMinutes', 30) <= 60, path
        assert sky.get('imageWidth', 4096) in [1024, 2048, 4096], path
        if sky.get('horizonMaskDegrees') is not None:
            assert -90 <= sky['horizonMaskDegrees'] <= 90, path

paths = sorted(list(TEMPLATES.glob('*.json')) + list((SA / 'Examples').rglob('*.json')))
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--exclude', action='append', default=[], metavar='STREAMING_ASSETS_PATH',
                    help='Explicitly omit a locally edited example from schema validation; other wiring/archive checks still run.')
options = parser.parse_args()
excluded = {SA / path for path in options.exclude}
assert excluded <= set(paths), ('Unknown exclusion', excluded - set(paths))
paths = [path for path in paths if path not in excluded]
if excluded:
    print('Explicitly excluded from schema checks: ' + ', '.join(str(path.relative_to(SA)) for path in sorted(excluded)))
count = len(paths)
for path in paths:
    validate(json.loads(path.read_text()), path)

# Historical Swarm scene names remain valid aliases for Kannadi population mode.
for sequence_path in [SA / 'sequenceConfig.json', SA / 'Kannadi' / 'sequenceConfig.json']:
    if not sequence_path.is_file():
        continue
    sequence = json.loads(sequence_path.read_text())
    for step in sequence.get('sequences', []):
        for key in ('configFile', 'design'):
            reference = step.get('parameters', {}).get(key)
            if reference:
                assert (SA / reference).is_file() or (SA / 'Archive/Legacy' / reference).is_file() or (ROOT / 'tests/fixtures/legacy-configs/Legacy' / reference).is_file(), (sequence_path, reference)
        params = step.get('parameters', {})
        is_swarm = step.get('sceneName') == 'Swarm' or (step.get('sceneName') == 'Kannadi' and params.get('populationMode') == 'Swarm')
        if not is_swarm:
            continue
        assert params.get('configFile'), (sequence_path, 'Swarm configFile')
        assert (SA / params['configFile']).is_file(), (sequence_path, params['configFile'])
        assert not any(key in params for key in ['numberOfLocusts', 'spawnAreaSize', 'mu', 'kappa', 'locustSpeed']), (sequence_path, 'legacy inline Swarm setting')

# New controls must not quietly fall back to legacy calls in project-owned runtime code.
for path in (ROOT / 'Assets/Scripts').rglob('*.cs'):
    code = '\n'.join(line.split('//')[0] for line in path.read_text().splitlines())
    assert not re.search(r'(?<!\w)Input\.(GetKey|GetAxis|GetMouseButton|mousePosition)', code), path

print(f'PASS: {count} JSON templates/examples, scene/file references, ranges and Input System migration')

# The archive preserves original contents, including historical invalid/unsupported configs.
manifest = json.loads((ROOT / 'docs/config-archive-manifest.json').read_text())
for record in manifest['archived']:
    archived = ROOT / record['archive'] if record['archive'].startswith('tests/') else SA / record['archive']
    assert archived.is_file(), archived
    assert hashlib.sha256(archived.read_bytes()).hexdigest() == record['sha256'], archived
    if record['operation'] == 'move':
        assert not (SA / record['original']).exists(), record['original']
for path, digest in manifest['preservedSha256'].items():
    # Active hardware and selected experiments can change; the manifest records their historical snapshot.
    # Keep the explicitly preserved Kannadi recipes byte-for-byte.
    if path in ('Assets/StreamingAssets/system_config.json', 'Assets/StreamingAssets/sequenceConfig.json'):
        continue
    assert (ROOT / path).is_file(), path
    assert hashlib.sha256((ROOT / path).read_bytes()).hexdigest() == digest, path
assert {p.name for p in SA.glob('*.json')} <= {'system_config.json', 'sequenceConfig.json'}
print(f"PASS: {len(manifest['archived'])} archived file hashes and preserved Kannadi recipes")

for record in manifest.get('otherArchives', []):
    target = ROOT / record['archive']
    assert target.is_file() and hashlib.sha256(target.read_bytes()).hexdigest() == record['sha256'], target
    assert not (ROOT / record['original']).exists(), record['original']
print(f"PASS: {len(manifest.get('otherArchives', []))} earlier locust inputs consolidated into archive")
