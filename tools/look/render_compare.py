"""Compare des captures de rendu (Unreal, Godot) à des cibles tirées de photos (plan 124, contrat-outil.md).

Usage : python -I tools/look/render_compare.py <commande> ...   (voir --help)
Dépendances : numpy, Pillow. Aucun moteur lancé.
"""
import argparse
import colorsys
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
CONFIG = os.path.join(HERE, "render_reference.json")
LUMA = (0.2126, 0.7152, 0.0722)
FAMILIES = ("asphalte", "beton", "herbe", "feuillage", "ciel")
REQUIRED = ("asphalte", "herbe", "feuillage")
HUE_FAMILIES = ("herbe", "feuillage")
BORROW_FROM = "long_beach"
CAPTURE_DIRS = {"unreal": "captures/rendu-unreal", "godot": "captures/rendu-piste"}


# ---------- mesures ----------

def load(path):
    with Image.open(path) as im:
        return np.asarray(im.convert("RGB"), dtype=np.float64) / 255.0


def luma(a):
    return a[..., 0] * LUMA[0] + a[..., 1] * LUMA[1] + a[..., 2] * LUMA[2]


def image_stats(a):
    y = luma(a).ravel()
    p = np.percentile(y, [2, 10, 50, 90, 98])
    return {"moy": float(y.mean()), "p2": float(p[0]), "p10": float(p[1]), "p50": float(p[2]),
            "p90": float(p[3]), "p98": float(p[4]),
            "noir": float((y < 0.02).mean() * 100.0), "brule": float((y > 0.98).mean() * 100.0)}


def zone_pixels(a, rect):
    h, w = a.shape[:2]
    x0, y0, x1, y1 = rect
    return a[int(math.floor(y0 * h)):int(math.ceil(y1 * h)), int(math.floor(x0 * w)):int(math.ceil(x1 * w))]


def zone_color(a, rect):
    px = zone_pixels(a, rect).reshape(-1, 3)
    return tuple(float(v) for v in np.median(px, axis=0))


def color_values(c):
    mx, mn = max(c), min(c)
    sat = 0.0 if mx < 0.05 else (mx - mn) / mx
    hue = 0.0 if sat < 0.05 else colorsys.rgb_to_hsv(*c)[0] * 360.0
    return {"luma": sum(c[i] * LUMA[i] for i in range(3)), "saturation": sat, "hue": hue}


def hue_diff(a, b):
    return ((a - b + 180.0) % 360.0) - 180.0


def to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def albedo(c):
    return sum(to_linear(c[i]) * LUMA[i] for i in range(3))


def family_value(colors):
    """Médiane, sur les zones, de luma, saturation et hue."""
    vals = [color_values(c) for c in colors]
    return {k: float(np.median([v[k] for v in vals])) for k in ("luma", "saturation", "hue")}


# ---------- configuration ----------

def read_config(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def write_config(path, cfg):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, indent=2, ensure_ascii=False)
        f.write("\n")


def photos_root(cfg, override):
    root = override or cfg["photosRoot"]
    return root if os.path.isabs(root) else os.path.normpath(os.path.join(ROOT, root))


def circuits_of(cfg, name):
    if name:
        if name not in cfg["circuits"]:
            raise SystemExit("circuit inconnu : " + name)
        return [name]
    return list(cfg["circuits"])


def photo_path(cfg, root, circuit, f):
    return os.path.join(root, circuit, "rendu", f)


# ---------- commandes ----------

def list_images(folder):
    return sorted(n for n in os.listdir(folder) if n.lower().endswith((".png", ".jpg", ".jpeg")))


def cmd_stats(args):
    keys = ("moy", "p2", "p10", "p50", "p90", "p98", "noir", "brule")
    rows = []
    for n in list_images(args.dossier):
        s = image_stats(load(os.path.join(args.dossier, n)))
        rows.append(s)
        print(n + " " + " ".join("%s=%.2f" % (k, s[k]) if k in ("noir", "brule") else "%s=%.3f" % (k, s[k]) for k in keys))
    if rows:
        m = {k: float(np.mean([r[k] for r in rows])) for k in keys}
        print("MOYENNE " + " ".join("%s=%.2f" % (k, m[k]) if k in ("noir", "brule") else "%s=%.3f" % (k, m[k]) for k in keys))
    return 0


def cmd_sheet(args):
    names = list_images(args.dossier)
    tw = 640
    for i in range(0, len(names), 6):
        tiles = []
        for n in names[i:i + 6]:
            with Image.open(os.path.join(args.dossier, n)) as im:
                im = im.convert("RGB")
                th = max(1, round(im.height * tw / im.width))
                t = im.resize((tw, th))
            ImageDraw.Draw(t).text((6, 6), n, fill=(255, 255, 0))
            tiles.append(t)
        th = max(t.height for t in tiles)
        sheet = Image.new("RGB", (tw * 3, th * 2), (0, 0, 0))
        for j, t in enumerate(tiles):
            sheet.paste(t, ((j % 3) * tw, (j // 3) * th))
        out = "%s-%d.png" % (args.out, i // 6 + 1)
        sheet.save(out)
        print(out)
    return 0


def cmd_zones(args):
    cfg = read_config(args.config)
    c = cfg["circuits"][args.circuit]
    if args.photo:
        entry = next(p for p in c["photos"] if p["file"] == args.photo)
        path = photo_path(cfg, photos_root(cfg, args.photos), args.circuit, args.photo)
    else:
        entry = next(v for v in c["views"] if v["name"] == args.view)
        path = args.image
    with Image.open(path) as im:
        im = im.convert("RGB")
    d = ImageDraw.Draw(im)
    for z in entry["zones"]:
        x0, y0, x1, y1 = z["rect"]
        box = (x0 * im.width, y0 * im.height, x1 * im.width - 1, y1 * im.height - 1)
        d.rectangle(box, outline=(255, 0, 0), width=2)
        d.text((box[0] + 4, box[1] + 4), z["family"], fill=(255, 255, 0))
    im.save(args.out)
    return 0


def photo_family_colors(cfg, root, circuit):
    """famille -> liste de couleurs de zones ; None si une photo manque."""
    out = {}
    for p in cfg["circuits"][circuit]["photos"]:
        path = photo_path(cfg, root, circuit, p["file"])
        if not os.path.isfile(path):
            print("PHOTO ABSENTE " + path)
            return None
        a = load(path)
        for z in p["zones"]:
            out.setdefault(z["family"], []).append(zone_color(a, z["rect"]))
    return out


def cmd_targets(args):
    cfg = read_config(args.config)
    root = photos_root(cfg, args.photos)
    names = circuits_of(cfg, args.circuit)
    result = {}
    for c in names:
        cols = photo_family_colors(cfg, root, c)
        if cols is None:
            return 2
        stats = [image_stats(load(photo_path(cfg, root, c, p["file"])))
                 for p in cfg["circuits"][c]["photos"] if p["file"].startswith("utilisateur_")]
        result[c] = ({f: family_value(v) for f, v in cols.items()},
                     {k: float(np.median([s[k] for s in stats])) for k in ("p2", "p50", "p98")} if stats else None)
    code = 0
    for c in names:
        fams, _ = result[c]
        for f in FAMILIES:
            if f in fams:
                v = fams[f]
                print("%s %s luma=%.3f saturation=%.3f hue=%.1f" % (c, f, v["luma"], v["saturation"], v["hue"]))
            elif f == "ciel" and BORROW_FROM in result and "ciel" in result[BORROW_FROM][0]:
                v = result[BORROW_FROM][0]["ciel"]
                print("%s ciel luma=%.3f saturation=%.3f hue=%.1f (emprunt %s)" % (c, v["luma"], v["saturation"], v["hue"], BORROW_FROM))
            elif f in REQUIRED:
                print("MANQUE %s %s" % (c, f))
                code = 1
    if args.write:
        for c in names:
            fams, img = result[c]
            t = {}
            if img:
                t["image"] = {k: round(v, 6) for k, v in img.items()}
            t["families"] = {f: {k: round(x, 6) for k, x in v.items()} for f, v in fams.items()}
            cfg["circuits"][c]["targets"] = t
        write_config(args.config, cfg)
    return code


def capture_dir(args):
    if args.captures:
        return args.captures
    return os.path.join(ROOT, CAPTURE_DIRS[args.client], args.tag)


def view_captures(cfg, args, circuit):
    """[(vue, image)] ou None si une capture manque."""
    folder = capture_dir(args)
    out = []
    for v in cfg["circuits"][circuit]["views"]:
        path = os.path.join(folder, "%s-%s-%s.png" % (circuit, args.state, v["name"]))
        if not os.path.isfile(path):
            print("CAPTURE ABSENTE " + path)
            return None
        out.append((v, load(path)))
    return out


def judge(ok):
    return "OK" if ok else "ECHEC"


def cmd_compare(args):
    cfg = read_config(args.config)
    th = cfg["thresholds"]
    lines = []
    fails = {}
    missing = False
    for c in circuits_of(cfg, args.circuit):
        caps = view_captures(cfg, args, c)
        if caps is None:
            missing = True
            continue
        targets = cfg["circuits"][c].get("targets", {})
        tfam = dict(targets.get("families", {}))
        if "ciel" not in tfam:
            b = cfg["circuits"].get(BORROW_FROM, {}).get("targets", {}).get("families", {}).get("ciel")
            if b:
                tfam["ciel"] = b
        n = 0
        for f in FAMILIES:
            if f not in tfam:
                continue
            colors = [zone_color(a, z["rect"]) for v, a in caps for z in v["zones"] if z["family"] == f]
            if not colors:
                lines.append("%s %s aucune zone info" % (c, f))
                continue
            m = family_value(colors)
            t = tfam[f]
            for g in ("luma", "saturation", "hue"):
                if g == "hue":
                    e = hue_diff(m[g], t[g])
                    judged = f in HUE_FAMILIES and t["saturation"] >= 0.15
                    ok = abs(e) <= th["hueDeg"]
                    fmt = "%s %s cible=%.2f mesure=%.2f ecart=%+.2f %s"
                else:
                    e = m[g] - t[g]
                    judged = True
                    ok = abs(e) <= th[g]
                    fmt = "%s %s cible=%.5f mesure=%.5f ecart=%+.5f %s"
                verdict = judge(ok) if judged else "info"
                if judged and not ok:
                    n += 1
                lines.append(fmt % (f, g, t[g], m[g], e, verdict))
        stats = [image_stats(a) for _, a in caps]
        timg = targets.get("image")
        for k in ("p2", "p50", "p98"):
            m = float(np.mean([s[k] for s in stats]))
            if timg and k in timg:
                e = m - timg[k]
                ok = abs(e) <= th["percentile"]
                n += 0 if ok else 1
                lines.append("%s cible=%.5f mesure=%.5f ecart=%+.5f %s" % (k, timg[k], m, e, judge(ok)))
            else:
                lines.append("%s cible=- mesure=%.5f ecart=- info" % (k, m))
        for k, key in (("noir", "blackPct"), ("brule", "burnedPct")):
            m = max(s[k] for s in stats)
            ok = m <= th[key]
            n += 0 if ok else 1
            lines.append("%s cible=%.2f mesure=%.2f ecart=%+.2f %s" % (k, th[key], m, m - th[key], judge(ok)))
        fails[c] = n
        lines.append("RESULTAT %s %s : %s" % (c, args.client, "OK" if n == 0 else "ECHEC (%d)" % n))
    text = "\n".join(lines)
    print(text)
    if args.out:
        with open(args.out, "w", encoding="utf-8", newline="\n") as f:
            f.write(text + "\n")
    if missing:
        return 2
    return 0 if all(v == 0 for v in fails.values()) else 1


def cmd_albedo(args):
    cfg = read_config(args.config)
    args.client = args.client if hasattr(args, "client") else "unreal"
    bad = False
    missing = False
    for c in circuits_of(cfg, args.circuit):
        caps = view_captures(cfg, args, c)
        if caps is None:
            missing = True
            continue
        for f in FAMILIES:
            vals = [albedo(zone_color(a, z["rect"])) for v, a in caps for z in v["zones"] if z["family"] == f]
            if not vals or f not in cfg["albedoRanges"]:
                continue
            lo, hi = cfg["albedoRanges"][f]
            m = float(np.median(vals))
            ok = lo <= m <= hi
            bad = bad or not ok
            print("%s %s albedo=%.5f plage=[%s ; %s] %s" % (c, f, m, lo, hi, judge(ok)))
    if missing:
        return 2
    return 1 if bad else 0


def build_parser():
    p = argparse.ArgumentParser(description="Compare des captures de rendu à des cibles tirées de photos.")
    p.add_argument("--config", default=CONFIG, help="fichier render_reference.json")
    sub = p.add_subparsers(dest="cmd", required=True)
    s = sub.add_parser("stats", help="statistiques de luma de chaque image d'un dossier")
    s.add_argument("dossier")
    s = sub.add_parser("sheet", help="planches-contact 3x2 des images d'un dossier")
    s.add_argument("dossier")
    s.add_argument("--out", required=True)
    s = sub.add_parser("zones", help="dessine les zones d'une photo ou d'une vue pour contrôle")
    s.add_argument("--circuit", required=True)
    s.add_argument("--photo")
    s.add_argument("--view")
    s.add_argument("--image")
    s.add_argument("--photos")
    s.add_argument("--out", required=True)
    s = sub.add_parser("targets", help="calcule (et avec --write range) les cibles depuis les photos")
    s.add_argument("--circuit")
    s.add_argument("--photos", help="racine des photos")
    s.add_argument("--write", action="store_true")
    for name, hlp in (("compare", "compare les captures d'un client aux cibles"),
                      ("albedo", "contrôle l'albédo de captures du tampon de couleur de base")):
        s = sub.add_parser(name, help=hlp)
        if name == "compare":
            s.add_argument("--client", required=True, choices=("unreal", "godot"))
            s.add_argument("--out")
        s.add_argument("--tag", required=True)
        s.add_argument("--circuit")
        s.add_argument("--state", default="sec")
        s.add_argument("--captures", help="dossier contenant directement les captures")
    return p


def main(argv=None):
    args = build_parser().parse_args(argv)
    if args.cmd == "albedo":
        args.client = "unreal"
    return {"stats": cmd_stats, "sheet": cmd_sheet, "zones": cmd_zones, "targets": cmd_targets,
            "compare": cmd_compare, "albedo": cmd_albedo}[args.cmd](args)


if __name__ == "__main__":
    sys.exit(main())
