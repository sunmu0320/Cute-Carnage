"""python make_roof_textures.py -> ../Textures/T_MartRoof_{BaseColor,Normal,Grime}.png (needs numpy, Pillow).
BaseColor/Normal: 1 image = 4 m. Every tile starts at u 0.25, so one raised seam there gives long 4 m wide panels.
No cross seams and no stains in this repeat: both read as small busy tiles (user, 2026-12-22).
Tiles must not be rotated in the scene (use two Roof_2x2 instead of a turned Roof_4x2).
Grime: one non-repeating noise sheet over the whole roof, x -194..-132, z 14..60, cut out at the openings.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

SKYLIGHTS = [(-176.0, 30.0), (-172.0, 46.0), (-168.0, 22.0), (-164.0, 38.0), (-148.0, 50.0), (-144.0, 30.0)]     # tile corners in Day.unity
HOLE = (-160.0, 30.0)
OUT = Path(__file__).resolve().parents[1] / "Textures"
rng = np.random.default_rng(7)


def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(shape, lo, hi, size=(1, 1)):   # tileable, -1..1; lo/hi in cycles per unit of size
    fy, fx = np.fft.fftfreq(shape[0], size[0] / shape[0]), np.fft.fftfreq(shape[1], size[1] / shape[1])
    r = np.hypot(fy[:, None], fx[None])
    n = np.fft.ifft2(np.fft.fft2(rng.normal(size=shape)) * ((r >= lo) & (r <= hi))).real
    return n / np.abs(n).max()


def save(name, a):
    Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8)).save(OUT / f"T_MartRoof_{name}.png")


N, PPM = 1024, 256
v, u = np.indices((N, N)) / PPM
d = np.abs((u - 1 + 2) % 4 - 2)          # metres to the seam
seam = 1 - step(d, .10, .15)
pan = .5 - .5 * np.cos(2 * np.pi * (u - 1) / 4)      # panel bows up slightly between seams
height = .055 * seam + .05 * pan
light = 1 + .03 * (pan - .5) - .17 * np.exp(-np.clip(d - .14, 0, None) / .22) * (1 - seam) \
    + .06 * seam - .26 * np.exp(-((d - .155) / .018) ** 2) + .012 * noise((N, N), 2, 9) + .008 * noise((N, N), 40, 140)
save("BaseColor", np.array([160, 175, 194.]) * light[..., None])
gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * PPM / 2
n = np.dstack([-gx, np.zeros_like(gx), np.ones_like(gx)])
n /= np.linalg.norm(n, axis=2, keepdims=True)
assert n[..., 2].min() > .3 and abs(height[:, 0] - height[:, -1]).max() < .01     # not too steep, tiles
save("Normal", (n * .5 + .5) * 255)

X0, X1, Z0, Z1 = -194, -132, 14, 60
P = 24                                   # pixels per metre
size, shape = (Z1 - Z0, X1 - X0), ((Z1 - Z0) * P, (X1 - X0) * P)
octave = lambda lo, hi: (lambda n: n / n.std())(noise(shape, lo, hi, size))
field = octave(.02, .07) + .6 * octave(.07, .2) + .38 * octave(.2, .6) + .2 * octave(.6, 3)     # one field, all sizes mixed
field /= field.std()
wide, core = step(field, .55, 1.5), step(field, 1.5, 1.85)
alpha = .30 * wide + .22 * core
tint = np.array([74, 71, 64.]) + np.array([14, 3, -10.]) * core[..., None]
mask = Image.new("L", shape[::-1], 255)
draw = ImageDraw.Draw(mask)
px = lambda x, z: ((x - X0) * P, (Z1 - z) * P)
JAG = [5.4, 4.3, 5.7, 4.7, 5.2, 3.9, 5.5, 4.5, 5.8, 4.1, 5.3, 4.8, 5.6, 3.8, 5.2, 4.6,      # = build_mart_roof.py
       5.5, 4.2, 5.8, 4.6, 5.1, 4.0, 5.4, 4.9, 5.7, 4.3, 5.0, 4.4, 5.6, 3.9, 5.3, 4.7]
for x, z in SKYLIGHTS:
    draw.rectangle([*px(x + .8, z + 3.2), *px(x + 3.2, z + .8)], fill=0)
hx, hz = HOLE
draw.polygon([px(hx + 6 + r * np.cos(i * np.pi / 16), hz + 6 + r * np.sin(i * np.pi / 16)) for i, r in enumerate(JAG)], fill=0)
draw.rectangle([*px(-194, 60), *px(-180, 50)], fill=0)                   # storage wing is z 24..50
draw.rectangle([*px(-194, 24), *px(-180, 14)], fill=0)
save("Grime", np.dstack([tint, alpha * np.asarray(mask)]))
