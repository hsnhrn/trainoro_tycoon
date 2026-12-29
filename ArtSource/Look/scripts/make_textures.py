"""GFX-001: textures of the graphics upgrade, made from noise and from the project's own pictures (no outside sources).
Run from the project root: python3 ArtSource/Look/scripts/make_textures.py
Writes Assets/Trainoro/Art/Textures/Look/*.png. Normal maps are OpenGL style (green = up), as Unity wants them."""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

ROOT = "Assets/Trainoro/Art/Textures/"
OUT = ROOT + "Look/"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(20261229)


def noise(n, sigma):
    a = gaussian_filter(rng.standard_normal((n, n)), sigma, mode="wrap")
    return a / a.std()


def lum(path):
    return np.asarray(Image.open(ROOT + path).convert("L"), np.float32) / 255


def normal(h, strength, name):
    """Height (0..1, tiling) to a normal map."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255).round().astype(np.uint8)).save(OUT + name + ".png")


def deck():
    """Trapezoidal metal deck: one metre has five ribs; the shading is painted in (it faces down and gets no sun)."""
    n = 256
    x = (np.arange(n) / n * 5) % 1
    h = np.clip((np.abs(x - 0.5) - 0.17) / 0.09, 0, 1)
    shade = 0.74 + 0.2 * h
    side = np.gradient(np.r_[h, h])[:n] * 1.4
    row = shade + side
    img = np.tile(row, (n, 1)) + noise(n, 1.2) * 0.006 + noise(n, 24) * 0.012
    img = np.clip(img, 0, 1)[..., None] * np.array([0.93, 0.95, 0.96])
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(OUT + "T_CeilingDeck.png")


def blocks():
    """Wall blocks and paving: the joints of the colour pictures lie deeper, the faces are slightly rough."""
    for src, name, depth in (("Hall/T_Wall_Block.png", "N_WallBlock", 5.0), ("Environment/T_Pavement.png", "N_Pavement", 4.0)):
        l = lum(src)
        flat = gaussian_filter(l, 26, mode="wrap")
        joint = np.clip((flat - l - 0.03) / 0.07, 0, 1)
        h = 1 - gaussian_filter(joint, 1.1, mode="wrap") + noise(512, 1.6) * 0.035 + noise(512, 5) * 0.03
        normal(h * 0.5, depth, name)


def floor():
    """Sports vinyl: fine leather grain, and a colour picture whose alpha is the shine (wiped, scuffed, walked on)."""
    n = 512
    grain = noise(n, 1.3) * 0.6 + noise(n, 2.6) * 0.4
    normal(grain * 0.06, 2.2, "N_Vinyl")
    base = np.asarray(Image.open(ROOT + "Hall/T_SportsFloor.png").convert("RGB"), np.float32).reshape(-1, 3).mean(0) / 255
    n = 1024
    broad, mid, fine = noise(n, 90), noise(n, 18), noise(n, 1.0)
    tone = 1.1 + broad * 0.012 + mid * 0.004 + fine * 0.03
    streak = gaussian_filter(rng.standard_normal((n, n)), (1.2, 46), mode="wrap")
    streak += gaussian_filter(rng.standard_normal((n, n)), (46, 1.2), mode="wrap")
    streak /= streak.std()
    shine = np.clip(0.85 + broad * 0.008 + mid * 0.004 - np.clip(streak - 1.4, 0, 2) * 0.07 - np.abs(fine) * 0.03, 0.35, 1)
    rgb = np.clip(base[None, None] * tone[..., None], 0, 1)
    out = np.dstack([rgb, shine])
    Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(OUT + "T_SportsFloorShine.png")


def grass():
    """Mown grass, 4 m: short blades in many directions over soft patches; the old picture's average colour."""
    n = 1024
    base = np.asarray(Image.open(ROOT + "Environment/T_Grass.png").convert("RGB"), np.float32).reshape(-1, 3).mean(0) / 255
    blades = np.full((n, n), -9.0)
    yy, xx = rng.integers(0, n, 60000), rng.integers(0, n, 60000)
    ang, ln, val = rng.normal(np.pi / 2, 0.6, 60000), rng.uniform(5, 15, 60000), rng.uniform(0, 1, 60000)
    for t in np.linspace(0, 1, 16):
        y = (yy - np.sin(ang) * ln * t).round().astype(int) % n
        x = (xx + np.cos(ang) * ln * t).round().astype(int) % n
        np.maximum.at(blades, (y, x), val * (0.45 + 0.55 * t))
    blades = np.where(blades < 0, 0.0, blades)
    l = 0.62 + 0.62 * gaussian_filter(blades, 0.6, mode="wrap") + noise(n, 60) * 0.012 + noise(n, 14) * 0.025
    l /= l.mean()
    warm = np.clip(noise(n, 30) * 0.018, -0.05, 0.05)
    rgb = base[None, None] * l[..., None] * np.dstack([1 + warm * 1.6, 1 + warm * 0.2, 1 - warm])
    im = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8))
    im.save(OUT + "T_GrassBlades.png")


def leaves():
    """Foliage, 1.5 m: RG = direction of the leaves (normal), B = depth (dark between them). Read as plain data."""
    n = 256
    h = np.zeros((n, n)); nx = np.zeros((n, n)); ny = np.zeros((n, n))
    yy, xx = np.mgrid[0:n, 0:n]
    for _ in range(900):
        cx, cy, a, r = rng.uniform(0, n), rng.uniform(0, n), rng.uniform(0, 2 * np.pi), rng.uniform(7, 13)
        top, tx, ty = rng.uniform(0.25, 1), rng.normal(0, 0.5), rng.normal(0.15, 0.5)
        dx, dy = (xx - cx + n / 2) % n - n / 2, (yy - cy + n / 2) % n - n / 2
        u, v = (dx * np.cos(a) + dy * np.sin(a)) / r, (-dx * np.sin(a) + dy * np.cos(a)) / (r * 0.45)
        m = (np.abs(v) < 1 - u * u) & (np.abs(u) < 1) & (top > h)
        h[m] = top; nx[m] = tx + 0.35 * np.sign(v[m]); ny[m] = ty
    out = np.dstack([np.clip(nx * 0.5 + 0.5, 0, 1), np.clip(ny * 0.5 + 0.5, 0, 1), h])
    Image.fromarray((out * 255).astype(np.uint8)).save(OUT + "T_Leaves.png")


leaves()
deck()
blocks()
floor()
grass()
