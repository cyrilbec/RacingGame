"""Inventaire en lecture seule d'un mod voiture Assetto Corsa (Markdown sur la sortie standard).

Usage : python -I tools/content/assetto_corsa/ac_car_inventory.py <dossier_mod> [--fmod-json <inventaire.json>]

Sections (contrat docs/plans/26-porsche-992-cup/contrat-inventaire.md) : nœuds utiles, nœuds animés,
LED et écran, textures et skins, son. Les binaires ne sont lus qu'en flux ; rien n'est écrit.
"""
import argparse
import glob
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kn5 import Kn5  # noqa: E402

NODE_KEYWORDS = ("WHEEL", "SUSP", "DISC", "CALIPER", "TYRE", "TIRE", "RIM", "STEER", "WIPER", "MIRROR",
                 "DISPLAY", "SCREEN", "LCD", "LED", "RPM", "LIGHT", "BRAKE", "BELT", "NET", "GLASS",
                 "WINDSCREEN", "COCKPIT", "SHIFT", "PADDLE")
NODE_RE = re.compile("|".join(NODE_KEYWORDS), re.IGNORECASE)
SCREEN_RE = re.compile("DISPLAY|SCREEN|LCD", re.IGNORECASE)
PRINTABLE = re.compile(rb"^[A-Za-z0-9_:\-\.]{2,80}$")


def find_main_kn5(mod):
    # Le kn5 principal : le plus gros fichier kn5 hors variantes _lod_ et collider.
    candidates = [p for p in glob.glob(os.path.join(mod, "*.kn5"))
                  if "_lod_" not in os.path.basename(p) and "collider" not in os.path.basename(p)]
    if not candidates:
        raise SystemExit("Aucun kn5 principal dans " + mod)
    return max(candidates, key=os.path.getsize)


def section_nodes(kn5_path):
    lines = ["| nom | parent | position (m, repère AC) | triangles | matériau |", "|---|---|---|---|---|"]
    uv_lines = []
    with Kn5(kn5_path, keep_mesh=lambda n: bool(NODE_RE.search(n))) as kn5:
        materials = kn5.materials
        stack = [(kn5.root, None, np_eye())]
        while stack:
            node, parent_name, parent_world = stack.pop()
            world = parent_world @ node.matrix if node.kind == 1 else parent_world
            if node.kind == 2 and NODE_RE.search(node.name):
                # Maillage : centre des sommets en repère monde ; nœud sans sommets : origine.
                if node.positions is not None and len(node.positions):
                    pos = (node.positions @ world[:3, :3].T + world[:3, 3]).mean(axis=0)
                else:
                    pos = world[:3, 3]
                tris = "-" if node.indices is None else str(len(node.indices))
                mat = "-"
                if node.material_id >= 0 and node.material_id < len(materials):
                    mat = materials[node.material_id].name
                lines.append(f"| {node.name} | {parent_name or '-'} | "
                             f"({pos[0]:.3f}, {pos[1]:.3f}, {pos[2]:.3f}) | {tris} | {mat} |")
            if SCREEN_RE.search(node.name) and node.uvs is not None and len(node.uvs):
                lo, hi = node.uvs.min(axis=0), node.uvs.max(axis=0)
                uv_lines.append(f"- {node.name} : UV min ({lo[0]:.4f}, {lo[1]:.4f}), "
                                f"max ({hi[0]:.4f}, {hi[1]:.4f}), matériau "
                                f"{materials[node.material_id].name if node.material_id >= 0 else '-'}")
            for child in reversed(node.children):
                stack.append((child, node.name, world))
    return lines, uv_lines


def np_eye():
    import numpy as np
    return np.eye(4)


def ksanim_names(path):
    """Noms d'étiquettes (chaînes préfixées par leur longueur) du fichier ksanim, dans l'ordre."""
    with open(path, "rb") as f:
        data = f.read()
    names, pos = [], 8
    while pos + 4 <= len(data):
        length = int.from_bytes(data[pos:pos + 4], "little")
        chunk = data[pos + 4:pos + 4 + length]
        if 2 <= length <= 80 and len(chunk) == length and PRINTABLE.match(chunk):
            text = chunk.decode("ascii")
            if text not in names:
                names.append(text)
            pos += 4 + length
        else:
            pos += 1
    return names


def section_animations(mod):
    lines = []
    for path in sorted(glob.glob(os.path.join(mod, "animations", "*.ksanim"))):
        names = ksanim_names(path)
        lines.append(f"- {os.path.basename(path)} : " + (", ".join(names) if names else "aucun nom décodé"))
    return lines


def section_led_screen(mod):
    lines = []
    ini_path = os.path.join(mod, "data", "digital_instruments.ini")
    sections = {}
    current = None
    with open(ini_path, encoding="utf-8", errors="replace") as f:
        for raw in f:
            line = raw.split(";", 1)[0].strip()
            if line.startswith("[") and line.endswith("]"):
                current = line[1:-1]
                sections[current] = {}
            elif current and "=" in line:
                key, value = line.split("=", 1)
                sections[current][key.strip()] = value.strip()
    lines.append("| section | objet | régime d'allumage | émission | clignotement |")
    lines.append("|---|---|---|---|---|")
    for name, kv in sections.items():
        if name.startswith("LED_") or name.startswith("TYRE_LOCK_SLIP_"):
            lines.append(f"| {name} | {kv.get('OBJECT_NAME', '-')} | {kv.get('RPM_SWITCH', '-')} | "
                         f"{kv.get('EMISSIVE', '-')} | {kv.get('BLINK_SWITCH', '-')} |")
    parents = {}
    for kv in sections.values():
        if "PARENT" in kv:
            parents[kv["PARENT"]] = parents.get(kv["PARENT"], 0) + 1
    lines.append("")
    lines.append("Parents des éléments d'affichage (nombre d'items) : " +
                 ", ".join(f"{k} ({v})" for k, v in sorted(parents.items())))
    return lines


def section_textures(kn5_path, mod):
    lines = []
    with Kn5(kn5_path, keep_mesh=lambda n: False) as kn5:
        sizes = sorted(((name, kn5.textures[name][1]) for name in kn5.texture_names),
                       key=lambda t: t[1], reverse=True)
        total = sum(size for _, size in sizes)
        lines.append(f"- Textures du kn5 : {len(sizes)}, taille totale {total / 1e6:.1f} Mo")
        try:
            from PIL import Image
            import io
        except ImportError:
            Image = None
        lines.append("")
        lines.append("| texture | taille (Ko) | dimensions |")
        lines.append("|---|---|---|")
        for name, size in sizes[:10]:
            dims = "?"
            if Image is not None:
                try:
                    dims = "x".join(str(v) for v in Image.open(io.BytesIO(kn5.texture_bytes(name))).size)
                except Exception:
                    dims = "?"
            lines.append(f"| {name} | {size / 1024:.0f} | {dims} |")
    skins = sorted(d for d in os.listdir(os.path.join(mod, "skins"))
                   if os.path.isdir(os.path.join(mod, "skins", d)))
    lines.append("")
    lines.append("- Dossiers de skins : " + ", ".join(skins))
    return lines


def section_sound(mod, fmod_json):
    lines = []
    guids_path = os.path.join(mod, "sfx", "GUIDs.txt")
    events = []
    with open(guids_path, encoding="utf-8", errors="replace") as f:
        for raw in f:
            m = re.match(r"\{([0-9a-fA-F\-]+)\}\s+(event:/cars/bny_porsche_992_gt3_cup/\S+)", raw.strip())
            if m:
                events.append((m.group(2), m.group(1)))
    params = {}
    if fmod_json and os.path.exists(fmod_json):
        with open(fmod_json, encoding="utf-8") as f:
            data = json.load(f)
        # L'inventaire FMOD est indexé par GUID (le chemin n'est pas toujours résolu).
        for ev in data.get("events", []):
            params[ev.get("guid", "").lower()] = [p.get("name", "?") for p in ev.get("parameters", [])]
    lines.append("| événement | GUID | paramètres |")
    lines.append("|---|---|---|")
    for path, guid in events:
        lines.append(f"| {path} | {guid} | {', '.join(params.get('{' + guid.lower() + '}', [])) or '-'} |")
    lines.append("")
    lines.append(f"- Événements porsche_992_gt3_cup : {len(events)}")
    return lines


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mod")
    parser.add_argument("--fmod-json", default=None)
    args = parser.parse_args()
    mod = os.path.abspath(args.mod)
    kn5_path = find_main_kn5(mod)

    node_lines, uv_lines = section_nodes(kn5_path)
    out = [f"# Inventaire : {os.path.basename(mod)}", f"kn5 principal : {os.path.basename(kn5_path)}", ""]
    out += ["## Nœuds utiles", *node_lines, ""]
    out += ["## Nœuds animés", *section_animations(mod), ""]
    out += ["## LED et écran", *section_led_screen(mod), "", "Maillages d'écran :", *(uv_lines or ["- aucun"]), ""]
    out += ["## Textures et skins", *section_textures(kn5_path, mod), ""]
    out += ["## Son", *section_sound(mod, args.fmod_json), ""]
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stdout.write("\n".join(out) + "\n")


if __name__ == "__main__":
    main()
