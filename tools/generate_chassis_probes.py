"""Sample bodywork contact points (chassisGroundProbes) from a static vehicle GLB in ISO 8855.

The underside of the body is sampled on a grid by vertical rays, outside the wheel volumes.
The outline adds the extreme points of the bumpers, splitter and sills. The top of the body
gives the points that touch the ground when the car rolls over. The output uses the manifest
frame: origin on the ground at the axle midpoint, +X forward, +Y left, +Z up.
"""

import argparse
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))  # nécessaire avec python -I

from analyze_vehicle_aero import matching_nodes
from glb_geometry import GlbGeometry


def load(args):
    geometry = GlbGeometry(args.glb)
    wheel_nodes = matching_nodes(geometry.document, args.wheel_pattern)
    excluded = set().union(*(matching_nodes(geometry.document, pattern) for pattern in args.exclude))
    pieces = [(index, triangles) for index in geometry.mesh_nodes if index not in excluded
              for _, triangles in geometry.parts(index)]
    if not pieces:
        raise ValueError("No mesh triangles selected.")
    every = np.concatenate([part for _, part in pieces])
    lower, upper = every.min(axis=(0, 1)), every.max(axis=(0, 1))
    # Same normalization as analyze_vehicle_aero.py and VehicleModelNormalizer.gd.
    factor = args.length / (upper[0] - lower[0]) if args.length else 1
    origin = np.array([(upper[0] + lower[0]) / 2, (upper[1] + lower[1]) / 2, lower[2]])
    scales = factor * np.array([args.longitudinal_scale, args.lateral_scale, 1])
    shift = np.array([args.axle_midpoint, 0, 0])
    body = [(part - origin) * scales - shift for index, part in pieces if index not in wheel_nodes]
    wheels = [(part - origin) * scales - shift for index, part in pieces if index in wheel_nodes]
    if not body or not wheels:
        raise ValueError("The wheel pattern must match the wheels and leave the body.")
    return np.concatenate(body), np.concatenate(wheels).reshape(-1, 3)


def wheel_boxes(wheels, margin):
    boxes = []
    for front in (True, False):
        for left in (True, False):
            mask = ((wheels[:, 0] > 0) == front) & ((wheels[:, 1] > 0) == left)
            if mask.any():
                corner = wheels[mask]
                boxes.append((corner[:, 0].min() - margin, corner[:, 0].max() + margin,
                              corner[:, 1].min() - margin, corner[:, 1].max() + margin))
    return boxes


class VerticalRays:
    """Lowest and highest body surface along a vertical line."""

    def __init__(self, triangles):
        self.triangles = triangles
        xy = triangles[:, :, :2]
        self.low, self.high = xy.min(axis=1), xy.max(axis=1)

    def heights(self, x, y):
        mask = ((self.low[:, 0] <= x) & (self.high[:, 0] >= x) &
                (self.low[:, 1] <= y) & (self.high[:, 1] >= y))
        candidates = self.triangles[mask]
        if not len(candidates):
            return None
        a, b, c = candidates[:, 0], candidates[:, 1], candidates[:, 2]
        ab, ac = b[:, :2] - a[:, :2], c[:, :2] - a[:, :2]
        q = np.array([x, y]) - a[:, :2]
        den = ab[:, 0] * ac[:, 1] - ab[:, 1] * ac[:, 0]
        valid = np.abs(den) > 1e-12
        den = np.where(valid, den, 1)
        wb = (q[:, 0] * ac[:, 1] - q[:, 1] * ac[:, 0]) / den
        wc = (ab[:, 0] * q[:, 1] - ab[:, 1] * q[:, 0]) / den
        hit = valid & (wb >= -1e-6) & (wc >= -1e-6) & (wb + wc <= 1 + 1e-6)
        if not hit.any():
            return None
        z = (a[:, 2] + wb * (b[:, 2] - a[:, 2]) + wc * (c[:, 2] - a[:, 2]))[hit]
        return float(z.min()), float(z.max())


def sample(body, boxes, spacing, outline_step, top_spacing):
    rays = VerticalRays(body)
    lower, upper = body.min(axis=(0, 1)), body.max(axis=(0, 1))

    def in_wheel(x, y):
        return any(x0 <= x <= x1 and y0 <= y <= y1 for x0, x1, y0, y1 in boxes)

    def grid(step, low, high):
        count = max(1, int(np.floor((high - low) / step)))
        return low + (high - low - (count - 1) * step) / 2 + step * np.arange(count)

    points = []
    # Underside grid.
    for x in grid(spacing, lower[0], upper[0]):
        for y in grid(spacing, lower[1], upper[1]):
            if not in_wheel(x, y) and (z := rays.heights(x, y)):
                points.append((x, y, z[0]))
    # Outline: the outermost lowest point of each row and column, outside the wheels.
    for x in grid(spacing, lower[0], upper[0]):
        for side in (1, -1):
            for y in np.arange(upper[1] if side > 0 else lower[1], 0, -side * outline_step):
                if (z := rays.heights(x, y)) and not in_wheel(x, y):
                    points.append((x, y, z[0]))
                    points.append((x, y, z[1]))
                    break
    for y in grid(spacing, lower[1], upper[1]):
        for end in (1, -1):
            for x in np.arange(upper[0] if end > 0 else lower[0], 0, -end * outline_step):
                if (z := rays.heights(x, y)) and not in_wheel(x, y):
                    points.append((x, y, z[0]))
                    break
    # Top of the body, for a rollover.
    for x in grid(top_spacing, lower[0], upper[0]):
        for y in grid(top_spacing, lower[1], upper[1]):
            if z := rays.heights(x, y):
                points.append((x, y, z[1]))

    kept = []
    for point in points:
        if all(np.linalg.norm(np.subtract(point, other)) >= spacing * .4 for other in kept):
            kept.append(point)
    return kept


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("glb", type=Path)
    parser.add_argument("--length", type=float, help="Length used to uniformly normalize the GLB")
    parser.add_argument("--axle-midpoint", type=float, default=0,
                        help="Scaled X coordinate of the axle midpoint, subtracted from every point")
    parser.add_argument("--longitudinal-scale", type=float, default=1)
    parser.add_argument("--lateral-scale", type=float, default=1)
    parser.add_argument("--wheel-pattern", default=r"wheel|tire|tyre|pneu|jante")
    parser.add_argument("--exclude", action="append", default=[], help="Exclude all nodes matching this regex")
    parser.add_argument("--wheel-margin", type=float, default=.04, help="Clearance kept around the wheel boxes (m)")
    parser.add_argument("--spacing", type=float, default=.32, help="Underside grid step (m)")
    parser.add_argument("--top-spacing", type=float, default=.6, help="Top grid step (m)")
    parser.add_argument("--outline-step", type=float, default=.01, help="Search step for the outline (m)")
    parser.add_argument("--max-points", type=int, default=96)
    parser.add_argument("--friction", type=float, default=.45)
    parser.add_argument("--restitution", type=float, default=.04)
    args = parser.parse_args()

    body, wheels = load(args)
    boxes = wheel_boxes(wheels, args.wheel_margin)
    spacing, top_spacing = args.spacing, args.top_spacing
    while len(points := sample(body, boxes, spacing, args.outline_step, top_spacing)) > args.max_points:
        spacing *= 1.1
        top_spacing *= 1.1
    points.sort(key=lambda p: (p[2] > .5, -p[0], -p[1]))
    lines = ",\n".join(f"        [{x:.3f}, {y:.3f}, {z:.3f}]" for x, y, z in points)
    print(f'    "chassisGroundProbes": {{\n      "friction": {args.friction}, "restitution": {args.restitution},\n'
          f'      "pointsMeters": [\n{lines}\n      ]\n    }},')
    summary = {"points": len(points), "spacingMeters": round(spacing, 3), "topSpacingMeters": round(top_spacing, 3),
               "lowestMeters": round(min(p[2] for p in points), 3), "wheelBoxes": [[round(v, 3) for v in b] for b in boxes]}
    print(json.dumps(summary), file=__import__("sys").stderr)


if __name__ == "__main__":
    main()
