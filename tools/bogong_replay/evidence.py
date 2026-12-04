"""Read-only input resolution for the archived Bogong flight renderings."""

from dataclasses import dataclass
import argparse
import csv
import gzip
import json
from pathlib import Path
import re
import sys

import numpy as np
import pandas as pd

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "kannadi_interactions"))
from replay_inputs import is_swarm_file, wall_seconds  # noqa: E402

POSE_COLUMNS = [
    "Current Time", "CurrentStep", "GameObjectPosX", "GameObjectPosY", "GameObjectPosZ",
    "GameObjectRotX", "GameObjectRotY", "GameObjectRotZ", "skyboxId", "flightDetected",
    "trackingImplementation",
]
XYZ = ["GameObjectPos" + axis for axis in "XYZ"]
YAW = ["GameObjectRot" + axis for axis in "XYZ"]
FILENAME_TIME = re.compile(r"^(\d{4}-\d{2}-\d{2})_(\d\d)-(\d\d)-(\d\d)-(\d+)")
RIG_IN_FILENAME = re.compile(r"SimulatedLocusts(VR\d+)(?:[_.]|$)", re.I)


def open_table(path):
    if path.suffix == ".gz":
        return gzip.open(path, "rt", encoding="utf-8-sig", newline="")
    return path.open(encoding="utf-8-sig", newline="")


def stream_time(path):
    """Match the stream's logger start, including its fractional seconds."""
    match = FILENAME_TIME.match(path.name)
    if not match:
        raise ValueError(f"No clock in generated-population filename: {path.name}")
    d, h, m, s, sub = match.groups()
    return wall_seconds(f"{d} {h}:{m}:{s}.{sub[:6]}")


def csv_settings(header):
    return dict(col.split(":", 1) for col in header if ":" in col)


def rig_source(row, archive):
    name = Path(str(row.path).partition("!")[0])
    if name.is_file() and "!" not in str(row.path):
        return name
    # Paths saved under another mountpoint can be re-resolved by run and rig.
    expected = f"{row.run}_{row.scene}_{row.rig}_.csv"
    candidates = [p for p in archive.rglob(expected) if p.parent.name == row.run]
    if len(candidates) != 1:
        raise FileNotFoundError(f"Unable to resolve unique rig recording for {row.run} {row.rig}: {candidates}")
    return candidates[0]


def stream_candidates(folder, rig, start):
    rows = []
    for path in folder.iterdir():
        if path.name.startswith("._") or not is_swarm_file(path.name) or not path.is_file():
            continue
        rig_id = RIG_IN_FILENAME.search(path.name)
        if not rig_id or rig_id[1] != rig or path.suffix == ".matpop":
            continue
        delta = stream_time(path) - start
        if abs(delta) < 2:
            rows.append((abs(delta), path))
    return sorted(rows)


def sky_path(folder, sky_id):
    if not sky_id:
        return None
    candidate = folder / "Skyboxes" / (sky_id + ".png")
    if not candidate.is_file():
        raise FileNotFoundError(f"Rig pose refers to missing sky: {candidate}")
    return candidate


def system_settings(folder, rig):
    system = sorted(p for p in folder.glob("*_system_config.json") if not p.name.startswith("._"))
    copy = folder / "Configs/Files/system_config.json"
    if not system and copy.is_file():
        system = [copy]
    if not system:
        return {}
    doc = json.loads(system[0].read_text())
    matches = [p for p in doc.get("configs", []) if p.get("vrId") == rig]
    return ({**matches[0], "targetFrameRate": doc.get("targetFrameRate"), "source": str(system[0])}
            if len(matches) == 1 else {})


def wrap_deg(degrees):
    return (degrees + 180) % 360 - 180


def yaw_rotate(array, angle_degrees):
    cos, sin = np.cos(np.deg2rad(angle_degrees)), np.sin(np.deg2rad(angle_degrees))
    x, y, z = np.asarray(array, dtype=float).T
    return np.array([cos*x + sin*z, y, -sin*x + cos*z]).T


@dataclass
class Pose:
    t: np.ndarray
    positions: np.ndarray
    angles: np.ndarray
    skies: np.ndarray
    flight: np.ndarray
    tracking: str

    def sample(self, time):
        i = int(np.clip(np.searchsorted(self.t, time, side="right") - 1, 0, len(self.t)-2))
        alpha = float(np.clip((time-self.t[i]) / (self.t[i+1]-self.t[i]), 0, 1))
        if self.t[i+1]-self.t[i] > .25:
            # Do not simulate a smooth turn across a long logger gap.
            return self.positions[i], self.angles[i], self.skies[i], False
        return (self.positions[i]*(1-alpha)+self.positions[i+1]*alpha,
                self.angles[i]*(1-alpha)+self.angles[i+1]*alpha,
                self.skies[i], bool(self.flight[i]))


def read_pose(path, start, duration):
    f = pd.read_csv(path, usecols=lambda col: col in POSE_COLUMNS, on_bad_lines="skip", low_memory=False)
    stamps = pd.to_datetime(f["Current Time"], format="mixed", errors="coerce")
    seconds = (stamps-pd.Timestamp(start)).dt.total_seconds()
    for col in XYZ+YAW:
        f[col] = pd.to_numeric(f[col], errors="coerce")
    p = f.assign(sec=seconds).loc[seconds.between(-.5, duration+.1)].dropna(subset=XYZ+YAW)
    p = p.sort_values("sec",kind="stable").drop_duplicates("sec",keep="last")
    if len(p)<2:
        raise ValueError(f"Insufficient pose rows in the presentation: {path}")
    angles = np.rad2deg(np.unwrap(np.deg2rad(p[YAW].to_numpy(float)),axis=0))
    skies = p.get("skyboxId", pd.Series("",index=p.index)).fillna("").astype(str).to_numpy()
    flag = p.get("flightDetected", pd.Series("",index=p.index)).fillna("").astype(str).str.lower().eq("true")
    tracking = p.get("trackingImplementation", pd.Series("",index=p.index)).iloc[0]
    return Pose(p.sec.to_numpy(float),p[XYZ].to_numpy(float),angles,skies,flag.to_numpy(),str(tracking))


def orbit(positions, velocity, delta, center, sizes, angle, wrap_y):
    """Translation, moving origin and orientation from LocustMover.Advance."""
    local = yaw_rotate(positions + delta*velocity - center, -angle)
    axes = [0,1,2] if wrap_y else [0,2]
    half = sizes[axes]/2
    local[:,axes] = np.remainder(local[:,axes]+half,sizes[axes])-half
    return yaw_rotate(local,angle)+center


class SpawnSnapshot:
    label = "Spawn snapshot + periodic reconstruction"

    def __init__(self, path, start):
        with open_table(path) as f:
            reader = csv.DictReader(f, restkey="unused")
            self.settings = csv_settings(reader.fieldnames)
            rows = list(reader)
        if "SpawnSnapshot" != self.settings.get("LogMode"):
            raise ValueError(f"Expected a saved spawn snapshot: {path}")
        if self.settings.get("PreserveOvershoot", "").lower() != "true":
            raise ValueError(f"Cannot use periodic reconstruction for legacy edge-snapping: {path}")
        if len({r["Timestamp"] for r in rows}) != 1 or len(rows) != int(self.settings["NumberOfLocusts"]):
            raise ValueError(f"Unexpected spawn snapshot row count: {path}")
        self.first = wall_seconds(rows[0]["Timestamp"])-start
        self.positions = np.array([[float(r[k]) for k in ("X","Y","Z")] for r in rows])
        directions = np.array([[float(r[k]) for k in ("DirX","DirY","DirZ")] for r in rows])
        if not np.allclose(np.linalg.norm(directions,axis=1),1,atol=.00005):
            raise ValueError(f"Invalid saved flight direction: {path}")
        self.directions = directions
        self.velocity = directions*np.array([float(r["Speed"]) for r in rows])[:,None]
        self.center = np.array([float(rows[0]["BoundaryCenter"+axis]) for axis in "XYZ"])
        self.sizes = np.array([float(self.settings[k]) for k in ("BoundaryLengthX","BoundaryHeight","BoundaryLengthZ")])
        self.angle = float(self.settings["BoundaryYaw"])
        self.wrap_y = self.settings["WrapY"].lower() == "true"
        self.follow = self.settings["FollowAnimal"].lower() == "true"
        self.follow_offset = np.asarray(self.settings["FollowOffset"].split(),dtype=float)
        self.upper_count = len(rows)
        self.path = path
        self.flap_phases = np.random.default_rng(312).random(len(rows))

    def sample(self,time,observer):
        if time < self.first:
            return np.empty((0,3)),np.empty((0,3)),np.empty(0)
        if abs(time-self.first)<1e-8:
            return self.positions.copy(),self.directions,self.flap_phases
        center = observer+self.follow_offset if self.follow else self.center
        return (orbit(self.positions,self.velocity,time-self.first,center,self.sizes,self.angle,self.wrap_y),
                self.directions,self.flap_phases)


class RecordedPopulation:
    label = "Recorded positions · nearest logged frame"

    def __init__(self,path,start,interval):
        lo,hi = interval
        self.path = path
        frames = {}
        last_stamp = None
        sec = None
        max_stop = hi+.18
        with open_table(path) as f:
            reader = csv.DictReader(f,restkey="unused")
            self.settings = csv_settings(reader.fieldnames)
            for record in reader:
                if record["Timestamp"] != last_stamp:
                    sec = wall_seconds(record["Timestamp"])-start
                    last_stamp = record["Timestamp"]
                    if sec>max_stop:
                        break
                if lo-.18<=sec<=hi+.18:
                    frames.setdefault(sec,{})[record["Name"]] = np.array([float(record[k]) for k in ("X","Y","Z")])
        if len(frames)<2:
            raise ValueError(f"Insufficient archived position frames for {path.name} at {interval}")
        self.times = np.array(list(frames))
        self.frames = list(frames.values())
        self.upper_count = max(map(len,self.frames))
        names=sorted({n for group in frames.values() for n in group})
        self.phases = dict(zip(names,np.random.default_rng(312).random(len(names))))
        self.heading = np.deg2rad(float(self.settings.get("Mu",0)))
        self.last = len(self.times)-1

    def sample(self,time,_observer):
        i=int(np.clip(np.searchsorted(self.times,time),1,self.last))
        if abs(self.times[i-1]-time) <= abs(self.times[i]-time):
            i-=1
        if abs(self.times[i]-time) > .12:
            return np.empty((0,3)),np.empty((0,3)),np.empty(0)
        now = self.frames[i]
        last = self.frames[max(0,i-1)]
        future = self.frames[min(i+1,self.last)]
        directions=[]
        for name,pos in now.items():
            previous = last.get(name,pos)
            after = future.get(name,pos)
            v = after-previous
            mag = np.linalg.norm(v)
            # Ignore a wrapping discontinuity and a nearly stationary fit.
            directions.append(v/mag if .0001 < mag < .6 else [np.sin(self.heading),0,np.cos(self.heading)])
        return np.array(list(now.values())),np.array(directions),np.array([self.phases[n] for n in now])


class ConfigurationPreview:
    label = "Config-based population illustration"
    path = None

    def __init__(self,row,config,pose):
        swarm=config["settings"]["swarm"]
        self.upper_count=int(swarm["numberOfLocusts"])
        self.sizes=np.array([swarm["spawnVolumeSize"][axis.lower()] for axis in "XYZ"],dtype=float)
        direction=float(row.target_deg) if pd.notna(row.target_deg) else float(swarm.get("mu",0))
        seed=np.random.default_rng(int(row.name))
        yaw=seed.vonmises(np.deg2rad(direction),float(swarm.get("kappa",1000)),self.upper_count)
        pitch=seed.vonmises(np.deg2rad(swarm.get("muElevation",0)),float(swarm.get("kappaElevation",1000)),self.upper_count)
        self.directions=np.array([np.sin(yaw)*np.cos(pitch),np.sin(pitch),np.cos(yaw)*np.cos(pitch)]).T
        self.velocity=self.directions*float(swarm["locustSpeed"])
        self.angle=float(row.reference_deg) if pd.notna(row.reference_deg) else 0
        offset=np.array([(swarm.get("spawnCenter") or {}).get(axis,0) for axis in "xyz"])
        self.offset=yaw_rotate(offset,self.angle)
        self.center=pose.sample(0)[0]+self.offset
        self.positions=yaw_rotate((seed.random((self.upper_count,3))-.5)*self.sizes,self.angle)+self.center
        self.phases=seed.random(self.upper_count)
        self.follow=swarm.get("followAnimalPosition",False)
        self.wrap_y=swarm.get("wrapY",False)

    def sample(self,time,observer):
        center=observer+self.offset if self.follow else self.center
        points=orbit(self.positions,self.velocity,time,center,self.sizes,self.angle,self.wrap_y)
        return points,self.directions,self.phases


class TrajectorySource:
    """Rebuild the opening of a recorded-track playback from its saved source file."""
    label = "Archived field tracks + recorded rig"

    def __init__(self,path,config,pose,stop):
        swarm=config["settings"].get("swarm") or config["settings"]
        replay=swarm["playback"]
        if (not replay.get("continueAfterTrack") or not replay.get("centerOnAnimal")
            or replay.get("preRollSeconds",0)!=0 or replay.get("speed",1)!=1
            or replay.get("startTimeSeconds",0)!=0 or stop>12):
            raise ValueError("This reconstruction supports the original first 12 s with observer-anchored births.")
        data=pd.read_csv(path)
        center=data[["X","Y","Z"]].mean().to_numpy()
        scale=swarm.get("worldUnitsPerMetre",1)/replay["dataUnitsPerMetre"]
        shift=swarm.get("spawnCenter") or {}
        offset=np.array([shift.get(k,0) for k in "xyz"])
        yaw=replay["yawOffsetDegrees"]
        span=replay["terminalVelocityWindowSeconds"]
        seed=np.random.default_rng(312)
        self.tracks=[]
        self.path=path
        self.cutoff=replay["despawnDistanceMetres"]*swarm.get("worldUnitsPerMetre",1)
        for _,raw in data.groupby("ID",sort=False):
            g=raw.sort_values("time")
            g=g.assign(segment=g.time.diff().gt(replay["maxGapSeconds"]+1e-8).cumsum())
            for _,track in g.groupby("segment",sort=False):
                t=track.time.to_numpy()
                if t[0]>stop:
                    continue
                p=yaw_rotate((track[["X","Y","Z"]].to_numpy()-center)*scale,yaw)
                v=np.zeros(3)
                if len(t)>1:
                    back=min(len(t)-2,np.searchsorted(t,t[-1]-span,side="right")-1)
                    back=max(0,back)
                    v=(p[-1]-p[back])/(t[-1]-t[back])
                    mag=np.linalg.norm(v)
                    if mag>0 and replay.get("continuationSpeedMetresPerSecond") is not None:
                        v=v/mag*replay["continuationSpeedMetresPerSecond"]*swarm.get("worldUnitsPerMetre",1)
                anchor=pose.sample(t[0])[0]+offset
                self.tracks.append((t,p+anchor,v,float(seed.random())))
        self.upper_count=len(self.tracks)

    def sample(self,time,observer):
        positions=[]; directions=[]; phases=[]
        for times,p,terminal,phase in self.tracks:
            if time<times[0]:
                continue
            if time>=times[-1]:
                velocity=terminal
                position=p[-1]+velocity*(time-times[-1])
            else:
                i=np.searchsorted(times,time,side="right")-1
                velocity=(p[i+1]-p[i])/(times[i+1]-times[i])
                position=p[i]+velocity*(time-times[i])
            if np.linalg.norm(position-observer)>self.cutoff:
                continue
            mag=np.linalg.norm(velocity)
            directions.append(velocity/mag if mag>1e-8 else [0,0,1])
            positions.append(position);phases.append(phase)
        return np.asarray(positions).reshape(-1,3),np.asarray(directions).reshape(-1,3),np.asarray(phases)


def resolve_population(path,rig,start,interval):
    possible = stream_candidates(path.parent,rig,start)
    if not possible:
        return None
    if len(possible)>1 and possible[1][0]-possible[0][0]<.05:
        raise ValueError(f"Ambiguous population stream for {path.name}: {possible}")
    chosen = possible[0][1]
    with open_table(chosen) as f:
        mode = csv_settings(next(csv.reader(f))).get("LogMode")
    if mode == "SpawnSnapshot":
        return SpawnSnapshot(chosen,start)
    return RecordedPopulation(chosen,start,interval)


def read_ledger(study):
    scope=study/"results/experiment-report"
    configs=json.loads((scope/"configurations.json").read_text())
    rows=pd.read_csv(scope/"presentations.csv.gz",low_memory=False).set_index("presentation_id")
    return rows,configs


def info(row,config,source,pose,pop):
    display = system_settings(source.parent,row.rig)
    matching_sky = sorted({str(i) for i in pose.skies if i})
    return dict(run=row.run,rig=row.rig,scene=row.scene,step=int(row.step),config=str(row.config),configuration_id=row.configuration_id,
                mode=pop.label if pop else ("No stimulus" if pd.isna(row.swarm_motion) else "No linked population positions"),
                pose=str(source), population=str(pop.path) if pop and pop.path else None,tracking_protocol=pose.tracking,
                panel_width=display.get("ledPanelWidth"),panel_height=display.get("ledPanelHeight"),
                faces=display.get("displayOrder"),display=display,archived_skies=matching_sky,
                effective_settings=config["settings"],target=float(row.target_deg) if pd.notna(row.target_deg) else None,
                baseline=float(row.reference_deg) if pd.notna(row.reference_deg) else None)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study",required=True,type=Path)
    parser.add_argument("--id",required=True,type=int)
    parser.add_argument("--start",type=float,default=5)
    parser.add_argument("--seconds",type=float,default=8)
    args=parser.parse_args()
    rows,configs=read_ledger(args.study)
    row=rows.loc[args.id]
    source=rig_source(row,args.study/"Raw recordings")
    start=wall_seconds(row.wall_start)
    pose=read_pose(source,row.wall_start,row.duration)
    population=resolve_population(source,row.rig,start,(args.start,args.start+args.seconds)) if pd.notna(row.swarm_motion) else None
    print(json.dumps(info(row,configs[row.configuration_id],source,pose,population),indent=2))


if __name__=="__main__":
    main()
