"""Planche des captures d'un circuit : une vignette légendée par PNG.

    python -I tools/content/assetto_corsa/contact_sheet.py <dossier de captures> <planche.png> [--columns 4]
"""
import argparse
from pathlib import Path

from PIL import Image, ImageDraw

WIDTH, HEIGHT, HEADER, GAP = 640, 360, 18, 4


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--columns", type=int, default=4)
    args = parser.parse_args()
    files = sorted(args.folder.glob("*.png"))
    if not files:
        raise SystemExit(f"Aucune capture dans {args.folder}")
    rows = (len(files) + args.columns - 1) // args.columns
    sheet = Image.new("RGB", (args.columns * (WIDTH + GAP), rows * (HEIGHT + HEADER + GAP)), "black")
    draw = ImageDraw.Draw(sheet)
    for index, path in enumerate(files):
        x, y = index % args.columns * (WIDTH + GAP), index // args.columns * (HEIGHT + HEADER + GAP)
        with Image.open(path) as image:
            sheet.paste(image.convert("RGB").resize((WIDTH, HEIGHT), Image.LANCZOS), (x, y + HEADER))
        draw.text((x + 4, y + 3), path.stem, fill="white")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(args.output)
    print(f"{args.output} : {len(files)} vue(s)")


if __name__ == "__main__":
    main()
