"""Visualisation de l'apprentissage des IA sur un circuit, dans le navigateur (tools/ai_learning/README.md).

Lit les relevés écrits par `RacingGame.DevTools --ai-limit` (y compris pendant le calcul) et sert la page sur
127.0.0.1. Bibliothèque standard seulement :

    python -I tools/ai_learning/learning.py [--learn circuit véhicule] [--generations n] [--threads n] [--port n] [--no-open]
"""

import argparse
import json
import re
import subprocess
import sys
import threading
import time
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
WEB = HERE / "web"
OBSERVED, DELIVERED = "ia-apprentissage", "ia-limite"
# Tracés des couples calculés avant l'enregistrement des générations.
COURSES = ROOT / "artifacts" / OBSERVED / "_traces"
PROJECT = ROOT / "src" / "RacingGame.DevTools"
GENERATION = re.compile(r"^e(\d)-a(\d)-g(\d{3})\.json$")
END = "fin : "
# Une validation sous la pluie peut durer plusieurs minutes sans rien écrire.
LIVE_SECONDS = 900
TYPES = {".html": "text/html; charset=utf-8", ".js": "text/javascript; charset=utf-8", ".css": "text/css; charset=utf-8"}
JSON = "application/json; charset=utf-8"


def worktrees(root=ROOT):
    """Copies de travail du dépôt, celle-ci d'abord : les calculs longs tournent souvent dans une autre."""
    run = subprocess.run(["git", "worktree", "list", "--porcelain"], cwd=root, capture_output=True, text=True, encoding="utf-8", errors="replace")
    found = [Path(line[9:]) for line in run.stdout.splitlines() if line.startswith("worktree ")] if run.returncode == 0 else []
    return [root, *(path for path in found if path.resolve() != root.resolve())]


def names(folder, file, content=ROOT / "content"):
    """Nom affiché de chaque circuit ou véhicule du contenu."""
    found = {}
    for path in sorted((content / folder).glob(f"*/{file}")):
        found[path.parent.name] = json.loads(path.read_text(encoding="utf-8-sig")).get("displayName", path.parent.name)
    return found


class Library:
    """Apprentissages trouvés sur le disque. Une génération écrite ne change plus : son résumé est gardé en mémoire."""

    def __init__(self, trees, stages, vehicles, courses=COURSES):
        self.trees, self.stages, self.vehicles, self.courses = trees, stages, vehicles, courses
        self.summaries, self.states, self.lock = {}, {}, threading.Lock()

    def folders(self):
        """(identifiant, dossier) de chaque couple : `<copie>~<sorte>~<circuit>-<véhicule>`."""
        for tree in self.trees:
            for kind in (OBSERVED, DELIVERED):
                for path in sorted((tree / "artifacts" / kind).glob("*-*")):
                    if path.is_dir() and self.pair(path.name) and ((path / "journal.txt").is_file() or (path / "state.json").is_file()):
                        yield f"{tree.name}~{kind}~{path.name}", path

    def folder(self, wanted):
        return next((path for name, path in self.folders() if name == wanted), None)

    def pair(self, name):
        stage, _, vehicle = name.partition("-")
        return (stage, vehicle) if stage in self.stages and vehicle in self.vehicles else None

    @staticmethod
    def generations(folder):
        return sorted(path.name for path in folder.iterdir() if GENERATION.match(path.name))

    @staticmethod
    def journal(folder):
        path = folder / "journal.txt"
        return path.read_text(encoding="utf-8-sig", errors="replace").splitlines() if path.is_file() else None

    def sessions(self, now=None):
        now = time.time() if now is None else now
        found = []
        for name, path in self.folders():
            stage, vehicle = self.pair(path.name)
            traced = (path / "journal.txt").is_file()
            source = path / ("journal.txt" if traced else "state.json")
            generations = self.generations(path)
            updated = max(item.stat().st_mtime for item in [source, *(path / item for item in generations[-1:])])
            lines = self.journal(path) or []
            ended = bool(lines) and lines[-1].startswith(END)
            found.append({
                "id": name, "stage": self.stages[stage], "vehicle": self.vehicles[vehicle], "tree": name.split("~")[0], "observed": f"~{OBSERVED}~" in name,
                "recorded": bool(generations), "updated": updated, "live": not ended and now - updated < LIVE_SECONDS,
            })
        return sorted(found, key=lambda item: (not item["live"], not item["recorded"], -item["updated"]))

    def summary(self, path):
        """Ce que la courbe demande d'une génération : scores, pertes et réglage de la recherche, sans les trajectoires."""
        with self.lock:
            if path in self.summaries and self.summaries[path][0] == path.stat().st_mtime_ns:
                return self.summaries[path][1]
        stamp, data = path.stat().st_mtime_ns, json.loads(path.read_bytes())
        result = {key: data[key] for key in ("step", "attempt", "generation", "generations", "laps", "lineSpreadMeters", "speedSpread", "brakeSpread", "bestScore")}
        result |= {
            "file": path.name, "zones": len(data["winners"]), "scores": [trial["score"] for trial in data["trials"]],
            "losses": [[trial["lossZone"], trial["lost"]] for trial in data["trials"] if trial["lost"]],
        }
        with self.lock:
            self.summaries[path] = (stamp, result)
        return result

    def state(self, folder, now=None):
        """Journal et réglages gardés par l'état d'un couple sans relevé ; None si un calcul peut être en train de l'écrire.

        Sous Windows, ouvrir ce fichier au moment où le générateur le remplace ferait échouer le calcul : on ne le
        lit qu'une fois, et seulement au repos."""
        path = folder / "state.json"
        if not path.is_file():
            return None
        stamp = path.stat().st_mtime
        if self.states.get(path, (None,))[0] != stamp:
            if (time.time() if now is None else now) - stamp < LIVE_SECONDS:
                return None
            data = json.loads(path.read_bytes())
            self.states[path] = (stamp, {"journal": data["journal"], "before": data.get("preFine"), "after": data.get("tuning")})
        return self.states[path][1]

    def session(self, wanted, now=None):
        folder = self.folder(wanted)
        if folder is None:
            return None
        lines, state = self.journal(folder), None
        if lines is None:
            state = self.state(folder, now)
            lines = state["journal"] if state else []
        return {
            "id": wanted, "journal": lines, "generations": [self.summary(folder / name) for name in self.generations(folder)],
            "before": state and state["before"], "after": state and state["after"], "busy": state is None and not (folder / "journal.txt").is_file(),
        }

    def file(self, wanted, name):
        """Tracé ou génération d'un couple, ou None."""
        folder = self.folder(wanted)
        if folder is None or not (name == "course.json" or GENERATION.match(name)):
            return None
        candidates = [folder / name, *([self.courses / folder.name / name] if name == "course.json" else [])]
        return next((path for path in candidates if path.is_file()), None)

    def without_course(self):
        """Dossiers d'états dont au moins un couple n'a pas de tracé."""
        return sorted({path.parent for name, path in self.folders() if self.file(name, "course.json") is None})


def respond(path, library, web=WEB):
    """(type, contenu) pour un chemin d'URL, ou None."""
    parts = [part for part in path.split("?", 1)[0].split("/") if part]
    if any(part in (".", "..") or "\\" in part or ":" in part or "%" in part for part in parts):
        return None
    if parts[:1] == ["api"]:
        if parts[1:] == ["sessions"]:
            return JSON, json.dumps(library.sessions(), ensure_ascii=False).encode("utf-8")
        if len(parts) == 3 and parts[1] == "session" and (found := library.session(parts[2])) is not None:
            return JSON, json.dumps(found, ensure_ascii=False).encode("utf-8")
        if len(parts) == 4 and parts[1] == "file" and (found := library.file(parts[2], parts[3])) is not None:
            return JSON, found.read_bytes()
        return None
    target = web.joinpath(*parts) if parts else web / "index.html"
    return (TYPES.get(target.suffix, "application/octet-stream"), target.read_bytes()) if target.is_file() else None


def handler(library):
    class Handler(BaseHTTPRequestHandler):
        def do_GET(self):
            found = respond(self.path, library)
            if found is None:
                return self.send_error(404)
            self.send_response(200)
            self.send_header("Content-Type", found[0])
            self.send_header("Content-Length", str(len(found[1])))
            self.send_header("Cache-Control", "no-cache")
            self.end_headers()
            try:
                self.wfile.write(found[1])
            except (ConnectionAbortedError, ConnectionResetError, BrokenPipeError):
                pass

        def log_message(self, *_):
            pass

    return Handler


class Server(ThreadingHTTPServer):
    # Sous Windows, la réutilisation d'adresse laisserait deux serveurs prendre le même port.
    allow_reuse_address = False
    daemon_threads = True


def build():
    """Compile l'outil du jeu ; vrai si c'est fait."""
    print("Compilation…", flush=True)
    run = subprocess.run(["dotnet", "build", str(PROJECT), "-c", "Release", "-v", "q", "--nologo"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if run.returncode:
        print("\n".join(line for line in run.stdout.splitlines() if "error" in line) or run.stderr, file=sys.stderr)
    return run.returncode == 0


def tool(*arguments):
    """Commande de l'outil compilé, sans passer par `dotnet run` : l'arrêter arrête le calcul."""
    built = max((PROJECT / "bin" / "Release").glob("*/RacingGame.DevTools.dll"), key=lambda path: path.stat().st_mtime)
    return ["dotnet", str(built), "--ai-limit", *arguments]


def main(argv=None):
    stages, vehicles = names("stages", "stage.json"), names("vehicles", "vehicle.json")
    parser = argparse.ArgumentParser(description="Visualisation de l'apprentissage des IA sur un circuit.")
    parser.add_argument("--learn", nargs=2, metavar=("CIRCUIT", "VEHICULE"), help="lance un apprentissage de zéro et le montre en direct ; rien n'est livré au jeu")
    parser.add_argument("--generations", type=int, default=16, help="avec --learn : générations de l'affinage large, l'affinage fin en fait la moitié (16 ; livraison : 40)")
    parser.add_argument("--threads", type=int, help="avec --learn : fils de calcul (par défaut tous sauf un)")
    parser.add_argument("--port", type=int, default=8766, help="port local (0 : libre)")
    parser.add_argument("--no-open", action="store_true", help="n'ouvre pas le navigateur")
    options = parser.parse_args(argv)
    if options.learn:
        stage, vehicle = options.learn
        if stage not in stages or vehicle not in vehicles:
            parser.error(f"circuits : {', '.join(stages)} ; véhicules : {', '.join(vehicles)}")
        if options.generations < 2:
            parser.error("--generations : au moins 2")
    library = Library(worktrees(), stages, vehicles)
    missing = library.without_course()
    if (options.learn or missing) and not build():
        return 1
    for folder in missing:
        subprocess.run(tool("--courses", str(COURSES), "--work", str(folder)), cwd=ROOT)
    work, opened = None, ""
    if options.learn:
        threads = ["--threads", str(options.threads)] if options.threads else []
        work = subprocess.Popen(tool("--observe", "--stage", stage, "--vehicle", vehicle, "--generations", str(options.generations), "--pairs", "1", *threads), cwd=ROOT)
        opened = f"?session={ROOT.name}~{OBSERVED}~{stage}-{vehicle}"
    try:
        server = Server(("127.0.0.1", options.port), handler(library))
    except OSError:
        server = Server(("127.0.0.1", 0), handler(library))
    address = f"http://127.0.0.1:{server.server_address[1]}/{opened}"
    print(f"Visualisation : {address}  (Ctrl+C pour arrêter{' ; relancer la même commande reprend l’apprentissage' if work else ''})", flush=True)
    if not options.no_open:
        webbrowser.open(address)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
        if work and work.poll() is None:
            work.terminate()
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
