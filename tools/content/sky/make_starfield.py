#!/usr/bin/env python3
"""Génère content/sky/stars_equatorial.exr et content/sky/moon_albedo.png.

Sources (lues seulement depuis le cache, aucun réseau) :
- tools/content/sky/cache/bsc5/bsc5.dat : Yale Bright Star Catalogue 5e éd. (format Yale, 9 110 entrées).
- tools/content/sky/cache/moon/moon_lroc_color_4k.tif : NASA SVS CGI Moon Kit (LROC colour, 4096x2048).

Usage : python tools/content/sky/make_starfield.py [--cache DIR] [--out DIR]
Le contrat est content/sky/... : voir docs/plans/archives/89-nuit-lune/contrat-ciel-contenu.md.
"""
import argparse
import io
import math
from pathlib import Path

import numpy as np

W, H = 8192, 4096          # carte équirectangulaire des étoiles
MAG_MAX = 6.5              # magnitude limite retenue
SIGMA = 0.6                # écart-type de la tache, en texels
RADIUS = 2                 # demi-largeur de la tache, en texels
SIRIUS_HR = 2491           # Alp CMa
MOON_W, MOON_H = 1024, 512
SIRIUS_RA, SIRIUS_DEC = 101.29, -16.72   # contrôle (J2000, degrés)

ROOT = Path(__file__).resolve().parents[3]
CACHE = Path(__file__).resolve().parent / "cache"


def parse_bsc5(path):
    """Lit le format Yale BSC5 (colonnes fixes) : (HR, alpha J2000 deg, delta J2000 deg, V, B-V)."""
    stars = []
    with open(path, encoding="latin-1") as f:
        for line in f:
            if len(line) < 115:
                continue
            try:
                v = float(line[102:107])
            except ValueError:
                continue  # magnitude absente
            try:
                bv = float(line[110:115])
            except ValueError:
                bv = 0.6  # indice absent : blanc-jaune du Soleil
            ra = (float(line[75:77]) + float(line[77:79]) / 60 + float(line[79:83]) / 3600) * 15
            sign = -1.0 if line[83] == "-" else 1.0
            dec = sign * (float(line[84:86]) + float(line[86:88]) / 60 + float(line[88:90]) / 3600)
            stars.append((int(line[0:4]), ra, dec, v, bv))
    return stars


def kelvin_to_srgb(t_kelvin):
    """Approximation de corps noir (Tanner Helland), sRGB 0..1."""
    t = min(max(t_kelvin, 1000.0), 40000.0) / 100.0
    if t <= 66:
        r = 255.0
        g = 99.4708025861 * math.log(t) - 161.1195681661
    else:
        r = 329.698727446 * (t - 60) ** -0.1332047592
        g = 288.1221695283 * (t - 60) ** -0.0755148492
    if t >= 66:
        b = 255.0
    elif t <= 19:
        b = 0.0
    else:
        b = 138.5177312231 * math.log(t - 10) - 305.0447927307
    return [min(max(c, 0.0), 255.0) / 255.0 for c in (r, g, b)]


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def bv_to_linear_rgb(bv):
    """Couleur linéaire de luminance 1 pour un indice B-V (température de Ballesteros)."""
    bv = min(max(bv, -0.4), 2.0)
    t = 4600.0 * (1.0 / (0.92 * bv + 1.7) + 1.0 / (0.92 * bv + 0.62))
    rgb = [srgb_to_linear(c) for c in kelvin_to_srgb(t)]
    y = 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2]
    return [c / y for c in rgb]


def ra_dec_to_texel(ra, dec):
    """Équirectangulaire équatoriale : ascension droite croissante vers la gauche (vue de l'intérieur)."""
    x = ((360.0 - ra) / 360.0 * W) % W
    y = (90.0 - dec) / 180.0 * H
    return x, y


def build_starfield(stars):
    img = np.zeros((H, W, 3), np.float32)
    kept = 0
    for _hr, ra, dec, v, bv in stars:
        if v > MAG_MAX:
            continue
        kept += 1
        flux = 10.0 ** (-0.4 * v)   # magnitude 0 = 1.0
        rgb = bv_to_linear_rgb(bv)
        cx, cy = ra_dec_to_texel(ra, dec)
        ix, iy = int(math.floor(cx)), int(math.floor(cy))
        for dy in range(-RADIUS, RADIUS + 1):
            py = iy + dy
            if py < 0 or py >= H:
                continue
            ddy = (py + 0.5) - cy
            for dx in range(-RADIUS, RADIUS + 1):
                px = (ix + dx) % W
                ddx = (ix + dx + 0.5) - cx
                w = math.exp(-(ddx * ddx + ddy * ddy) / (2 * SIGMA * SIGMA))
                img[py, px, 0] += rgb[0] * flux * w
                img[py, px, 1] += rgb[1] * flux * w
                img[py, px, 2] += rgb[2] * flux * w
    return img, kept


def write_exr(path, img):
    import Imath
    import OpenEXR

    header = OpenEXR.Header(W, H)
    header["compression"] = Imath.Compression(Imath.Compression.ZIP_COMPRESSION)
    half = Imath.Channel(Imath.PixelType(Imath.PixelType.HALF))
    header["channels"] = {"R": half, "G": half, "B": half}
    out = OpenEXR.OutputFile(str(path), header)
    h16 = img.astype(np.float16)
    out.writePixels({"R": h16[:, :, 0].tobytes(), "G": h16[:, :, 1].tobytes(), "B": h16[:, :, 2].tobytes()})
    out.close()


def make_moon(src, dst):
    from PIL import Image, ImageCms

    im = Image.open(src)
    icc = im.info.get("icc_profile")
    im = im.convert("RGB")
    if icc:
        srgb = ImageCms.createProfile("sRGB")
        im = ImageCms.profileToProfile(im, ImageCms.ImageCmsProfile(io.BytesIO(icc)), srgb, outputMode="RGB")
    im = im.resize((MOON_W, MOON_H), Image.Resampling.BOX)
    im.save(dst, optimize=True)
    return icc is not None


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--cache", type=Path, default=CACHE)
    ap.add_argument("--out", type=Path, default=ROOT / "content" / "sky")
    args = ap.parse_args()

    bsc = args.cache / "bsc5" / "bsc5.dat"
    moon = args.cache / "moon" / "moon_lroc_color_4k.tif"
    args.out.mkdir(parents=True, exist_ok=True)

    stars = parse_bsc5(bsc)
    sirius = [s for s in stars if s[0] == SIRIUS_HR]
    if len(stars) < 9000 or not sirius:
        raise SystemExit(f"Catalogue inattendu : {len(stars)} entrées, Sirius {'trouvé' if sirius else 'absent'}.")
    _, sra, sdec, sv, _ = sirius[0]
    sx, sy = ra_dec_to_texel(SIRIUS_RA, SIRIUS_DEC)
    print(f"Catalogue : {len(stars)} entrées ; Sirius HR{SIRIUS_HR} : alpha {sra:.2f}, delta {sdec:.2f}, V {sv:.2f}")
    print(f"Sirius (alpha {SIRIUS_RA}, delta {SIRIUS_DEC}) en texels : x {sx:.1f}, y {sy:.1f}")

    img, kept = build_starfield(stars)
    print(f"Étoiles retenues (V <= {MAG_MAX}) : {kept}")
    ix, iy = int(sx), int(sy)
    print(f"Valeur au pixel de Sirius : {img[iy, ix].round(3).tolist()}")
    write_exr(args.out / "stars_equatorial.exr", img)

    icc = make_moon(moon, args.out / "moon_albedo.png")
    print(f"Lune : {MOON_W}x{MOON_H} (profil ICC source converti : {'oui' if icc else 'non, déjà sRGB'})")
    print(f"Fichiers écrits dans {args.out}")


if __name__ == "__main__":
    main()
