"""Projection de points ISO sur l'axe de route (RoadAlignment.Project), plan XY seulement. numpy seulement."""
import json
import numpy as np

CELL = 16.0


class RoadFrames:
    """Repères exportés par `--road-frames` (road_frames.json)."""

    def __init__(self, data):
        self.stage = data["stage"]
        self.length = float(data["roadLengthMeters"])
        self.closed = bool(data["closed"])
        self.half_width = float(data["halfWidthMeters"])
        self.glb_to_iso = np.array(data["glbToIso"], dtype=np.float64).reshape(4, 4)
        self.frames = np.array(data["frames"], dtype=np.float64)  # station, x, y, z
        self.checks = np.array(data["checks"], dtype=np.float64).reshape(-1, 5)  # x, y, z, station, offset
        self._grid = None

    @classmethod
    def load(cls, path):
        with open(path, encoding="utf-8") as handle:
            return cls(json.load(handle))

    def grid(self):
        """Grille 2D de 16 m : segments inscrits dans chaque case à moins de h + 1 + 16 m."""
        if self._grid is None:
            radius = self.half_width + 1.0 + CELL
            xy = self.frames[:, 1:3]
            lo = np.minimum(xy[:-1], xy[1:]) - radius
            hi = np.maximum(xy[:-1], xy[1:]) + radius
            origin = lo.min(axis=0)
            cells = {}
            for i in range(len(xy) - 1):
                x0, y0 = np.floor((lo[i] - origin) / CELL).astype(int)
                x1, y1 = np.floor((hi[i] - origin) / CELL).astype(int)
                for cx in range(x0, x1 + 1):
                    for cy in range(y0, y1 + 1):
                        cells.setdefault((cx, cy), []).append(i)
            self._grid = (origin, {k: np.array(v) for k, v in cells.items()})
        return self._grid


def project(points_iso, frames):
    """(station[n], offset[n], dist[n]) ; hors grille : (-1, 1000, inf)."""
    points = np.asarray(points_iso, dtype=np.float64).reshape(-1, np.asarray(points_iso).shape[-1])[:, :2]
    n = len(points)
    station = np.full(n, -1.0)
    offset = np.full(n, 1000.0)
    dist = np.full(n, np.inf)
    origin, cells = frames.grid()
    a_all, b_all = frames.frames[:-1], frames.frames[1:]
    keys = np.floor((points - origin) / CELL).astype(int)
    order = np.lexsort((keys[:, 1], keys[:, 0]))
    start = 0
    while start < n:
        key = (keys[order[start], 0], keys[order[start], 1])
        end = start
        while end < n and (keys[order[end], 0], keys[order[end], 1]) == key:
            end += 1
        group = order[start:end]
        start = end
        segments = cells.get(key)
        if segments is None:
            continue
        # float32 comme RoadAlignment : les égalités de distance se départagent comme en C#.
        a, b = a_all[segments].astype(np.float32), b_all[segments].astype(np.float32)
        pts = points[group].astype(np.float32)
        d = b[:, 1:3] - a[:, 1:3]
        p = pts[:, None, :] - a[None, :, 1:3]
        dot = p[..., 0] * d[None, :, 0] + p[..., 1] * d[None, :, 1]
        t = np.clip(dot / (d[:, 0] * d[:, 0] + d[:, 1] * d[:, 1])[None], np.float32(0), np.float32(1))
        e = pts[:, None, :] - (a[None, :, 1:3] + d[None] * t[..., None])
        d2 = e[..., 0] * e[..., 0] + e[..., 1] * e[..., 1]
        best = d2.argmin(axis=1)  # premier segment en cas d'égalité
        rows = np.arange(len(group))
        tb, eb = t[rows, best], e[rows, best]
        db = d[best]
        station[group] = a[best, 0] + (b[best, 0] - a[best, 0]) * tb
        cross = db[:, 0] * eb[:, 1] - db[:, 1] * eb[:, 0]
        offset[group] = np.copysign(np.sqrt(d2[rows, best]), cross)
        dist[group] = np.sqrt(d2[rows, best])
    return station, offset, dist


def road_height(station, frames):
    """Interpolation linéaire de z entre les repères."""
    return np.interp(station, frames.frames[:, 0], frames.frames[:, 3])
