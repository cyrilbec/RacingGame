"""Measure aerodynamic reference geometry from a static vehicle GLB in ISO 8855."""

import argparse
import json
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))  # nécessaire avec python -I

from glb_geometry import GlbGeometry


def descendants(document, indices):
    result = set(indices)
    for index in indices:
        result.update(descendants(document, document["nodes"][index].get("children", [])))
    return result


def matching_nodes(document, pattern):
    return descendants(document, [
        index for index, node in enumerate(document["nodes"])
        if re.search(pattern, node.get("name", ""), re.IGNORECASE)
    ])


def bounds(triangles):
    return triangles.min(axis=(0, 1)), triangles.max(axis=(0, 1))


def projected_area(triangles, resolution):
    lower, upper = bounds(triangles)
    size = np.ceil((upper - lower)[1:] / resolution).astype(int) + 3
    if int(size[0]) * int(size[1]) > 64_000_000:
        raise ValueError("Raster too large. Check model scale or increase --pixel-meters.")
    grid = Image.new("1", tuple(size))
    draw = ImageDraw.Draw(grid)
    yz = (triangles[:, :, 1:] - lower[1:]) / resolution + 1
    # Ignore edge-on faces. The raster stores the union, including overlapping meshes.
    ab, ac = yz[:, 1] - yz[:, 0], yz[:, 2] - yz[:, 0]
    visible = np.abs(ab[:, 0] * ac[:, 1] - ab[:, 1] * ac[:, 0]) > 1e-8
    for triangle in yz[visible]:
        draw.polygon([tuple(vertex) for vertex in triangle], fill=1)
    return int(np.asarray(grid).sum()) * resolution ** 2


def analyze(args):
    geometry = GlbGeometry(args.glb)
    if args.list_nodes:
        return [{"index": i, "name": node.get("name", "")} for i, (node, _) in geometry.mesh_nodes.items()]
    wheel_nodes = matching_nodes(geometry.document, args.wheel_pattern)
    wing_nodes = matching_nodes(geometry.document, args.wing_pattern)
    selected = set(geometry.mesh_nodes) - set().union(
        *(matching_nodes(geometry.document, pattern) for pattern in args.exclude))
    pieces = [(index, triangles) for index in geometry.mesh_nodes if index in selected
              for _, triangles in geometry.parts(index)]
    if not pieces:
        raise ValueError("No mesh triangles selected.")
    all_triangles = np.concatenate([part for _, part in pieces])
    lower, upper = bounds(all_triangles)
    if upper[0] <= lower[0]:
        raise ValueError("The model must have positive length along ISO X.")
    factor = args.length / (upper[0] - lower[0]) if args.length else 1
    origin = np.array([(upper[0] + lower[0]) / 2, (upper[1] + lower[1]) / 2, lower[2]])
    scales = factor * np.array([args.longitudinal_scale, args.lateral_scale, 1])
    shift = np.array([args.axle_midpoint, 0, 0])
    pieces = [(index, (part - origin) * scales - shift) for index, part in pieces]
    silhouette = np.concatenate([part for _, part in pieces])
    body_parts = [part for index, part in pieces if index not in wheel_nodes]
    if not body_parts:
        raise ValueError("The wheel pattern matches the entire model.")
    body = np.concatenate(body_parts)
    body_min, body_max = bounds(body)
    lower, upper = bounds(silhouette)
    result = {
        "frontalAreaM2": projected_area(silhouette, args.pixel_meters),
        "pixelMeters": args.pixel_meters,
        "dimensionsIsoMeters": (upper - lower).tolist(),
        "bodyClearanceMeters": float(body_min[2]) if wheel_nodes else None,
        "bodyExtentsXMeters": [float(body_min[0]), float(body_max[0])],
        "frontOverhangMeters": float(body_max[0]) - args.wheelbase / 2,
        "rearOverhangMeters": -float(body_min[0]) - args.wheelbase / 2,
        "excludedWheelMeshCount": len(selected & wheel_nodes),
    }
    wings = [part for index, part in pieces if index in wing_nodes]
    if not wings and args.wing_region is not None:
        aft, above = args.wing_region
        # Isolate an identifiable rear wing even when the exporter merged meshes by material.
        for index, part in pieces:
            selected_faces = part[((part[:, :, 0] <= aft) & (part[:, :, 2] >= above)).all(axis=1)]
            if len(selected_faces):
                wings.append(selected_faces)
                wing_nodes.add(index)
    if wings:
        wing_min, wing_max = bounds(np.concatenate(wings))
        result["wingBoundsCenterMeters"] = ((wing_min + wing_max) / 2).tolist()
        result["wingSpanMeters"] = float(wing_max[1] - wing_min[1])
        result["wingMeshNodes"] = sorted(selected & wing_nodes)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("glb", type=Path)
    parser.add_argument("--length", type=float, help="Length used to uniformly normalize the GLB")
    parser.add_argument("--wheelbase", type=float, help="Final in-game wheelbase")
    parser.add_argument("--axle-midpoint", type=float, default=0,
                        help="ISO X of axle midpoint after centering/scaling, before recentering on axles")
    parser.add_argument("--longitudinal-scale", type=float, default=1)
    parser.add_argument("--lateral-scale", type=float, default=1)
    parser.add_argument("--pixel-meters", type=float, default=.001)
    parser.add_argument("--wheel-pattern", default=r"wheel|tire|tyre|pneu|jante")
    parser.add_argument("--wing-pattern", default=r"wing|spoiler|aileron")
    parser.add_argument("--wing-region", type=float, nargs=2, metavar=("MAX_X", "MIN_Z"),
                        help="Fallback aft/high search region in final ISO coordinates")
    parser.add_argument("--exclude", action="append", default=[], help="Exclude all nodes matching this regex")
    parser.add_argument("--list-nodes", action="store_true")
    args = parser.parse_args()
    if not args.list_nodes and (args.wheelbase is None or not all(
            np.isfinite(value) and value > 0 for value in (args.wheelbase, args.pixel_meters,
                args.longitudinal_scale, args.lateral_scale, args.length if args.length is not None else 1))
            or not np.isfinite(args.axle_midpoint)):
        parser.error("Provide --wheelbase and finite, positive length, scale and resolution values.")
    try:
        print(json.dumps(analyze(args), indent=2))
    except (OSError, ValueError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
