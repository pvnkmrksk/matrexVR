#!/usr/bin/env python3
"""Open and seek an immutable saved run in its creating standalone build.

Uses MATREX's existing opt-in local control mailbox. No tracker or acquisition is
started. This verifies native replay loading, forward/reverse seek, recorded rig
selection and complete source-folder/ZIP immutability; rendered pixels are covered
by the separate creating-player RGB comparison, not this fresh-process audit.
"""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import time

from matrex_control_mcp import Mailbox


def sha(path):
    digest = hashlib.sha256()
    with path.open('rb') as source:
        for block in iter(lambda: source.read(1024 * 1024), b''):
            digest.update(block)
    return digest.hexdigest()


def source_hashes(directory):
    result = {str(path.relative_to(directory)): sha(path) for path in directory.rglob('*') if path.is_file()}
    archive = directory.with_suffix(directory.suffix + '.zip')
    if archive.is_file():
        result['../' + archive.name] = sha(archive)
    return result


def presentation_seeks(directory):
    """Address each presentation using the same elapsed pose clock as the native player."""
    bounds = {}
    origin = None
    for path in directory.glob('*.csv'):
        with path.open(newline='', encoding='utf-8-sig') as source:
            reader = csv.DictReader(source)
            if not {'monotonicTime', 'presentationId', 'GameObjectPosX'}.issubset(reader.fieldnames or []):
                continue
            for row in reader:
                time_value = float(row['monotonicTime'])
                origin = time_value if origin is None else min(origin, time_value)
                key = row['presentationId']
                first, last = bounds.get(key, (time_value, time_value))
                bounds[key] = (min(first, time_value), max(last, time_value))
    with (directory / 'presentations.jsonl').open(encoding='utf-8-sig') as stream:
        presentations = [json.loads(line) for line in stream if line.strip()]
    targets = []
    for item in presentations:
        first, last = bounds[item['id']]
        # A small offset from the first recorded frame exercises the newly installed phase.
        targets.append(dict(seconds=first - origin + min(.25, (last - first) / 2), phase=item['phase'],
                            authoredRow=item['authoredRow'], presentationId=item['id']))
    if not targets:
        raise ValueError('No phased presentation with a recorded pose clock')
    return targets + targets[-2::-1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--app', type=Path, required=True)
    parser.add_argument('--recording', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--rigs', type=int, default=16)
    parser.add_argument('--every-presentation', action='store_true',
                        help='Seek each presentation in order, then reverse to the first, using recorded phase times')
    parser.add_argument('--opposite-rendering-preferences', action='store_true', help='Use current public Engine/native-batching-off preferences; archived source descriptors must still reconstruct recorded grouping')
    args = parser.parse_args()
    app, recording, output = args.app.resolve(), args.recording.resolve(), args.output.resolve()
    if not recording.is_dir() or not 1 <= args.rigs <= 16:
        parser.error('Use an existing complete recording and 1–16 expected rigs')
    if output.exists():
        parser.error('Choose a new output directory; existing audit evidence is never replaced')
    output.mkdir(parents=True)
    preferences = None
    if args.opposite_rendering_preferences:
        template = app / 'Contents/Resources/Data/StreamingAssets/Templates/system_config.template.json'
        settings = json.loads(template.read_text())
        settings.update(framePacing='Engine', nativeSkinBatching=False, targetFrameRate=60, vSyncCount=0)
        path = output / 'Config/system_config.json'
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(settings, indent=2) + '\n')
        preferences = dict(path=str(path), sha256=sha(path), framePacing='Engine', nativeSkinBatching=False, targetFrameRate=60, vSyncCount=0)
    executable = next(path for path in (app / 'Contents/MacOS').iterdir() if path.is_file()) if app.suffix == '.app' else app
    before = source_hashes(recording)
    commands, snapshots = [], []
    report = dict(scope=__doc__.strip(), app=str(app), recording=str(recording), expectedRigs=args.rigs,
                  executableSha256=sha(executable), sourceHashesBefore=before, commands=commands, snapshots=snapshots, failure=None,
                  currentRenderingPreferences=preferences, noRendererOrPacerOverrideFlags=True)
    command = [str(executable), '--control-dir', str(output / 'Control'), '--config-dir', str(output / 'Config'),
               '--data-dir', str(output / 'RunData'), '-configure', '-screen-fullscreen', '0',
               '-screen-width', '1920', '-screen-height', '1080', '-logFile', str(output / 'player.log')]
    (output / 'command.json').write_text(json.dumps(command, indent=2) + '\n')
    with (output / 'launcher.log').open('w') as log:
        process = subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT)
        try:
            deadline = time.monotonic() + 90
            while not (output / 'Control/endpoint.json').is_file():
                if process.poll() is not None or time.monotonic() > deadline:
                    raise RuntimeError('Standalone control endpoint did not become available')
                time.sleep(.1)
            mailbox = Mailbox(output / 'Control', timeout=15)

            def call(method, arguments=None):
                started = time.monotonic()
                reply = mailbox.call(method, arguments or {})
                commands.append(dict(method=method, arguments=arguments or {}, milliseconds=(time.monotonic() - started) * 1000, response=reply))
                if not reply.get('ok'):
                    raise RuntimeError(f'{method}: {reply.get("error")}')
                return reply['result']

            def ready():
                deadline = time.monotonic() + 120
                settled_since = None
                while True:
                    status = call('status')
                    if status.get('replayError'):
                        raise RuntimeError('Native replay fidelity error: ' + status['replayError'])
                    if status.get('replayReady') and not status.get('replayLoading'):
                        # Archive loading can finish a frame before the first
                        # environment/model reconstruction begins. Observe a
                        # settled interval rather than that transient gap.
                        if settled_since is None:
                            settled_since = time.monotonic()
                        if time.monotonic() - settled_since >= .4:
                            snapshots.append(status)
                            return status
                    else:
                        settled_since = None
                    if process.poll() is not None or time.monotonic() > deadline:
                        raise RuntimeError('Native replay did not finish loading/seeking')
                    time.sleep(.2)

            call('replay_open', dict(directory=str(recording)))
            state = ready()
            call('replay_play', dict(playing=False))
            call('replay_options', dict(jsonText=json.dumps(dict(loop=False))))
            duration = float(state['replayDuration'])
            if duration <= 0:
                raise RuntimeError('Saved run has no positive recorded duration')
            targets = [min(1, duration / 4), duration / 2, max(0, duration - .25), min(1, duration / 4)]
            if args.every_presentation:
                schedule = presentation_seeks(recording)
                report['presentationSeeks'] = schedule
                targets = [item['seconds'] for item in schedule]
            for target in targets:
                call('replay_seek', dict(seconds=target))
                state = ready()
                if abs(float(state['replayTime']) - target) > .1:
                    raise RuntimeError('Paused native replay did not remain at the requested seek time')
                for rig in sorted({1, max(1, args.rigs // 2), args.rigs}):
                    call('replay_view', dict(vrId='VR' + str(rig)))
                call('replay_play', dict(playing=False))
            call('replay_play', dict(playing=True))
            time.sleep(.3)
            call('replay_play', dict(playing=False))
            snapshots.append(call('status'))
            if snapshots[-1].get('replayError'):
                raise RuntimeError('Native replay failed during resumed playback')
            report['duration'] = duration
            report['selectedRigs'] = ['VR' + str(rig) for rig in sorted({1, max(1, args.rigs // 2), args.rigs})]
            report['seekSeconds'] = targets
            call('stop')
        except Exception as error:
            report['failure'] = str(error)
        finally:
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=20)
                except subprocess.TimeoutExpired:
                    process.kill(); process.wait(timeout=10)
            report['exitCodeAfterOwnedProcessStop'] = process.returncode
    after = source_hashes(recording)
    report['sourceHashesAfter'] = after
    report['sourceBytesUnchanged'] = before == after
    report['playerLogSha256'] = sha(output / 'player.log') if (output / 'player.log').is_file() else None
    report['sourceFileCountIncludingZip'] = len(before)
    if before != after:
        report['failure'] = (report['failure'] + '; ' if report['failure'] else '') + 'Original source-folder or ZIP bytes changed'
    (output / 'results.json').write_text(json.dumps(report, indent=2) + '\n')
    print(json.dumps({key: report.get(key) for key in ('failure', 'duration', 'selectedRigs', 'seekSeconds', 'sourceBytesUnchanged')}, indent=2))
    if report['failure']:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
