"""Import des livrées d'une voiture Assetto Corsa : `skins/<livrée>/Ext_skin.dds` -> `liveries/<id>.jpg` + bloc `visual.liveries`.

Usage : python import_ac_liveries.py --mod <dossier du mod> --vehicle <content/vehicles/id> [--default "<dossier de skin>"]
            [--texture Ext_skin.dds] [--material skin] [--max-texture 2048] [--quality 88] [--write]

Sans `--write`, affiche seulement le bloc JSON. Avec `--write`, écrit les JPEG et remplace `visual.liveries` de `vehicle.json`
(le reste du manifeste est conservé tel quel, ligne à ligne). Les livrées sont triées par numéro de voiture puis par nom.
Les dossiers de skin sans la texture demandée sont ignorés et signalés.
"""

import argparse
import json
import os
import re
import sys
import unicodedata

from PIL import Image

NAME_RE = re.compile(r"^(\d{4})\s+(\d+)\s+(.*)$")


def slug(text):
    text = re.sub(r"^\d{4}\s+", "", text)  # l'année du millésime n'identifie pas la livrée
    ascii_text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode()
    return re.sub(r"[^a-z0-9]+", "_", ascii_text.lower()).strip("_")


def display_name(skin, ui):
    """« #10 Alex Palou · DHL » à partir du nom de dossier et de ui_skin.json (pilote, numéro)."""
    match = NAME_RE.match(skin)
    number = str(ui.get("number") or (match.group(2) if match else "")).strip()
    rest = match.group(3) if match else skin
    driver = str(ui.get("drivername") or "").strip()
    if driver and rest.lower().startswith(driver.lower()):
        sponsor = rest[len(driver):].strip()
    else:
        sponsor = rest
    head = f"#{number} {driver}".strip() if driver else (f"#{number}" if number else "")
    return f"{head} · {sponsor}" if head and sponsor else (head or sponsor or skin)


def sort_key(item):
    number = re.match(r"#(\d+)", item["displayName"])
    return (int(number.group(1)) if number else 9999, item["displayName"].lower())


def convert(path, out, max_texture, quality):
    image = Image.open(path).convert("RGB")
    if max(image.size) > max_texture:
        image.thumbnail((max_texture, max_texture), Image.LANCZOS)
    image.save(out, "JPEG", quality=quality, subsampling=2, optimize=True)
    return image.size


def collect(mod, texture):
    skins = os.path.join(mod, "skins")
    found, skipped = [], []
    for skin in sorted(os.listdir(skins), key=str.lower):
        folder = os.path.join(skins, skin)
        if not os.path.isdir(folder):
            continue
        files = {f.lower(): f for f in os.listdir(folder)}
        if texture.lower() not in files:
            skipped.append(skin)
            continue
        ui = {}
        ui_path = os.path.join(folder, "ui_skin.json")
        if os.path.isfile(ui_path):
            try:
                with open(ui_path, "r", encoding="utf-8-sig") as f:
                    ui = json.load(f)
            except (ValueError, OSError):
                ui = {}
        found.append((skin, os.path.join(folder, files[texture.lower()]), ui))
    return found, skipped


def render_block(block):
    lines = ['    "liveries": {',
             f'      "material": {json.dumps(block["material"])},',
             f'      "default": {json.dumps(block["default"])},',
             '      "items": [']
    items = [f'        {json.dumps(item, ensure_ascii=False)}' for item in block["items"]]
    lines.append(",\n".join(items))
    lines += ['      ]', '    }']
    return "\n".join(lines)


def patch_manifest(path, block):
    """Remplace ou ajoute `visual.liveries` en fin de bloc `visual`, sans reformater le reste du fichier."""
    with open(path, "r", encoding="utf-8", newline="") as f:
        text = f.read()
    crlf = "\r\n" in text
    text = text.replace("\r\n", "\n")
    text = re.sub(r',\n    "liveries": \{.*?\n    \}(?=\n  \})', "", text, flags=re.S)
    match = re.search(r'\n  "visual": \{', text)
    if not match:
        raise SystemExit("bloc visual introuvable dans vehicle.json")
    end = text.index("\n  }", match.end())
    text = text[:end] + ",\n" + render_block(block) + text[end:]
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text.replace("\n", "\r\n") if crlf else text)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mod", required=True)
    parser.add_argument("--vehicle", required=True)
    parser.add_argument("--default", help="dossier de skin livré dans le GLB (livrée par défaut)")
    parser.add_argument("--texture", default="Ext_skin.dds")
    parser.add_argument("--material", default="skin", help="nom du matériau glTF dont la texture de base est remplacée")
    parser.add_argument("--max-texture", type=int, default=2048)
    parser.add_argument("--quality", type=int, default=88)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()

    found, skipped = collect(args.mod, args.texture)
    if not found:
        raise SystemExit("aucune livrée")
    items, seen = [], set()
    out_dir = os.path.join(args.vehicle, "liveries")
    for skin, path, ui in found:
        identifier = slug(skin)
        if identifier in seen:
            raise SystemExit(f"identifiant en double : {identifier}")
        seen.add(identifier)
        items.append({"id": identifier, "displayName": display_name(skin, ui), "texture": f"liveries/{identifier}.jpg"})
        if args.write:
            os.makedirs(out_dir, exist_ok=True)
            convert(path, os.path.join(out_dir, identifier + ".jpg"), args.max_texture, args.quality)
    items.sort(key=sort_key)
    default = slug(args.default) if args.default else items[0]["id"]
    if default not in seen:
        raise SystemExit(f"livrée par défaut inconnue : {default}")
    block = {"material": args.material, "default": default, "items": items}
    if args.write:
        patch_manifest(os.path.join(args.vehicle, "vehicle.json"), block)
    else:
        print(render_block(block))
    print(f"{len(items)} livrée(s), défaut {default}" + (f", ignorées : {', '.join(skipped)}" if skipped else ""), file=sys.stderr)


if __name__ == "__main__":
    main()
