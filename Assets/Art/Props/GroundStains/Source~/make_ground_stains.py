"""python make_ground_stains.py -> ../T_GroundStains.png (RGBA, 4x2 cells of 512 px; needs numpy, Pillow).
Top row: OilPool, OilDrips, CrackA, CrackB. Bottom row: TireTracks, DirtPatch, DirtEdge, GrimeWash.
Flat colours with crisp chunky edges (low-poly prop style). Every cell fades out before its border.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N = 512
rng = np.random.default_rng(11)
y, x = np.indices((N, N)) / N * 2 - 1
fx = np.fft.fftfreq(N, 1 / N)
freq = np.hypot(fx[:, None], fx[None])


def noise(lo, hi):
    n = np.fft.ifft2(np.fft.fft2(rng.normal(size=(N, N))) * ((freq >= lo) & (freq <= hi))).real
    return n / np.abs(n).max()


def step(v, a, b):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def cell(rgb, alpha):
    border = 1 - step(np.maximum(abs(x), abs(y)), .9, .98)
    return np.dstack([np.broadcast_to(np.array(rgb, float), (N, N, 3)), np.clip(alpha, 0, 1) * border * 255])


def blob(cx, cy, r, squash=1, wobble=.35):
    return r * (1 + wobble * noise(1, 6) + .22 * noise(7, 40)) - np.hypot((x - cx), (y - cy) * squash)


def oil_pool():
    b = blob(0, 0, .62, 1.25)
    c = cell((9, 9, 12), .62 * step(b, -.03, .03) + .3 * step(b, .16, .22))
    c[(b > .2) & (b < .235), :3] = (66, 70, 84)
    return c


def oil_drips():
    a = np.zeros((N, N))
    for cx, cy, r in [(-.35, -.1, .26), (.1, .2, .19), (.42, -.25, .15), (-.05, -.5, .1), (.5, .3, .09), (-.55, .45, .08), (.2, .62, .06), (-.2, .5, .05)]:
        a = np.maximum(a, step(blob(cx, cy, r, 1.1), -.015, .015))
    return cell((10, 10, 13), .85 * a)


def crack(seed, arms):
    r = np.random.default_rng(seed)
    im = Image.new("L", (N, N))
    dr = ImageDraw.Draw(im)

    def walk(p, ang, length, w):
        while length > 0 and w > 1.5:
            s = r.uniform(24, 46)
            q = (p[0] + np.cos(ang) * s, p[1] + np.sin(ang) * s)
            dr.line([p, q], fill=255, width=int(round(w)))
            dr.ellipse([q[0] - w / 2, q[1] - w / 2, q[0] + w / 2, q[1] + w / 2], fill=255)
            if r.random() < .3:
                walk(q, ang + r.choice([-1, 1]) * r.uniform(.6, 1.2), length * .45, w * .6)
            p, ang, length, w = q, ang + r.uniform(-.55, .55), length - s, w * .91
    for a in arms:
        walk((N / 2, N / 2), a, 215, 11)
    a = np.asarray(im.filter(ImageFilter.GaussianBlur(.8))) / 255
    halo = np.asarray(im.filter(ImageFilter.GaussianBlur(9))) / 255
    return cell((8, 8, 9), np.maximum(.95 * a, .45 * halo))


def tyre_tracks():
    a = np.zeros((N, N))
    bend = .10 * np.sin((y + .2) * 1.7)
    for c in (-.42, .42):
        d = abs(x - c - bend)
        tread = .72 + .28 * (np.sin((y * 26 + np.sign(x - c - bend) * d * 14) * np.pi) > 0)
        a = np.maximum(a, step(.11 - d, -.01, .015) * tread)
    fade = step(y, -.92, -.35) * (1 - step(y, .55, .92))
    return cell((10, 10, 11), .85 * a * fade * (.75 + .5 * noise(3, 12)))


def dirt(edge):
    if edge:     # solid along the bottom side, ragged towards the top
        b = y - .05 + .55 * noise(2, 9)
        a = .6 * step(b, -.05, .15) + .22 * step(b, .4, .55)
        return cell((134, 106, 72), a * (1 - step(abs(x), .6, .95)))
    b = blob(0, 0, .6, 1.2, .55)
    return cell((138, 108, 72), .46 * step(b, -.03, .05) + .22 * step(b, .2, .28))


def grime_wash():     # large faint patch: broken up by three sizes of noise
    b = .55 - np.hypot(x, y) * .8 + .55 * noise(1, 4) + .3 * noise(5, 16) + .2 * noise(18, 70)
    return cell((134, 120, 98), (.24 * step(b, -.02, .22) + .16 * step(b, .3, .42)) * (1 - step(np.hypot(x, y), .7, .95)))


cells = [oil_pool(), oil_drips(), crack(3, (.2, 2.3, 4.1)), crack(8, (.1, 3.25)),
         tyre_tracks(), dirt(False), dirt(True), grime_wash()]
atlas = np.vstack([np.hstack(cells[:4]), np.hstack(cells[4:])]).round().astype(np.uint8)
assert atlas.shape == (1024, 2048, 4) and all(c[0, :, 3].max() == 0 and c[..., 3].max() > 90 for c in cells)
Image.fromarray(atlas).save(Path(__file__).resolve().parents[1] / "T_GroundStains.png")
