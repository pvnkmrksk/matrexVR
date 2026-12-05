#!/usr/bin/env python3
"""Build a pinned source revision in an isolated project and package desktop players.

Example: python3 tools/build_release.py --ref v0.3.0 --version 0.3.0 --platform all
Requires an activated matching Unity Editor and the selected Mono build modules.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform as host_platform
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
TARGETS = {
    'macOS': ('StandaloneOSX', 'OSXUniversal', 'MATREX VR.app'),
    'Windows': ('StandaloneWindows64', 'Win64', 'MATREX VR.exe'),
    'Linux': ('StandaloneLinux64', 'Linux64', 'MATREX VR.x86_64'),
}
MCP_SOURCE_FILES = ('tools/matrex_control_mcp.py', 'tools/matrex_control_mcp.py.lock')
RUN_DATA_GUIDE = 'Assets/StreamingAssets/RunData_README.md'
LINUX_LAUNCHER = 'tools/Open MATREX VR.sh'
LINUX_STARTUP = ('tools/linux_startup/launch.c', 'tools/linux_startup/launch.sh')

def git(*args):
    return subprocess.check_output(['git', *args], cwd=ROOT)


def revision_tracked_files(revision, *paths):
    probe = subprocess.run(['git', 'cat-file', '-e', revision + '^{commit}'],
                           cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    if probe.returncode != 0:
        return set()
    return set(git('ls-tree', '-r', '--name-only', revision, '--', *paths).decode().splitlines())

def prepare(ref, project):
    project.mkdir(parents=True, exist_ok=False)
    tracked = set(git('ls-tree', '-r', '--name-only', ref).decode().splitlines())
    if sys.platform == 'darwin':
        for folder in ('Assets', 'Packages', 'ProjectSettings'):
            subprocess.run(['cp', '-cR', str(ROOT / folder), str(project / folder)], check=True)
            for current, dirs, files in os.walk(project / folder, topdown=False):
                for name in files:
                    p = Path(current) / name
                    if p.relative_to(project).as_posix() not in tracked:
                        p.unlink()
                for name in dirs:
                    p = Path(current) / name
                    if not any(p.iterdir()):
                        p.rmdir()
        changed = [p for p in git('diff', '--no-renames', '--name-only', ref, '--', 'Assets', 'Packages', 'ProjectSettings').decode().splitlines() if p in tracked]
        for name in changed:
            p = project / name
            p.parent.mkdir(parents=True, exist_ok=True)
            if p.is_file():
                p.unlink()
        paths = changed
    else:
        paths = ['Assets', 'Packages', 'ProjectSettings']
    if paths:
        archive = subprocess.Popen(['git', 'archive', ref, '--', *paths], cwd=ROOT, stdout=subprocess.PIPE)
        try:
            subprocess.run(['tar', '-x', '-C', str(project)], stdin=archive.stdout, check=True)
        finally:
            archive.stdout.close()
        if archive.wait() != 0:
            raise RuntimeError('Could not extract pinned source revision')
    # The builder is intentionally injected into old tags without changing their source history.
    shutil.copy2(ROOT / 'Assets/Editor/MatrexReleaseBuilder.cs', project / 'Assets/Editor/MatrexReleaseBuilder.cs')
    assets = project / 'Assets/StreamingAssets'
    shutil.copy2(assets / 'Templates/system_config.template.json', assets / 'system_config.json')
    if sys.platform == 'darwin' and (ROOT / 'Library').is_dir():
        subprocess.run(['cp', '-cR', str(ROOT / 'Library'), str(project / 'Library')], check=True)
    (project / 'SOURCE-REVISION.txt').write_text(git('rev-parse', ref).decode())
    try:
        import build_identity
    except ModuleNotFoundError:
        from tools import build_identity
    build_identity.write(project, git('rev-parse', ref).decode().strip(), 'pinned-git-snapshot')

def validate_local_payload_options(platform, with_companions, with_dashboard,
                                   local_native_camera_fix, local_dashboard_archive,
                                   verified_native_binary=None, native_binary_provenance=None):
    """Reject unsupported opt-ins before preparing a project or invoking Unity."""
    if (verified_native_binary is None) != (native_binary_provenance is None):
        raise ValueError('--verified-native-binary and --native-binary-provenance must be supplied together')
    if verified_native_binary is not None and not local_native_camera_fix:
        raise ValueError('Verified native reuse requires --local-native-camera-fix')
    if (local_native_camera_fix or local_dashboard_archive) and platform not in ('macOS', 'all'):
        raise ValueError('Local payload corrections apply only to macOS (or --platform all)')
    if local_native_camera_fix:
        if not with_companions:
            raise ValueError('--local-native-camera-fix requires bundled companions')
        if sys.platform != 'darwin' or host_platform.machine() != 'arm64':
            raise ValueError('The reviewed native camera correction can be built only on Mac arm64')
        import build_local_rekkefly
        lock, _ = build_local_rekkefly.load_lock()  # Verify the reviewed patch before any expensive build.
        if verified_native_binary is not None:
            build_local_rekkefly.verified_binary(Path(verified_native_binary), Path(native_binary_provenance), lock)
    if local_dashboard_archive:
        if not with_dashboard:
            raise ValueError('--local-dashboard-archive requires the bundled dashboard')
        import companion_bundles
        import stage_local_dashboard
        lock = json.loads(stage_local_dashboard.LOCAL_LOCK.read_text())
        if companion_bundles.digest(Path(local_dashboard_archive)) != lock['archiveSha256']:
            raise ValueError('Local dashboard archive differs from its reviewed lock')


def stage_mcp_adapter(stage, platform, revision):
    """Bundle the adapter from the player's pinned Git revision, never local edits.

    Historical releases without MCP remain reproducible without adding a new
    endpoint or mismatched current adapter to an old player.
    """
    tracked = revision_tracked_files(revision, *MCP_SOURCE_FILES)
    if not tracked:
        return None
    if tracked != set(MCP_SOURCE_FILES):
        raise RuntimeError('Pinned MCP adapter is incomplete; both script and dependency lock are required')
    payloads = {source: git('show', revision + ':' + source) for source in MCP_SOURCE_FILES}
    target = stage / 'MATREX VR.app/Contents/Resources/MCP' if platform == 'macOS' else stage / 'MCP'
    target.mkdir(parents=True, exist_ok=True)
    files = []
    for source, payload in payloads.items():
        destination = target / Path(source).name
        destination.write_bytes(payload)
        files.append(dict(path=destination.relative_to(stage).as_posix(), sourcePath=source,
                          sha256=hashlib.sha256(payload).hexdigest()))
    return dict(sourceRevision=revision, transport='stdio', enabledByDefault=False, files=files)


def stage_desktop_entrypoints(stage, platform, revision, project):
    """Ship the pinned data guide and, on Linux, the portable launcher."""
    guide = project / RUN_DATA_GUIDE
    payloads = [('RUN-DATA.md', guide.read_bytes(), 0o644)] if guide.is_file() else []
    if platform == 'Linux' and revision_tracked_files(revision, LINUX_LAUNCHER):
        payloads.append(('Open MATREX VR.sh', git('show', revision + ':' + LINUX_LAUNCHER), 0o755))
    for name, payload, mode in payloads:
        destination = stage / name
        destination.write_bytes(payload)
        destination.chmod(mode)
    return [dict(path=name, sha256=hashlib.sha256(payload).hexdigest()) for name, payload, _ in payloads]


def stage_linux_startup(stage, revision):
    """Replace the package's click target with a native launcher built from the pinned source."""
    if not revision_tracked_files(revision, LINUX_STARTUP[0]):
        return []
    source, script = (git('show', revision + ':' + name) for name in LINUX_STARTUP)
    entry = stage / TARGETS['Linux'][2]
    engine = stage / 'MATREX VR.player'
    bootstrap = stage / '.matrex-startup'
    if host_platform.system() == 'Linux' and host_platform.machine() == 'x86_64':
        cc = ['cc']
    elif zig := shutil.which('zig'):
        cc = [zig, 'cc', '-target', 'x86_64-linux-musl']
    else:
        raise RuntimeError('Building the Linux launcher from another OS requires Zig on PATH.')
    with tempfile.TemporaryDirectory() as temporary:
        code = Path(temporary) / 'launch.c'
        binary = Path(temporary) / 'launcher'
        code.write_bytes(source)
        subprocess.run(cc + ['-Os', '-Wall', '-Wextra', '-Werror', '-static', '-fno-pie', '-no-pie',
                             '-s', str(code), '-o', str(binary)], check=True)
        entry.rename(engine)
        shutil.copyfile(binary, entry)
    bootstrap.write_bytes(script)
    entry.chmod(0o755)
    bootstrap.chmod(0o644)
    return [
        dict(path=entry.name, sha256=hashlib.sha256(entry.read_bytes()).hexdigest(),
             sourcePath=LINUX_STARTUP[0], sourceSha256=hashlib.sha256(source).hexdigest()),
        dict(path=bootstrap.name, sha256=hashlib.sha256(script).hexdigest(), sourcePath=LINUX_STARTUP[1]),
    ]


def package(build, output, version, platform, revision, project, quickstart, with_companions=False, with_dashboard=True,
            local_native_camera_fix=False, local_dashboard_archive=None,
            verified_native_binary=None, native_binary_provenance=None):
    label = 'macOS-universal' if platform == 'macOS' else platform
    name = f'MATREX-VR-{version}-{label}'
    stage = output / name
    stage.mkdir(parents=True, exist_ok=False)
    for p in build.iterdir():
        if 'DoNotShip' in p.name or p.suffix in ('.pdb', '.mdb'):
            continue
        if p.is_dir():
            shutil.copytree(p, stage / p.name, symlinks=True)
        else:
            shutil.copy2(p, stage / p.name)
    for p in stage.rglob('RunData'):
        if p.is_dir():
            shutil.rmtree(p)
    if platform == 'Linux':
        (stage / 'MATREX VR.x86_64').chmod(0o755)
    desktop_files = stage_desktop_entrypoints(stage, platform, revision, project)
    if platform == "Linux":
        desktop_files.extend(stage_linux_startup(stage, revision))
    mcp_adapter = stage_mcp_adapter(stage, platform, revision)
    companion_root = stage / 'MATREX VR.app' / 'Contents' / 'Companions' if platform == 'macOS' else stage / 'Companions'
    companion_catalog = {}
    if with_companions:
        # Install/download during packaging only. Runtime is fully offline and reuses
        # stable per-user app identities rather than extracting a new copy per Start.
        import companion_bundles
        platforms = ['macos-arm64', 'macos-x64'] if platform == 'macOS' else ['windows-x64' if platform == 'Windows' else 'linux-x64']
        companion_bundles.stage(platforms, companion_root, ROOT / '.release-work/companion-cache')
        if local_native_camera_fix and platform == 'macOS':
            # Reuse the reviewed source/toolchain cache. The helper preserves the
            # official Intel entry, signs its new arm64 app and updates the catalog.
            native_args = ['--verified-binary', str(verified_native_binary), '--binary-provenance', str(native_binary_provenance)] if verified_native_binary is not None else []
            subprocess.run([sys.executable, str(ROOT / 'tools/build_local_rekkefly.py'),
                            '--companions', str(companion_root), *native_args], check=True)
        companion_catalog = json.loads((companion_root / 'catalog.json').read_text())
        if local_native_camera_fix and platform == 'macOS' and not companion_catalog.get('localNativeCorrection'):
            raise RuntimeError('The requested local native correction is absent from the staged catalog')
    dashboard_entries = []
    if with_dashboard:
        import stage_local_dashboard
        platforms = stage_local_dashboard.platforms_for_target(platform)
        if local_dashboard_archive and platform == 'macOS':
            # Never stage the older official arm64 archive over the accepted local
            # build. Keep the official Intel package and its own provenance.
            platforms.remove('macos-arm64')
        dashboard_entries = stage_local_dashboard.stage(platforms, companion_root, ROOT / '.release-work/dashboard-cache')
        if local_dashboard_archive and platform == 'macOS':
            dashboard_entries.append(stage_local_dashboard.stage_local(local_dashboard_archive, companion_root))
    if (with_companions or with_dashboard or mcp_adapter) and platform == 'macOS' and sys.platform == 'darwin':
        # Seal the parent after all payloads are embedded. Nested native app
        # signatures and their catalog digests remain unchanged.
        subprocess.run(['/usr/bin/codesign', '--force', '--sign', '-', '--timestamp=none', str(stage / 'MATREX VR.app')], check=True)
    shutil.copy2(quickstart, stage / 'START-HERE.txt')
    for relative in ('Assets/ThirdParty/AstronomyEngine/LICENSE.txt', 'Assets/Resources/NightSky/source.txt',
                     'Assets/ThirdParty/Inter/LICENSE.txt', 'Assets/StreamingAssets/ThirdPartyNotices/Lucide.txt'):
        source = project / relative
        if source.exists():
            target = stage / 'ThirdPartyNotices' / source.parent.name / source.name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, target)
    report = json.loads((build / 'build-report.json').read_text())
    if report['result'] != 'Succeeded' or report['errors']:
        raise RuntimeError('Refusing to package an unsuccessful Unity build')
    manifest = dict(version=version, sourceRevision=revision, unityVersion='6000.3.16f1', platform=label,
                    publicSystemTemplate=True, companionsBundled=with_companions, dashboardBundled=with_dashboard,
                    mcpBundled=mcp_adapter is not None, mcpAdapter=mcp_adapter, desktopFiles=desktop_files,
                    companionCatalogId=companion_catalog.get('catalogId'), companionPackages=companion_catalog.get('entries', []),
                    localNativeCameraCorrection=companion_catalog.get('localNativeCorrection'), dashboardPackages=dashboard_entries,
                    builderSha256=hashlib.sha256((ROOT / 'Assets/Editor/MatrexReleaseBuilder.cs').read_bytes()).hexdigest(),
                    packagingScriptSha256=hashlib.sha256(Path(__file__).read_bytes()).hexdigest(),
                    quickstartSha256=hashlib.sha256(Path(quickstart).read_bytes()).hexdigest(), build=report)
    (stage / 'release-manifest.json').write_text(json.dumps(manifest, indent=2) + '\n')
    archive = output / (name + '.zip')
    if platform == 'macOS' and sys.platform == 'darwin':
        subprocess.run(['/usr/bin/ditto', '-c', '-k', '--sequesterRsrc', '--keepParent', str(stage), str(archive)], check=True)
    else:
        with zipfile.ZipFile(archive, 'x', zipfile.ZIP_DEFLATED) as z:
            for p in stage.rglob('*'):
                if p.is_symlink():
                    info = zipfile.ZipInfo(p.relative_to(output).as_posix())
                    info.create_system = 3
                    info.external_attr = 0o120777 << 16
                    z.writestr(info, os.readlink(p))
                elif p.is_file():
                    z.write(p, p.relative_to(output))
    with zipfile.ZipFile(archive) as z:
        if z.testzip():
            raise RuntimeError('ZIP integrity failure')
        if any('/RunData/' in n or 'DoNotShip' in n for n in z.namelist()):
            raise RuntimeError('Recording/debug files found in public archive')
    digest = hashlib.sha256()
    with archive.open('rb') as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b''):
            digest.update(chunk)
    Path(str(archive) + '.sha256').write_text(digest.hexdigest() + '  ' + archive.name + '\n')
    print(archive, flush=True)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--ref', default='HEAD')
    parser.add_argument('--version', required=True)
    parser.add_argument('--platform', choices=[*TARGETS, 'all'], default='all')
    trackers = parser.add_mutually_exclusive_group()
    trackers.add_argument('--with-companions', action='store_true', help='Reproduce historical builds with pinned tracker payloads')
    trackers.add_argument('--without-companions', action='store_true', help=argparse.SUPPRESS)
    parser.add_argument('--without-dashboard', action='store_true', help='Advanced/source-only build: omit the pinned offline dashboard package')
    parser.add_argument('--local-native-camera-fix', action='store_true',
                        help='Opt in to the reviewed local Mac arm64 Rekkefly correction; other platforms keep official packages')
    parser.add_argument('--local-dashboard-archive', type=Path,
                        help='Opt in to the reviewed local Mac arm64 dashboard ZIP; other platforms keep official packages')
    parser.add_argument('--verified-native-binary', type=Path,
                        help='Reuse a previously built unsigned Mac correction after verifying its matching provenance; requires --local-native-camera-fix')
    parser.add_argument('--native-binary-provenance', type=Path,
                        help='Matching MATREX-NATIVE-PROVENANCE.json for --verified-native-binary')
    parser.add_argument('--unity', type=Path)
    parser.add_argument('--workspace', type=Path)
    parser.add_argument('--quickstart', type=Path, default=ROOT / 'docs/release-quickstart.txt')
    args = parser.parse_args()
    if not re.fullmatch(r'\d+\.\d+\.\d+(?:-[A-Za-z0-9.-]+)?', args.version):
        parser.error('--version must be a semantic version such as 0.3.0')
    try:
        validate_local_payload_options(args.platform, args.with_companions, not args.without_dashboard,
                                       args.local_native_camera_fix, args.local_dashboard_archive,
                                       args.verified_native_binary, args.native_binary_provenance)
    except (ValueError, OSError) as error:
        parser.error(str(error))
    revision = git('rev-parse', '--verify', args.ref + '^{commit}').decode().strip()
    editor = args.unity or Path('/Applications/Unity/Hub/Editor/6000.3.16f1/Unity.app/Contents/MacOS/Unity')
    if not editor.is_file() or not args.quickstart.is_file():
        parser.error('Supply an installed --unity Editor and an existing --quickstart text file')
    workspace = (args.workspace or ROOT / '.release-work' / ('release-' + args.version)).resolve()
    workspace.mkdir(parents=True, exist_ok=False)
    project = workspace / 'project'
    prepare(revision, project)
    for platform in (TARGETS if args.platform == 'all' else [args.platform]):
        target, switch, executable = TARGETS[platform]
        build = workspace / 'build' / platform
        build.mkdir(parents=True)
        log = workspace / (platform + '.log')
        editor_args = [str(editor), '-batchmode', '-nographics', '-quit', '-projectPath', str(project), '-buildTarget', switch]
        # Linux imports a different stock locomotion dependency hash. Refresh
        # only the derived walk-cycle asset in this disposable pinned project.
        if platform == 'Linux' and (project / 'Assets/Editor/StockLocustClipBake.cs').is_file():
            subprocess.run(editor_args + ['-executeMethod', 'StockLocustClipBake.Bake',
                                          '-logFile', str(workspace / 'Linux-locust-bake.log')], check=True)
        subprocess.run(editor_args + ['-executeMethod', 'MatrexReleaseBuilder.Build', '-releaseVersion', args.version,
                                      '-releaseTarget', target, '-releaseOutput', str(build / executable),
                                      '-logFile', str(log)], check=True)
        package(build, workspace, args.version, platform, revision, project, args.quickstart,
                with_companions=args.with_companions, with_dashboard=not args.without_dashboard,
                local_native_camera_fix=args.local_native_camera_fix, local_dashboard_archive=args.local_dashboard_archive,
                verified_native_binary=args.verified_native_binary, native_binary_provenance=args.native_binary_provenance)

if __name__ == '__main__':
    main()
