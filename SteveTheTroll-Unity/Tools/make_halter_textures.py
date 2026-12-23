# make_halter_textures.py - the halter textures of SteveTheTroll, drawn from numbers only (no picture is read).
# Same seed = same files. Tile without a seam. Usage: python make_halter_textures.py <output folder>
import os, sys
import numpy as np
from PIL import Image

OUT = sys.argv[1]
SIZE = 512  # drawn big, saved small: more is not visible on the troll and only makes the mod bigger
os.makedirs(OUT, exist_ok=True)


def noise(rng, n, low, high, stretch=(1.0, 1.0)):
    """Seamless noise from -1 to 1: only waves between `low` and `high` per tile."""
    f = np.fft.rfft2(rng.standard_normal((n, n), dtype=np.float32))
    fy = np.fft.fftfreq(n, 1 / n)[:, None] * stretch[1]
    fx = np.fft.rfftfreq(n, 1 / n)[None, :] * stretch[0]
    r = np.hypot(fx, fy)
    f *= np.exp(-(r / high) ** 2) * (1 - np.exp(-(r / low) ** 2))
    a = np.fft.irfft2(f, (n, n)).astype(np.float32)
    return np.clip(a / (2.5 * a.std()), -1, 1)


def sobel(h, axis):
    other = 1 - axis
    d = np.roll(h, -1, axis) - np.roll(h, 1, axis)
    return (np.roll(d, 1, other) + 2 * d + np.roll(d, -1, other)) / 8


def normal_map(height, strength):
    h = height.astype(np.float32)
    v = np.dstack([-sobel(h, 1) * strength, sobel(h, 0) * strength, np.ones_like(h)])
    return v / np.linalg.norm(v, axis=2, keepdims=True)


def blur(a, s):
    n = a.shape[0]
    fy, fx = np.fft.fftfreq(n)[:, None], np.fft.rfftfreq(n)[None, :]
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * (np.pi * s) ** 2 * (fx ** 2 + fy ** 2)), a.shape).astype(np.float32)


def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, m):
    return a + (np.asarray(b, np.float32) - a) * m[..., None]


def save(name, rgb, alpha=None):
    a = (np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)
    if alpha is not None:
        a = np.dstack([a, (np.clip(alpha, 0, 1) * 255 + 0.5).astype(np.uint8)])
    Image.fromarray(a).resize((SIZE, SIZE), Image.BOX).save(os.path.join(OUT, name + ".png"), optimize=True)


def save_normal(name, v):
    save(name, v * 0.5 + 0.5)


def leather(n=2048):
    """Tan leather, quilted in upright diamonds: a raised cord on the seams, one row of stitches beside it."""
    rng = np.random.default_rng(4711)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    across, down = 4, 3
    u, v = x * across + y * down, x * across - y * down
    size = n / np.hypot(across, down)
    du, dv = np.abs(u - np.round(u)) * size, np.abs(v - np.round(v)) * size
    near, along = np.minimum(du, dv), np.where(du < dv, v, u)
    other = np.maximum(du, dv)
    cord_w, stitch_at, stitch_w = 15.0, 40.0, 4.2
    cord = np.sqrt(np.clip(1 - (near / cord_w) ** 2, 0, 1))
    twist = 0.5 + 0.5 * np.sin(2 * np.pi * (along * 22 + near / cord_w * 0.35))
    row = np.clip(1 - np.abs(near - stitch_at) / stitch_w, 0, 1) * (other > stitch_at - 1)
    dash = smooth(0.5 + 0.5 * np.cos(2 * np.pi * along * 13), 0.32, 0.5)
    stitch = row * dash
    groove = np.exp(-((near - stitch_at) / 11) ** 2) * (other > stitch_at - 6)
    puff = smooth(near, 0, 150)
    grain, fine = noise(rng, n, 90, 330), noise(rng, n, 300, 800)
    folds = smooth(noise(rng, n, 14, 60, (0.35, 2.2)), 0.25, 0.95) * smooth(noise(rng, n, 1, 5), -0.1, 0.6)
    cloud, stains = noise(rng, n, 1, 6), noise(rng, n, 6, 30)
    hide = 1 - (near < cord_w)
    height = puff * 26 + (grain * 1.5 + fine * 0.8 - folds * 2.4) * hide - groove * 5 + stitch * 6 + cord * (11 + twist * 4)
    height -= np.exp(-((near - cord_w) / 5) ** 2) * 5
    ao = 1 - 0.55 * np.exp(-((near - cord_w) / 7) ** 2) - 0.22 * groove - 0.10 * folds * hide - (1 - twist) * 0.35 * (near < cord_w)
    c = np.empty((n, n, 3), np.float32); c[:] = (0.545, 0.440, 0.315)
    c *= (1 + cloud * 0.09 + stains * 0.05 + grain * 0.045 + fine * 0.03)[..., None]
    c = mix(c, (0.42, 0.32, 0.22), folds * hide * 0.30)
    c = mix(c, (0.40, 0.31, 0.21), groove * 0.4)
    c = mix(c, (0.12, 0.09, 0.07), np.clip(stitch * 1.5, 0, 1))
    c = mix(c, np.array((0.47, 0.45, 0.42), np.float32), (near < cord_w) * (0.62 + 0.38 * twist))
    c *= (0.72 + 0.28 * np.clip(ao, 0, 1))[..., None]
    ms = np.where(near < cord_w, 0.35 + 0.25 * twist, 0.97) - 0.35 * stitch
    save("T_Halter_Leather_BC", c)
    save_normal("T_Halter_Leather_N", normal_map(height, 0.75))
    save("T_Halter_Leather_AO", ao)
    save("T_Halter_Leather_MS", np.dstack([ms] * 3), 0.52 + grain * 0.05 + cloud * 0.05 - folds * 0.08 * hide - 0.12 * (near < cord_w))


def tread_plate(n=1024):
    """Dark steel plate with raised bars in two directions, rubbed bright on top, a little rust around them."""
    rng = np.random.default_rng(815)
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    k = 5
    bars = np.zeros((n, n), np.float32)
    for half, sign in ((0.0, 1), (0.5, -1)):
        for sx, sy in ((half, 0.0), (half + 0.5, 0.5)):
            cx, cy = x * k + sx, y * k + sy
            px, py = cx - np.round(cx), cy - np.round(cy)
            a = np.deg2rad(38) * sign
            l, w = px * np.cos(a) + py * np.sin(a), -px * np.sin(a) + py * np.cos(a)
            bars = np.maximum(bars, np.clip(1 - (np.abs(l) / 0.225) ** 2.6 - (w / 0.066) ** 2, 0, 1))
    top = np.sqrt(bars)
    rough, dirt, rust = noise(rng, n, 60, 260), noise(rng, n, 2, 14), noise(rng, n, 10, 60)
    scratch = smooth(noise(rng, n, 30, 400, (0.05, 1.6)), 0.55, 0.95) + smooth(noise(rng, n, 30, 400, (1.6, 0.06)), 0.7, 1.0) * 0.6
    ring = np.clip(blur((top > 0).astype(np.float32), 7) - (top > 0), 0, 1)
    c = np.empty((n, n, 3), np.float32); c[:] = (0.150, 0.148, 0.146)
    c *= (1 + dirt * 0.16 + rough * 0.10)[..., None]
    c = mix(c, (0.270, 0.140, 0.070), np.clip(ring * 2.2, 0, 1) * smooth(rust, -0.1, 0.7) * 0.95)
    c = mix(c, (0.075, 0.072, 0.070), ring * 0.35)
    c = mix(c, (0.400, 0.392, 0.380), smooth(top, 0.72, 0.99) * (0.55 + 0.35 * rough.clip(0, 1)))
    c = mix(c, (0.260, 0.255, 0.250), np.clip(scratch, 0, 1) * 0.28)
    save("T_Halter_Metal_BC", c)
    save_normal("T_Halter_Metal_N", normal_map(top * 27 + rough * 0.16 + dirt * 0.9 - scratch * 0.5, 0.95))


def planks(n=1024):
    """Old, dark, hand-hewn boards of different lengths: deep grain, knots, dark gaps."""
    rng = np.random.default_rng(1066)
    count = 6
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    wob = noise(rng, n, 1, 5) * 0.006
    board = np.floor((x + wob) * count).astype(int) % count
    inside = (x + wob) * count % 1
    joint = rng.random(count); two = 0.42 + rng.random(count) * 0.2
    along = (y - joint[board]) % 1
    piece = board * 2 + (along > two[board])
    end = np.minimum.reduce([along, 1 - along, np.abs(along - two[board])]) * n
    side = np.minimum(inside, 1 - inside) * n / count
    gap = np.exp(-(side / 3.2) ** 2) + np.exp(-(end / 2.6) ** 2)
    shift = (rng.random(count * 2) * n).astype(int)[piece]
    iy, ix = np.mgrid[0:n, 0:n]
    bend = (noise(rng, n, 1, 4) * 11).astype(int)
    pick = lambda a: a[(iy + shift) % n, (ix + shift * 3 + bend) % n]
    fibre = pick(noise(rng, n, 24, 260, (1.0, 14.0)))
    band = pick(noise(rng, n, 6, 46, (1.0, 9.0)))
    crack = pick(smooth(1 - np.abs(noise(rng, n, 10, 60, (1.0, 11.0))), 0.93, 1.0)) * smooth(noise(rng, n, 2, 9), -0.1, 0.5)
    hew, moss = noise(rng, n, 4, 20, (1.0, 2.5)), noise(rng, n, 3, 18)
    tone = (rng.random(count * 2) * 0.5 + 0.78)[piece]
    knots = np.zeros((n, n), np.float32); rings = np.zeros((n, n), np.float32)
    for _ in range(7):
        b = rng.integers(count); cx, cy, r = (b + 0.3 + rng.random() * 0.4) / count, rng.random(), 0.008 + rng.random() * 0.010
        dx, dy = (x - cx + 0.5) % 1 - 0.5, ((y - cy + 0.5) % 1 - 0.5) * 0.55
        d = np.hypot(dx, dy) / r
        here = board == b
        knots = np.maximum(knots, np.exp(-(d / 0.9) ** 4) * here)
        rings += np.sin(d * 5.2) * np.exp(-(d / 3.4) ** 2) * here
    c = np.empty((n, n, 3), np.float32); c[:] = (0.190, 0.152, 0.112)
    c *= (tone * (1 + band * 0.30 + fibre * 0.22 + rings * 0.16))[..., None]
    c = mix(c, (0.215, 0.120, 0.062), smooth(moss, 0.15, 0.8) * 0.35)
    c = mix(c, (0.135, 0.142, 0.140), smooth(-moss, 0.25, 0.9) * 0.35)
    c = mix(c, (0.050, 0.037, 0.026), np.clip(knots * 0.75 + crack * 0.7 + gap * 0.9, 0, 1))
    save("T_Halter_Wood_BC", c)
    save_normal("T_Halter_Wood_N", normal_map(band * 2.6 + fibre * 1.5 + hew * 2.2 - crack * 5 - np.clip(gap, 0, 1) * 10 + rings * 0.9, 0.62))


leather(); tread_plate(); planks()
print("written:", ", ".join(sorted(os.listdir(OUT))))
