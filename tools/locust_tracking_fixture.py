"""Local simulated trackers for the Vincent native player checks."""

import json
import shutil
import subprocess
import time
from pathlib import Path


def start_tracking_fixture(directory, rigs, player, motion='yaw', base_port=30000):
    repo = Path(__file__).resolve().parents[1]
    mono = Path('/Applications/Unity/Hub/Editor/6000.3.16f1/Unity.app/Contents/Resources/Scripting/MonoBleedingEdge')
    prepared = directory/'fixture-bin'
    prepared.mkdir()
    managed = Path(player).resolve().parents[1]/'Resources/Data/Managed'
    for name in ('NetMQ.dll', 'AsyncIO.dll', 'NaCl.dll', 'System.Memory.dll', 'System.Buffers.dll',
                 'System.Runtime.CompilerServices.Unsafe.dll', 'System.Numerics.Vectors.dll',
                 'System.Threading.Tasks.Extensions.dll'):
        dll = managed/name
        if dll.is_file():
            shutil.copy2(dll, prepared/name)
    executable = prepared/'Publisher.exe'
    subprocess.run([str(mono/'bin/mono'),str(mono/'lib/mono/4.5/csc.exe'),'-nologo','-langversion:latest','-out:'+str(executable),
                    '-r:'+str(prepared/'NetMQ.dll'),'-r:'+str(prepared/'AsyncIO.dll'),str(repo/'tools/tracking_fixture/Publisher.cs')],check=True)
    folder = directory/'tracking-input'
    folder.mkdir()
    log = (folder/'publisher.log').open('w')
    command = [str(mono/'bin/mono'),str(executable),str(folder),str(rigs),'120']
    if motion != 'yaw' or base_port != 30000:command.append(motion)
    if base_port != 30000:command.append(str(base_port))
    (folder/'command.json').write_text(json.dumps(command,indent=2)+'\n')
    process = subprocess.Popen(command,stdin=subprocess.PIPE,stdout=log,stderr=subprocess.STDOUT,text=True)
    deadline=time.monotonic()+15
    while not (folder/'ready.json').exists():
        if process.poll() is not None or time.monotonic()>deadline:
            if process.poll() is None:process.terminate();process.wait(timeout=10)
            log.close()
            raise RuntimeError('Synthetic NetMQ publisher did not become ready; inspect '+str(folder/'publisher.log'))
        time.sleep(.05)
    return process,log,folder


def stop_tracking_fixture(fixture):
    if fixture is None:return
    process,log,folder=fixture
    try:
        if process.poll() is None:
            process.stdin.write('stop\n');process.stdin.flush();process.stdin.close()
            try:process.wait(timeout=10)
            except subprocess.TimeoutExpired:process.terminate();process.wait(timeout=10)
        if process.returncode or not (folder/'results.json').exists():
            raise RuntimeError('Synthetic publisher failed to stop cleanly; inspect '+str(folder/'publisher.log'))
    finally:log.close()
