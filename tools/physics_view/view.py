"""Visualisation 3D de la physique d'un véhicule, dans le navigateur (tools/physics_view/README.md).

Joue des manœuvres avec le solveur du jeu (`RacingGame.DevTools --physics-view`), puis sert la page sur
127.0.0.1. Bibliothèque standard seulement :

    python -I tools/physics_view/view.py [--vehicle id] [--rebuild] [--port n] [--no-open]

Le tour de l'IA sur un circuit (`--physics-view --lap`) se calcule à la demande de la page.
"""

import argparse
import json
import re
import subprocess
import sys
import threading
import webbrowser
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
WEB = HERE / "web"
DATA = ROOT / "artifacts" / "physics-view"
VEHICLES = ROOT / "content" / "vehicles"
STAGES = ROOT / "content" / "stages"
# Fichiers dont dépend un enregistrement : solveur, manœuvres et outil.
SOURCES = ("src/RacingGame.Physics", "src/RacingGame.Harness/PhysicsView", "src/RacingGame.DevTools/PhysicsViewTool.cs")
# En plus, pour un tour de l'IA : le pilote et la session.
LAP_SOURCES = (*SOURCES, "src/RacingGame.AI", "src/RacingGame.Session", "src/RacingGame.Race.Server")
TYPES = {
    ".html": "text/html; charset=utf-8", ".js": "text/javascript; charset=utf-8", ".css": "text/css; charset=utf-8",
    ".json": "application/json; charset=utf-8", ".glb": "model/gltf-binary", ".svg": "image/svg+xml",
}


def vehicle_ids(vehicles=VEHICLES):
    """Véhicules du contenu, triés."""
    return sorted(path.parent.name for path in vehicles.glob("*/vehicle.json"))


def scene_model(scene):
    """Modèle 3D d'après la scène `model.tscn` : fichier, longueur (m) et volant (12 nombres de Transform3D ou None)."""
    asset = re.search(r'type="PackedScene"\s+path="res://vehicles/[^/"]+/([^"]+\.glb)"', scene)
    size = re.search(r"target_dimensions_meters\s*=\s*Vector3\(([^)]*)\)", scene)
    wheel = re.search(r'\[node name="SteeringWheel"[^\]]*\]\s*transform\s*=\s*Transform3D\(([^)]*)\)', scene)
    return {
        "file": asset.group(1) if asset else None,
        "length": float(size.group(1).split(",")[2]) if size else None,
        "steeringWheel": [float(value) for value in wheel.group(1).split(",")] if wheel else None,
    }


def vehicle_entry(vehicle, vehicles=VEHICLES, layout=None):
    """Entrée de la liste servie à la page : nom, modèle et position dessinée des organes."""
    layout = layout if layout is not None else json.loads((HERE / "layout.json").read_text(encoding="utf-8"))
    folder = vehicles / vehicle
    manifest = json.loads((folder / "vehicle.json").read_text(encoding="utf-8"))
    scene = folder / manifest.get("visual", {}).get("scene", "model.tscn")
    model = scene_model(scene.read_text(encoding="utf-8")) if scene.is_file() else {"file": None, "length": None, "steeringWheel": None}
    if model["file"] and not (folder / model["file"]).is_file():
        model["file"] = None
    return {"id": vehicle, "name": manifest.get("displayName", vehicle), "model": model, "layout": layout.get(vehicle, layout["default"])}


def newest(paths):
    """Date de modification la plus récente (0 sans fichier)."""
    return max((path.stat().st_mtime for path in paths), default=0.0)


def stage_entries(stages=STAGES):
    """Circuits du contenu : identifiant et nom affiché."""
    return [{"id": path.parent.name, "name": json.loads(path.read_text(encoding="utf-8-sig")).get("displayName", path.parent.name)} for path in sorted(stages.glob("*/stage.json"))]


def source_time(root=ROOT, sources=SOURCES):
    """Date du dernier changement du code dont dépendent les enregistrements."""
    files = []
    for source in sources:
        path = root / source
        files += [path] if path.is_file() else [item for item in path.rglob("*.cs") if not {"bin", "obj"} & set(item.parts)]
    return newest(files)


def stale(vehicle, sources, data=DATA, vehicles=VEHICLES):
    """Vrai si les enregistrements du véhicule manquent ou sont plus vieux que le code ou le manifeste."""
    sheet = data / vehicle / "vehicle.json"
    if not sheet.is_file():
        return True
    maneuvers = [item["id"] for item in json.loads(sheet.read_text(encoding="utf-8"))["maneuvers"]]
    clips = [data / vehicle / f"{name}.json" for name in maneuvers]
    if not all(clip.is_file() for clip in clips):
        return True
    oldest = min(path.stat().st_mtime for path in [sheet, *clips])
    return oldest < max(sources, (vehicles / vehicle / "vehicle.json").stat().st_mtime)


def lap_stale(vehicle, stage, sources, data=DATA, vehicles=VEHICLES, stages=STAGES):
    """Vrai si le tour de l'IA manque ou est plus vieux que le code, le véhicule, le circuit ou la ligne de l'IA."""
    made = [data / vehicle / f"tour-{stage}.json", data / "stages" / f"{stage}.json"]
    if not all(path.is_file() for path in made):
        return True
    used = [vehicles / vehicle / "vehicle.json", stages / stage / "stage.json", stages / stage / "ai" / f"{vehicle}.line.json"]
    return made[0].stat().st_mtime < max(sources, newest(path for path in used if path.is_file()))


def record_lap(vehicle, stage):
    """Fait rouler l'IA ; rend None, ou le message d'échec à afficher."""
    print(f"Tour de l'IA : {vehicle}, {stage}…", flush=True)
    project = str(ROOT / "src" / "RacingGame.DevTools")
    run = subprocess.run(["dotnet", "run", "--project", project, "-c", "Release", "--", "--physics-view", "--vehicle", vehicle, "--lap", stage],
                         cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    print((run.stdout + run.stderr).strip()[-2000:], flush=True)
    if run.returncode == 0:
        return None
    lines = [line for line in (run.stderr + run.stdout).splitlines() if "ECHEC" in line or "error" in line]
    return lines[0] if lines else f"l'outil a rendu le code {run.returncode}"


def record(vehicles):
    """Compile l'outil puis enregistre les manœuvres ; rend le code de retour."""
    project = str(ROOT / "src" / "RacingGame.DevTools")
    print("Compilation…", flush=True)
    build = subprocess.run(["dotnet", "build", project, "-c", "Release", "-v", "q", "--nologo"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if build.returncode:
        print("\n".join(line for line in build.stdout.splitlines() if "error" in line) or build.stderr, file=sys.stderr)
        return build.returncode
    for vehicle in vehicles:
        print(f"Enregistrement des manœuvres : {vehicle}…", flush=True)
        run = subprocess.run(["dotnet", "run", "--no-build", "--project", project, "-c", "Release", "--", "--physics-view", "--vehicle", vehicle], cwd=ROOT)
        if run.returncode:
            return run.returncode
    return 0


def resolve(path, web=WEB, data=DATA, vehicles=VEHICLES, entries=()):
    """Fichier servi pour un chemin d'URL, ou None : page, enregistrements et modèles des véhicules listés, rien d'autre."""
    parts = [part for part in path.split("?", 1)[0].split("/") if part]
    if any(part in (".", "..") or "\\" in part or ":" in part or "%" in part for part in parts):
        return None
    if parts[:1] == ["data"] and len(parts) == 3:
        target = data / parts[1] / parts[2]
    elif parts[:1] == ["model"] and len(parts) == 2:
        entry = next((item for item in entries if item["id"] == parts[1]), None)
        if entry is None or not entry["model"]["file"]:
            return None
        target = vehicles / entry["id"] / entry["model"]["file"]
    else:
        target = web.joinpath(*parts) if parts else web / "index.html"
    return target if target.is_file() else None


def lap_request(path, entries, stages):
    """Véhicule et circuit demandés par `/api/lap/<véhicule>/<circuit>`, ou None s'ils ne sont pas dans les listes."""
    parts = path.strip("/").split("/")
    if len(parts) != 4 or parts[:2] != ["api", "lap"]:
        return None
    known = parts[2] in {item["id"] for item in entries} and parts[3] in {item["id"] for item in stages}
    return (parts[2], parts[3]) if known else None


def handler(entries, stages=()):
    lap_lock = threading.Lock()

    class Handler(SimpleHTTPRequestHandler):
        def do_GET(self):
            if self.path == "/api/vehicles":
                return self.reply("application/json; charset=utf-8", json.dumps(entries, ensure_ascii=False).encode("utf-8"))
            if self.path == "/api/stages":
                return self.reply("application/json; charset=utf-8", json.dumps(stages, ensure_ascii=False).encode("utf-8"))
            target = resolve(self.path, entries=entries)
            if target is None:
                return self.send_error(404)
            return self.reply(TYPES.get(target.suffix, "application/octet-stream"), target.read_bytes())

        def do_POST(self):
            # L'en-tête propre à la page empêche un autre site ouvert dans le navigateur de lancer un calcul.
            wanted = lap_request(self.path, entries, stages) if self.headers.get("X-Physics-View") else None
            if wanted is None:
                return self.send_error(404)
            failure, sources = None, source_time(sources=LAP_SOURCES)
            if lap_stale(*wanted, sources):
                with lap_lock:  # Un calcul à la fois ; une seconde demande du même tour le trouve prêt.
                    failure = record_lap(*wanted) if lap_stale(*wanted, sources) else None
            return self.reply("application/json; charset=utf-8", json.dumps({"error": failure}, ensure_ascii=False).encode("utf-8"))

        def reply(self, content_type, body):
            self.send_response(200)
            self.send_header("Content-Type", content_type)
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-cache")
            self.end_headers()
            try:
                self.wfile.write(body)
            except (ConnectionAbortedError, ConnectionResetError, BrokenPipeError):
                pass  # Onglet fermé ou rechargé pendant le transfert du modèle.

        def log_message(self, *_):
            pass

    return Handler


class Server(ThreadingHTTPServer):
    # Sous Windows, la réutilisation d'adresse laisserait deux serveurs prendre le même port.
    allow_reuse_address = False
    daemon_threads = True


def main(argv=None):
    parser = argparse.ArgumentParser(description="Visualisation 3D de la physique des véhicules.")
    parser.add_argument("--vehicle", help="véhicule affiché à l'ouverture (seul enregistré) ; sans lui, tous les véhicules")
    parser.add_argument("--rebuild", action="store_true", help="réenregistre même si les données sont à jour")
    parser.add_argument("--port", type=int, default=8765, help="port local (0 : libre)")
    parser.add_argument("--no-open", action="store_true", help="n'ouvre pas le navigateur")
    options = parser.parse_args(argv)
    known = vehicle_ids()
    if options.vehicle and options.vehicle not in known:
        parser.error(f"véhicule inconnu : {options.vehicle} (attendu : {', '.join(known)})")
    wanted = [options.vehicle] if options.vehicle else known
    sources = source_time()
    todo = [vehicle for vehicle in wanted if options.rebuild or stale(vehicle, sources)]
    if todo and record(todo):
        return 1
    layout = json.loads((HERE / "layout.json").read_text(encoding="utf-8"))
    entries = [vehicle_entry(vehicle, layout=layout) for vehicle in wanted]
    stages = stage_entries()
    try:
        server = Server(("127.0.0.1", options.port), handler(entries, stages))
    except OSError:
        server = Server(("127.0.0.1", 0), handler(entries, stages))
    address = f"http://127.0.0.1:{server.server_address[1]}/"
    print(f"Visualisation : {address}  (Ctrl+C pour arrêter)", flush=True)
    if not options.no_open:
        webbrowser.open(address)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
