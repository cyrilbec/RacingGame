"""Atlas animé de la fumée des pneus : tools/unreal/textures/smoke_flipbook.png, 8 x 8 images d'une bouffée qui roule,
gonfle et se déchire (âge 0 -> 1, de gauche à droite puis de haut en bas). RG = normale (x à droite, y vers le bas de
l'image), B = épaisseur, A = opacité. Bouffée tracée par lancer de rayons dans un bruit 3D ; résultat déterministe.
Hors Unreal (numpy et Pillow) ; à relancer seulement pour changer l'aspect, puis build-materials.ps1 :
    python tools/unreal/make_smoke_flipbook.py
"""
import os

import numpy as np
from PIL import Image

GRID = 8
FRAME = 128
STEPS = 48
NOISE = 64


def value_noise_volume():
    """Bruit fractal périodique NOISE^3, ramené à [-1, 1]."""
    rng = np.random.default_rng(1847)
    total = np.zeros((NOISE, NOISE, NOISE), np.float32)
    amplitude = 1.0
    for cells in (4, 8, 16, 32):
        lattice = rng.random((cells, cells, cells)).astype(np.float32)
        x = np.arange(NOISE) * cells / NOISE
        i = x.astype(int)
        f = (x - i).astype(np.float32)
        f = f * f * (3.0 - 2.0 * f)
        j = (i + 1) % cells
        v = lattice
        for axis in range(3):
            shape = [1, 1, 1]
            shape[axis] = NOISE
            w = f.reshape(shape)
            v = np.take(v, i, axis) * (1.0 - w) + np.take(v, j, axis) * w
        total += amplitude * v
        amplitude *= 0.55
    total -= total.mean()
    return total / np.abs(total).max()


def sample(volume, x, y, z):
    """Lecture trilinéaire périodique ; une unité = un motif entier."""
    result = 0.0
    coords = [np.mod(c, 1.0) * NOISE for c in (x, y, z)]
    base = [c.astype(np.int32) % NOISE for c in coords]
    frac = [c - np.floor(c) for c in coords]
    for corner in range(8):
        index, weight = [], 1.0
        for axis in range(3):
            bit = (corner >> axis) & 1
            index.append((base[axis] + bit) % NOISE)
            weight = weight * (frac[axis] if bit else 1.0 - frac[axis])
        result = result + volume[index[0], index[1], index[2]] * weight
    return result


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def blur(image, passes):
    for _ in range(passes):
        for axis in (0, 1):
            image = (np.roll(image, 1, axis) + 2.0 * image + np.roll(image, -1, axis)) * 0.25
    return image


def frame(volume, age):
    axis = ((np.arange(FRAME) + 0.5) / FRAME * 2.0 - 1.0).astype(np.float32)
    depth = ((np.arange(STEPS) + 0.5) / STEPS * 2.0 - 1.0).astype(np.float32)
    z, y, x = np.meshgrid(depth, axis, axis, indexing="ij")
    # Déformation du domaine : les volutes roulent au fil de l'âge.
    wx = sample(volume, x * 0.31 + 0.13, y * 0.31 - 0.21 * age, z * 0.31 + 0.47)
    wy = sample(volume, x * 0.31 + 0.71, y * 0.31 + 0.37, z * 0.31 - 0.18 * age)
    px, py = x + 0.35 * wx, y + 0.35 * wy + 0.12 * age
    billow = sample(volume, px * 0.52 + 0.05 * age, py * 0.52 + 0.16 * age, z * 0.52 + 0.09 * age)
    detail = sample(volume, px * 1.35 + 0.31, py * 1.35 + 0.33 * age, z * 1.35 - 0.21 * age)
    radius = np.sqrt(x * x + y * y + z * z)
    reach = 0.52 + 0.20 * smoothstep(0.0, 0.7, age)
    body = smoothstep(-0.18, 0.28, reach - radius + 0.55 * billow + 0.28 * detail)
    # Érosion : des trous s'ouvrent avec l'âge.
    erosion = smoothstep(-0.55 + 0.75 * age, 0.10 + 0.75 * age, detail * 0.9 + billow * 0.7)
    density = body * (0.25 + 0.75 * erosion) * (1.0 - smoothstep(0.82, 0.99, radius))
    optical = density.sum(axis=0) * (2.0 / STEPS)
    opacity = 1.0 - np.exp(-optical * (4.2 - 1.6 * age))
    # Relief : surface « vue » = épaisseur lissée, mêlée à une sphère pour garder un côté clair et un côté sombre.
    height = blur(np.sqrt(np.clip(optical, 0.0, None)), 3)
    gy, gx = np.gradient(height)
    q = np.clip(1.0 - (x[0] ** 2 + y[0] ** 2), 0.0, 1.0)
    nx = -gx * 14.0 + x[0] * 0.55
    ny = -gy * 14.0 + y[0] * 0.55
    nz = np.sqrt(q) + 0.35
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    thickness = np.clip(optical / 1.1, 0.0, 1.0)
    return np.stack([nx / length * 0.5 + 0.5, ny / length * 0.5 + 0.5, thickness, opacity], axis=-1)


def main():
    volume = value_noise_volume()
    atlas = np.zeros((GRID * FRAME, GRID * FRAME, 4), np.float32)
    for k in range(GRID * GRID):
        row, column = divmod(k, GRID)
        atlas[row * FRAME:(row + 1) * FRAME, column * FRAME:(column + 1) * FRAME] = frame(volume, k / (GRID * GRID - 1))
    folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "textures")
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, "smoke_flipbook.png")
    Image.fromarray(np.round(np.clip(atlas, 0.0, 1.0) * 255.0).astype(np.uint8), "RGBA").save(path, optimize=True)
    border = max(atlas[::FRAME, :, 3].max(), atlas[:, ::FRAME, 3].max())
    print(f"{path} {os.path.getsize(path) // 1024} Ko, opacité max au bord des images {border:.3f}")


if __name__ == "__main__":
    main()
