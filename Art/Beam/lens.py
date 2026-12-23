"""Draws the two lens patterns and prints the gain that keeps each lamp as bright as an empty lens.

Phone: an even LED field, slightly square, hardly brighter in the middle.
Torch: a hot core, the rings of the reflector, small flaws in the glass, a dim rim with a warm edge.
"""
import os
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
N = 512
y, x = np.mgrid[0:N, 0:N]
x = (x + 0.5) / N * 2 - 1
y = (y + 0.5) / N * 2 - 1
r = np.hypot(x, y)
a = np.arctan2(y, x)
rng = np.random.default_rng(7)


def smooth(lo, hi, v):
    t = np.clip((v - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def cloud(freq, seed):
    g = np.random.default_rng(seed)
    out = np.zeros((N, N))
    for _ in range(24):
        kx, ky = g.normal(0, freq, 2)
        out += np.cos(kx * x + ky * y + g.uniform(0, 6.28))
    return out / np.abs(out).max()


def phone():
    square = (np.abs(x) ** 3.2 + np.abs(y) ** 3.2) ** (1 / 3.2)
    field = 0.80 + 0.20 * np.exp(-(r / 0.45) ** 2)
    field *= 1 - 0.55 * smooth(0.62, 0.95, square)
    field *= 1 + 0.025 * cloud(9, 3)
    rgb = np.stack([field * (1 - 0.05 * smooth(0.5, 1, r)), field, field * (1 + 0.02 * smooth(0.5, 1, r))], -1)
    return rgb


def torch():
    core = np.exp(-(r / 0.17) ** 2)
    spill = 0.40 * (1 - 0.35 * smooth(0.25, 0.95, r))
    rings = sum(k * np.exp(-((r - c) / w) ** 2) for c, w, k in
                ((0.30, 0.022, 0.10), (0.42, 0.030, -0.09), (0.52, 0.020, 0.07), (0.66, 0.035, -0.07), (0.80, 0.030, 0.09)))
    wave = 1 + 0.35 * np.cos(a * 3 + 0.8) + 0.2 * np.cos(a * 7 + 2.1)
    field = spill + 0.60 * core + rings * wave
    field *= 1 + 0.05 * cloud(14, 5) + 0.02 * np.cos(a * 22) * smooth(0.2, 0.5, r)
    for _ in range(7):
        px, py = rng.uniform(-0.6, 0.6, 2)
        w = rng.uniform(0.012, 0.03)
        field *= 1 - 0.16 * np.exp(-((x - px) ** 2 + (y - py) ** 2) / w ** 2)
    warm = smooth(0.35, 1.0, r)
    return np.stack([field, field * (0.965 - 0.055 * warm), field * (0.88 - 0.14 * warm)], -1)


# Share of a spot light's own soft edge at each point, for the light on a wall straight ahead.
edge = np.clip((1 - r) / 0.4, 0, 1) ** 2
for name, rgb in (("phone", phone()), ("torch", torch())):
    rgb = np.clip(rgb, 0, None)
    rgb = rgb / rgb.max()
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722])
    gain = edge.sum() / (lum * edge).sum()
    # Nothing outside the circle, so the corner of the texture never shows in the cone.
    rgb *= (1 - smooth(0.97, 1.0, r))[..., None]
    img = (np.clip(rgb + rng.uniform(-0.5, 0.5, rgb.shape) / 255, 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(img).save(os.path.join(HERE, "Assets", "lens_%s.png" % name))
    print("lens_%s gain %.3f" % (name, gain))
