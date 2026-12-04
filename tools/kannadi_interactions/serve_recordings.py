"""Serve a generated recording viewer and PDF atlas on this computer."""

import argparse
import errno
from hashlib import sha256
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from io import BytesIO
import json
from os.path import commonpath
from pathlib import Path
import re
import sys
from threading import Thread
from urllib.parse import parse_qs, quote, unquote, urlsplit
from urllib.request import Request, urlopen
import webbrowser
from replay_imports import DATASET, VIEWER, Imports
from replay_web import ANALYSIS_PLOTS, PEER_PLOT, PEER_REVIEW, refresh_viewer, render_viewer
from lazy_swarm import swarm_cache


CHUNK = re.compile(r"(metrics_|swarm_)?\d{8}_\d{6}_\d+_[0-9a-f]{16}\.js")
SWARM_REQUEST = re.compile(r"/api/swarm/([0-9a-f]{24})/(\d{8}_\d{6})/(\d+)/(Shared|VR\d+)/(1|5)")
CATALOG_REQUEST = re.compile(r"/api/import/([0-9a-f]{24})/catalog")
LOCAL = Path(__file__).resolve().parents[2] / ".local"
IMPORT_PYTHON = LOCAL / "kannadi-deeper/import-venv/bin/python"


def already_serving(url, identity):
    try:
        with urlopen(Request(url, method="HEAD"), timeout=2) as response:
            return response.headers.get("X-Kannadi-Cache") == identity
    except OSError:
        return False


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--viewer", type=Path,
                        default=LOCAL / "kannadi-deeper/recordings/kannadi_recordings.html",
                        help="Generated kannadi_recordings.html")
    parser.add_argument("--atlas", type=Path, default=LOCAL / "matrexvr04-review/atlas/kannadi_trial_atlas.pdf",
                        help="Generated PDF atlas")
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--no-open", action="store_true", help="Print URLs without opening the default browser")
    parser.add_argument("--analysis-python", default=str(IMPORT_PYTHON) if IMPORT_PYTHON.is_file() else sys.executable,
                        help="Python with folder-import dependencies")
    parser.add_argument("--import-dir", type=Path, default=LOCAL / "kannadi-deeper/imports")
    parser.add_argument("--import-folder", type=Path, action="append", default=[],
                        help="Register a local run folder or a parent folder without copying recordings.")
    parser.add_argument("--with-atlas", action="store_true", help="Render a clickable PDF for each local import.")
    parser.add_argument("--import-only", action="store_true", help="Register the folders and exit.")
    args = parser.parse_args()
    if (args.with_atlas or args.import_only) and not args.import_folder:
        parser.error("--with-atlas and --import-only require --import-folder.")
    if args.with_atlas and args.import_only and not args.port:
        parser.error("Choose a fixed --port for PDF links when using --import-only.")

    viewer, atlas = args.viewer.resolve(), args.atlas.resolve()
    chunks = viewer.parent / "recording-data"
    root = Path(commonpath((viewer.parent, atlas.parent)))
    allowed = {viewer, viewer.with_name("kannadi_atlas_index.html"), viewer.with_name(PEER_PLOT), atlas}
    allowed.update(viewer.with_name(name) for name in ANALYSIS_PLOTS)
    viewer_url = "/" + quote(viewer.relative_to(root).as_posix())
    atlas_url = "/" + quote(atlas.relative_to(root).as_posix())
    imports = Imports(args.import_dir.resolve(), args.analysis_python)
    identity = sha256(f"{viewer}\n{atlas}\n{imports.root}\nprogressive-import".encode()).hexdigest()

    class Handler(SimpleHTTPRequestHandler):
        def __init__(self, *values):
            super().__init__(*values, directory=root)

        def local_origin(self):
            return f"http://127.0.0.1:{self.server.server_port}"

        def is_local(self):
            return self.headers.get("Host") == f"127.0.0.1:{self.server.server_port}"

        def send_json(self, payload, status=200):
            body = json.dumps(payload).encode()
            self.send_response(status)
            self.send_header("Content-Type", "application/json")
            self.send_header("Cache-Control", "no-store")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            if self.command != "HEAD":
                self.wfile.write(body)

        def send_viewer(self, path=None, catalog=None):
            peer_review = None
            if path and path.with_name(PEER_PLOT).is_file():
                try:
                    sidecar = path.with_name(PEER_REVIEW)
                    if sidecar.resolve() == sidecar:
                        peer_review = json.loads(sidecar.read_text())
                except (OSError, ValueError):
                    pass
            plots = []
            if path:
                for name in ANALYSIS_PLOTS:
                    plot = path.with_name(name)
                    if plot.is_file() and plot.resolve() == plot:
                        plots.append(name)
            body = (refresh_viewer(path, peer_review, plots) if catalog is None and path else render_viewer(
                catalog or {"hz": 5, "blocks": [], "examples": [], "runs": [], "atlas": "", "index": ""},
                peer_review=peer_review, analysis_plots=plots)).encode()
            self.send_response(200)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            return BytesIO(body)

        def send_swarm(self, match):
            key, run, block, channel, every = match.groups()
            try:
                cached = swarm_cache(imports.root / key, run, int(block), channel, int(every))
            except KeyError:
                self.send_json({"message": "No recorded swarm stream for this block and view."}, 404)
                return None
            except FileNotFoundError:
                self.send_json({"message": "Swarm source unavailable. Reconnect the original folder or import it again."}, 404)
                return None
            except (OSError, ValueError) as error:
                self.send_json({"message": str(error)}, 422)
                return None
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Encoding", "gzip")
            self.send_header("Content-Length", str(cached.stat().st_size))
            self.end_headers()
            return cached.open("rb")

        def import_mutation(self):
            if (not self.is_local() or self.headers.get("Origin") != self.local_origin()
                    or self.headers.get("X-Matrex-Import") != "1"):
                self.send_json({"message": "Open the replay from its local address to import."}, 403)
                return
            url = urlsplit(self.path)
            parts = url.path.strip("/").split("/")
            try:
                if url.path == "/api/import" and self.command == "POST":
                    self.send_json({"id": imports.start()})
                    return
                if len(parts) != 3 or parts[:2] != ["api", "import"] or not DATASET.fullmatch(parts[2]):
                    self.send_json({"message": "Unknown import request."}, 404)
                    return
                key = parts[2]
                query = parse_qs(url.query)
                if self.command == "PUT":
                    imports.upload(key, query.get("path", [""])[0], int(self.headers.get("Content-Length", "-1")), self.rfile)
                elif self.command == "POST":
                    imports.finish(key, query.get("label", ["Imported recordings"])[0], self.local_origin())
                else:
                    imports.cancel(key)
                self.send_json({"ok": True})
            except (OSError, ValueError) as error:
                self.send_json({"message": str(error)}, 400)

        do_POST = do_PUT = do_DELETE = import_mutation

        def send_head(self):
            url = urlsplit(self.path)
            if not self.is_local():
                self.send_error(403)
                return None
            if url.path == "/":
                self.send_response(302)
                self.send_header("Location", viewer_url)
                self.end_headers()
                return None
            if url.path == "/api/datasets":
                self.send_json({"archive": viewer_url, "datasets": imports.datasets()})
                return None
            if match := CATALOG_REQUEST.fullmatch(url.path):
                catalog = imports.catalog(match[1])
                if catalog is None:
                    self.send_json({"message": "No runs are ready yet."}, 404)
                else:
                    progress = catalog["importProgress"]
                    after = parse_qs(url.query).get("after", [""])[0]
                    unchanged = progress["state"] == "building" and after == str(progress["completed"])
                    self.send_json({"importProgress": progress} if unchanged else catalog)
                return None
            if url.path.startswith("/api/import/") and DATASET.fullmatch(url.path.rsplit("/", 1)[-1]):
                self.send_json(imports.status(url.path.rsplit("/", 1)[-1]))
                return None
            if match := SWARM_REQUEST.fullmatch(url.path):
                return self.send_swarm(match)
            if url.path.startswith("/imports/"):
                return self.import_file(url.path)
            path = Path(self.translate_path(self.path))
            if path == viewer and not viewer.is_file():
                return self.send_viewer()
            if not (path in allowed or (path.parent == chunks and CHUNK.fullmatch(path.name))):
                self.send_error(404)
                return None
            if not path.is_file() or path.resolve() != path:
                self.send_error(404)
                return None
            if path == viewer:
                return self.send_viewer(path)
            return super().send_head()

        def import_file(self, url_path):
            parts = unquote(url_path).strip("/").split("/")
            allowed = ([VIEWER], ["kannadi_atlas_index.html"], [PEER_PLOT], *([name] for name in ANALYSIS_PLOTS),
                       ["build", "analysis", "atlas", "kannadi_trial_atlas.pdf"])
            tail = parts[2:]
            if len(parts) < 3 or not DATASET.fullmatch(parts[1]) or not (
                tail in allowed or (len(tail) == 2 and tail[0] == "recording-data" and CHUNK.fullmatch(tail[1]))
            ):
                self.send_error(404)
                return None
            file = imports.root.joinpath(parts[1], *tail)
            if not file.is_file() or file.resolve() != file:
                self.send_error(404)
                return None
            if tail == [VIEWER]:
                return self.send_viewer(file, imports.catalog(parts[1]))
            stream = file.open("rb")
            self.send_response(200)
            self.send_header("Content-Type", self.guess_type(str(file)))
            self.send_header("Content-Length", str(file.stat().st_size))
            self.end_headers()
            return stream

        def end_headers(self):
            self.send_header("X-Kannadi-Cache", identity)
            super().end_headers()

    def register_folders(port, open_browser=False):
        origin = f"http://127.0.0.1:{port}"
        available = False
        failed = False

        def show_first(url):
            nonlocal available
            print(f"Replay available {url}", flush=True)
            if not available and open_browser and not args.no_open:
                webbrowser.open(url)
            available = True

        for folder in args.import_folder:
            print(f"Preparing {folder}…", flush=True)
            record = imports.import_folder(folder.resolve(), origin, atlas=args.with_atlas, on_available=show_first)
            if record["state"] == "error":
                print(f"Import failed {folder}", flush=True)
                print(record["message"], file=sys.stderr)
                failed = True
            else:
                print(f"Imported {origin}{record['url']}?browse=1", flush=True)
        return available, failed

    def show_urls(port):
        origin = f"http://127.0.0.1:{port}"
        print(f"Replay {origin}{viewer_url}\nAtlas  {origin}{atlas_url}", flush=True)
        if not args.import_folder and not args.no_open:
            webbrowser.open(origin + viewer_url)

    if args.import_only:
        _, failed = register_folders(args.port)
        if failed:
            raise SystemExit(1)
        return
    try:
        server = ThreadingHTTPServer(("127.0.0.1", args.port), Handler)
    except OSError as error:
        if error.errno != errno.EADDRINUSE:
            raise
        url = f"http://127.0.0.1:{args.port}{viewer_url}"
        if not already_serving(url, identity):
            parser.error(f"Port {args.port} is occupied. Choose another port with --port.")
        show_urls(args.port)
        _, failed = register_folders(args.port, open_browser=True)
        if failed:
            raise SystemExit(1)
        return
    with server:
        serving = Thread(target=server.serve_forever, daemon=True)
        serving.start()
        try:
            show_urls(server.server_port)
            available, failed = register_folders(server.server_port, open_browser=True)
            if failed and not available:
                raise SystemExit(1)
            serving.join()
        except KeyboardInterrupt:
            pass
        finally:
            server.shutdown()


if __name__ == "__main__":
    main()
