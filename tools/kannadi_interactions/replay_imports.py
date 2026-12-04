"""Local upload staging and conversion for the replay HTTP server."""

from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
from threading import Lock
from time import monotonic
from uuid import uuid4

from replay_inputs import upload_path
from replay_web import CATALOG, publish_catalog


DATASET = re.compile(r"[0-9a-f]{24}")
VIEWER = "kannadi_recordings.html"


class Imports:
    def __init__(self, root, python):
        self.root = root
        self.python = python
        self.jobs = {}
        self.lock = Lock()
        self.pool = ThreadPoolExecutor(max_workers=1)

    def datasets(self):
        rows = []
        for path in sorted(self.root.glob("*/dataset.json"), key=lambda file: file.stat().st_mtime, reverse=True):
            if DATASET.fullmatch(path.parent.name):
                rows.append(json.loads(path.read_text()))
        return rows

    def catalog(self, key):
        try:
            return json.loads((self.root / key / CATALOG).read_text())
        except FileNotFoundError:
            return None

    def start(self):
        key = uuid4().hex[:24]
        now = monotonic()
        with self.lock:
            for old, job in list(self.jobs.items()):
                if job["state"] in {"ready", "error"} or (
                    job["state"] == "upload" and not job["writing"] and now - job["touched"] > 7200
                ):
                    if job["state"] in {"ready", "error"} and now - job["touched"] < 300:
                        continue
                    self.jobs.pop(old)
                    shutil.rmtree(self.root / ".staging" / old, ignore_errors=True)
            if sum(job["state"] in {"upload", "building"} for job in self.jobs.values()) >= 8:
                raise ValueError("Too many pending imports. Finish or cancel an import first.")
            (self.root / ".staging" / key / "input").mkdir(parents=True)
            self.jobs[key] = {"state": "upload", "writing": False, "touched": now}
        return key

    def upload(self, key, name, size, stream):
        path = upload_path(name)
        if path is None or size < 0 or size > 32 * 1024**3:
            raise ValueError("Unsupported recording entry or file size.")
        stage = self.root / ".staging" / key
        dest = stage / "input" / path
        if not dest.resolve().is_relative_to((stage / "input").resolve()):
            raise ValueError("Invalid folder entry.")
        with self.lock:
            job = self.jobs.get(key)
            if not job or job["state"] != "upload" or job["writing"]:
                raise ValueError("This import is not accepting another file.")
            if shutil.disk_usage(stage).free < size:
                raise ValueError("Insufficient local disk space for the recording.")
            job["writing"] = True
        try:
            dest.parent.mkdir(parents=True, exist_ok=True)
            with dest.open("xb") as file:
                remaining = size
                while remaining:
                    chunk = stream.read(min(1024**2, remaining))
                    if not chunk:
                        raise ValueError("Incomplete file transfer.")
                    file.write(chunk)
                    remaining -= len(chunk)
        finally:
            with self.lock:
                job["writing"] = False
                job["touched"] = monotonic()

    def finish(self, key, label, origin):
        with self.lock:
            job = self.jobs.get(key)
            if not job or job["state"] != "upload" or job["writing"]:
                raise ValueError("This import is not ready to build.")
            job["state"] = "building"
        self.pool.submit(self.build, key, label[:180], origin)

    def build(self, key, label, origin, source=None, atlas=False, on_available=None):
        stage = self.root / ".staging" / key
        output = self.root / key
        url = f"/imports/{key}/{VIEWER}"
        record = {"label": label or "Imported recordings", "url": url}
        registered = False
        try:
            output.mkdir()
            script = Path(__file__).with_name("import_recording.py")
            args = [self.python, "-u", str(script), str(source or stage / "input"), str(output), origin + url]
            if source is None:
                args.append("--staged")
            else:
                args.extend(["--pose-cache", str(self.root / ".pose-cache")])
            if atlas:
                args.append("--with-atlas")
            with (stage / "build.log").open("w") as log:
                with subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                      text=True, errors="replace",
                                      env={**os.environ, "OPENBLAS_NUM_THREADS": "1"}) as process:
                    for line in process.stdout:
                        log.write(line)
                        log.flush()
                        if source is not None:
                            print(line, end="", flush=True)
                        if not registered and (output / CATALOG).is_file():
                            temporary = output / "dataset.writing"
                            temporary.write_text(json.dumps(record))
                            temporary.replace(output / "dataset.json")
                            registered = True
                            if on_available:
                                on_available(origin + url)
                    returncode = process.wait()
            if returncode:
                with (stage / "build.log").open("rb") as log:
                    log.seek(max(0, log.seek(0, 2) - 8192))
                    lines = log.read().decode(errors="replace").strip().splitlines()
                errors = (r"^(?:[\w]+\.)*(?:ValueError|ModuleNotFoundError|ArrowInvalid|TypeError|"
                          r"KeyError|JSONDecodeError|FileNotFoundError|PermissionError|OSError):")
                message = next((line for line in reversed(lines) if re.match(errors, line)),
                               "The selected folder could not be converted to replay.")
                if message.startswith("ModuleNotFoundError:"):
                    message += " · Install the import dependencies for the Python used by the launcher."
                raise ValueError(message)
            if not registered:
                raise ValueError("The selected folder contains no replayable runs.")
            status = {"state": "ready", **record}
        except (OSError, ValueError, KeyboardInterrupt) as error:
            message = str(error) or "The import was interrupted."
            status = {"state": "error", "message": message}
            catalog = self.catalog(key) if registered else None
            if catalog:
                status["url"] = url
                catalog["importProgress"].update(state="error", message=message)
                publish_catalog(output, catalog)
        finally:
            if not registered:
                shutil.rmtree(output, ignore_errors=True)
            shutil.rmtree(stage, ignore_errors=True)
        with self.lock:
            self.jobs[key] = {**status, "touched": monotonic()}
        return status

    def import_folder(self, source, origin, atlas=False, on_available=None):
        key = self.start()
        with self.lock:
            self.jobs[key]["state"] = "building"
        return self.build(key, source.name, origin, source=source, atlas=atlas, on_available=on_available)

    def status(self, key):
        with self.lock:
            job = self.jobs.get(key, {"state": "error", "message": "Import session expired."}).copy()
            if job["state"] in {"ready", "error"}:
                self.jobs.pop(key, None)
        if job["state"] == "building":
            if (self.root / key / "dataset.json").is_file():
                job["url"] = f"/imports/{key}/{VIEWER}"
            try:
                with (self.root / ".staging" / key / "build.log").open("rb") as log:
                    log.seek(max(0, log.seek(0, 2) - 1024))
                    lines = log.read().decode(errors="replace").strip().splitlines()
                job["message"] = lines[-1] if lines else "Waiting to prepare this folder…"
            except OSError:
                pass
        return job

    def cancel(self, key):
        with self.lock:
            job = self.jobs.get(key)
            if not job or job["state"] != "upload" or job["writing"]:
                return
            self.jobs.pop(key)
        shutil.rmtree(self.root / ".staging" / key, ignore_errors=True)
