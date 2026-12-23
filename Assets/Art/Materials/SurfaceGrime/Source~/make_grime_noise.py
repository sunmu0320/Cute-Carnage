"""python make_grime_noise.py -> ../T_GrimeNoise.png. Tileable: R = broad mixed-size noise, G = fine noise (both spread evenly over 0..1)."""
from pathlib import Path
import numpy as np
from PIL import Image

N = 512
rng = np.random.default_rng(5)
f = np.fft.fftfreq(N, 1 / N)
r = np.hypot(f[:, None], f[None])
r[0, 0] = 1


def noise(lo, hi, slope):
    n = np.fft.ifft2(np.fft.fft2(rng.normal(size=(N, N))) * ((r >= lo) & (r <= hi)) / r ** slope).real
    return n.ravel().argsort().argsort().reshape(N, N) / (N * N - 1)      # equalised: a threshold = a coverage


a = np.dstack([noise(1, 48, 2.1), noise(6, 120, 1.2), np.zeros((N, N))])
assert abs((a[..., 0] > .7).mean() - .3) < .01
Image.fromarray((a * 255).round().astype(np.uint8)).save(Path(__file__).resolve().parents[1] / "T_GrimeNoise.png")
