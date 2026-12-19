"""Far jungle/valley backdrop (16:9) and tileable mid-distance treeline strip."""
import math, random, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from artlib import spec_noise, stretch_noise, noise1d, ramp, smoothstep, hexc, OUT, PREV


def gen_far_bg():
    W, H = 2048, 1152
    yy, xx = np.mgrid[0:H, 0:W].astype(float)
    v = yy / H
    u = xx / W

    # ---------------- sky gradient
    rgb = ramp(v, [
        (0.00, (24, 78, 124)), (0.12, (42, 118, 160)), (0.26, (88, 168, 194)),
        (0.42, (150, 208, 208)), (0.55, (208, 230, 196)), (0.64, (255, 228, 168)),
        (0.74, (255, 204, 138)), (0.86, (224, 170, 120)), (1.0, (120, 112, 84))])

    # ---------------- sun glow (upper right)
    sx, sy = 0.69 * W, 0.35 * H
    d = np.sqrt(((xx - sx) / W) ** 2 + ((yy - sy) / H) ** 2)
    glow = (np.exp(-(d / 0.24) ** 2) * 0.36 + np.exp(-(d / 0.085) ** 2) * 0.52 +
            np.exp(-(d / 0.035) ** 2) * 0.35)
    rgb = rgb + hexc('#fff0c2')[None, None, :] * glow[..., None]
    core = 1 - smoothstep(0.020, 0.050, d)
    rgb = rgb * (1 - core[..., None] * 0.85) + hexc('#fff6d2') * (core[..., None] * 0.85)

    # ---------------- clouds
    def add_clouds(seed, thr, stretch, y0, y1, strength, col_a, col_b):
        n = stretch_noise(H, W, seed, beta=2.1, sy=stretch[0], sx=stretch[1])
        n2 = stretch_noise(H, W, seed + 3, beta=1.5, sy=stretch[0] * 0.45, sx=stretch[1] * 0.5)
        n = np.clip(0.72 * n + 0.28 * n2, 0, 1)
        band = smoothstep(y0, y0 + 0.07, v) * (1 - smoothstep(y1 - 0.10, y1, v))
        mask = smoothstep(thr, thr + 0.20, n) * band
        # lit colour depends on distance to sun
        lit = np.clip(np.exp(-(d / 0.32) ** 2) * 1.15, 0, 1)
        ccol = hexc(col_b)[None, None, :] * lit[..., None] + hexc(col_a)[None, None, :] * (1 - lit[..., None])
        shade = stretch_noise(H, W, seed + 5, beta=1.9, sy=stretch[0] * 0.8, sx=stretch[1] * 0.8)
        ccol = ccol * (0.88 + 0.20 * shade[..., None])
        m = (mask * strength)[..., None]
        return ccol, m

    for seed, thr, st, y0, y1, strength, ca, cb in [
        (901, 0.56, (7.0, 1.7), 0.03, 0.42, 0.50, '#e8f3f0', '#fff2cf'),
        (902, 0.58, (4.5, 2.4), 0.10, 0.52, 0.38, '#f2f8f4', '#ffe9bd'),
        (903, 0.54, (9.0, 1.3), 0.24, 0.62, 0.36, '#f6ead2', '#ffdc9c')]:
        ccol, m = add_clouds(seed, thr, st, y0, y1, strength, ca, cb)
        rgb = rgb * (1 - m) + ccol * m

    # ---------------- sun rays (soft god rays fanning down near the sun)
    ang = np.arctan2((yy - sy) / H, (xx - sx) / W)
    rayn = stretch_noise(H, W, 911, beta=1.8, sy=1.0, sx=1.0)
    rays = (0.5 + 0.5 * np.sin(ang * 26.0 + 3.0 * rayn)) ** 4
    rays *= np.exp(-(d / 0.30) ** 2) * smoothstep(0.16, 0.34, v) * smoothstep(0.01, 0.08, d)
    rgb = rgb + hexc('#fff2c4')[None, None, :] * (rays[..., None] * 0.085)

    # ---------------- mountain ridges with mist
    def add_ridge(seed, base, amp, col_top, col_bottom, alpha=1.0, detail=0.0):
        nonlocal rgb
        n = noise1d(W, seed, beta=2.25, low=0.0015, high=0.055)
        n2 = noise1d(W, seed + 7, beta=1.9, low=0.01, high=0.22)
        prof = 0.72 * n + 0.28 * n2
        if detail > 0:
            prof = prof * (1 - detail) + detail * (0.5 + 0.5 * np.sin(np.linspace(0, 1, W) * 300 + n * 20))
        top = (base * H) - amp * H * np.clip((prof - prof.min()) / (prof.max() - prof.min() + 1e-9), 0, 1)
        m = smoothstep(-2.5, 2.5, yy - top[None, :])
        # colour: lighter misty near the top, deeper at bottom
        rel = np.clip((yy - top[None, :]) / (H * 0.5), 0, 1)
        ct = hexc(col_top)[None, None, :]
        cb = hexc(col_bottom)[None, None, :]
        mcol = ct * (1 - rel[..., None] * 0.75) + cb * (rel[..., None] * 0.75)
        # rock texture / haze variation
        tex = spec_noise(H, W, seed + 3, beta=1.9, aniso=(0.8, 1.6))
        mcol = mcol * (0.93 + 0.14 * tex[..., None])
        rgb = rgb * (1 - m[..., None] * alpha) + mcol * (m[..., None] * alpha)
        # mist at the foot of the ridge
        foot = np.exp(-((yy - (base * H + 0.01 * H)) / (H * 0.045)) ** 2)
        footn = 0.55 + 0.45 * stretch_noise(H, W, seed + 11, beta=2.2, sy=6.0, sx=1.0)
        fa = np.clip(foot * footn * 0.55, 0, 1)[..., None]
        rgb = rgb * (1 - fa) + hexc('#e6f2e6')[None, None, :] * fa

    add_ridge(921, 0.575, 0.115, '#b7d2d2', '#7ea9b8', 1.0)
    add_ridge(922, 0.615, 0.105, '#93bcc4', '#648f9f', 1.0)
    add_ridge(923, 0.665, 0.085, '#6fa3a4', '#4d7f8c', 1.0)
    add_ridge(924, 0.715, 0.070, '#4d8a86', '#386c78', 1.0)

    # ---------------- distant jungle treeline silhouettes
    xs = np.arange(W)
    def tree_line(seed, base, amp, col_top, col_bg_bot, crown_freq, bumpy=0.55, emergent=0.0):
        n = noise1d(W, seed, beta=2.0, low=0.003, high=0.05)
        n2 = noise1d(W, seed + 1, beta=1.4, low=0.02, high=0.25)
        bumps = 0.5 + 0.5 * np.sin(xs / W * 2 * math.pi * crown_freq + n * 18)
        bumps = bumps ** 1.6
        prof = 0.58 * n + 0.30 * n2 + bumpy * 0.30 * bumps
        if emergent > 0:
            rng = random.Random(seed)
            for i in range(int(W / 55)):
                cx = rng.uniform(0, W)
                wd = rng.uniform(14, 44)
                hh = rng.uniform(0.35, 1.0) * emergent
                prof += hh * np.exp(-((xs - cx) / wd) ** 2)
        prof = (prof - prof.min()) / (prof.max() - prof.min() + 1e-9)
        top = base * H - amp * H * prof
        return top

    def add_tree_layer(top, col_top, col_bot, alpha=1.0):
        nonlocal rgb
        m = smoothstep(-2.0, 2.0, yy - top[None, :])
        rel = np.clip((yy - top[None, :]) / (H * 0.30), 0, 1)
        ct, cb = hexc(col_top)[None, None, :], hexc(col_bot)[None, None, :]
        col = ct * (1 - rel[..., None]) + cb * rel[..., None]
        # leaf clump texture
        ln = spec_noise(H, W, 950, beta=1.5, aniso=(1.0, 1.8))
        ln2 = spec_noise(H, W, 951, beta=1.1, aniso=(1.0, 1.0))
        col = col * (0.84 + 0.30 * ln[..., None] * (0.6 + 0.4 * ln2[..., None]))
        a = m[..., None] * alpha
        rgb = rgb * (1 - a) + col * a
        # mist halo just above the canopy
        halo = np.exp(-((yy - (top[None, :] - 10)) / (H * 0.055)) ** 2) * 0.30 * (1 - m)
        rgb = rgb * (1 - halo[..., None]) + hexc('#e9f3e4')[None, None, :] * halo[..., None]

    top1 = tree_line(931, 0.775, 0.070, None, None, 26, bumpy=0.6, emergent=0.10)
    add_tree_layer(top1, '#5f9a95', '#3f7f80', 1.0)
    top2 = tree_line(932, 0.815, 0.075, None, None, 19, bumpy=0.7, emergent=0.16)
    add_tree_layer(top2, '#3f7d72', '#2a615f', 1.0)
    # bottom dark ground mass (mostly hidden behind the real ground)
    bm = smoothstep(0.90 * H, 0.97 * H, yy)
    rgb = rgb * (1 - bm[..., None]) + hexc('#173a33')[None, None, :] * bm[..., None]

    # ---------------- final colour grade: soft contrast + warm light from sun side
    rgb = np.clip(rgb, 0, 255)
    # gentle vignette top corners
    vig = 1 - 0.20 * ((u - 0.5) * 2) ** 2 * (1 - v)
    rgb *= vig[..., None]

    Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), 'RGB').save(os.path.join(OUT, 'bg_sky_jungle.png'))
    print('bg_sky_jungle saved')


# ============================================================================
def gen_mid_treeline():
    W, H = 2048, 640
    rng = random.Random(555)

    def tree(layer, cx, top_y, width, col, hi, leaf_r=(10, 26), trunk_w=(8, 20), palm=False, alpha=255):
        """Draw a hazy tree at wrapped x positions on RGBA layer."""
        h = H - top_y
        for ox in (-W, 0, W):
            x = cx + ox
            if x < -width * 1.8 or x > W + width * 1.8:
                continue
            d = layer['d']
            base_c = tuple(int(c) for c in col)
            hi_c = tuple(int(c) for c in hi)
            # slight trunk lean
            lean = rng.uniform(-0.06, 0.06) * h
            tw = rng.uniform(*trunk_w)
            pts = [(x, H + 8), (x + lean * 0.35, top_y + h * 0.35), (x + lean * 0.75, top_y + h * 0.1)]
            d.line(pts, fill=base_c + (alpha,), width=int(tw), joint='curve')
            # branches
            for b in range(rng.randint(3, 6)):
                by = top_y + h * rng.uniform(0.15, 0.55)
                bx = x + lean * (1 - (by - top_y) / h)
                sx = rng.choice((-1, 1)) * rng.uniform(0.25, 0.65) * width
                sy = -rng.uniform(0.12, 0.34) * h
                ex, ey = bx + sx, by + sy
                d.line([(bx, by), ((bx + ex) / 2, (by + ey) / 2 + rng.uniform(-10, 10)), (ex, ey)],
                       fill=base_c + (alpha,), width=max(2, int(tw * 0.45)))
                if palm:
                    # palm frond: long drooping arcs from branch end
                    for f in range(7):
                        fa = -math.pi * (0.08 + 0.84 * f / 6) + rng.uniform(-0.1, 0.1)
                        fl = rng.uniform(55, 105)
                        midx = ex + math.cos(fa) * fl * 0.55
                        midy = ey + math.sin(fa) * fl * 0.45 - 14
                        tipx = ex + math.cos(fa) * fl
                        tipy = ey + math.sin(fa) * fl + rng.uniform(12, 48)
                        d.line([(ex, ey), (midx, midy), (tipx, tipy)], fill=base_c + (alpha,), width=max(2, int(4 + leaf_r[0] * 0.2)))
                        for k in range(1, 7):
                            t = k / 7
                            lx = (1 - t) ** 2 * ex + 2 * (1 - t) * t * midx + t * t * tipx
                            ly = (1 - t) ** 2 * ey + 2 * (1 - t) * t * midy + t * t * tipy
                            d.line([(lx, ly), (lx + rng.uniform(-14, 14), ly + rng.uniform(8, 26))],
                                   fill=base_c + (alpha,), width=3)
            # crown clusters
            crowns = []
            n_cl = rng.randint(9, 17)
            for c in range(n_cl):
                ang = rng.uniform(0, 2 * math.pi)
                rr = rng.uniform(0, 0.55)
                px = x + lean * 0.8 + math.cos(ang) * rr * width * 0.55
                py = top_y + h * rng.uniform(0.10, 0.36) * abs(math.sin(ang)) + math.sin(ang) * rr * width * 0.28
                crowns.append((px, py))
            # dark under-mass
            for px, py in crowns:
                r = rng.uniform(*leaf_r) * 1.7
                d.ellipse([px - r, py - r * 0.72, px + r, py + r * 0.72], fill=base_c + (alpha,))
            # lighter clumps on upper-left
            for px, py in crowns:
                for k in range(3):
                    r = rng.uniform(*leaf_r) * rng.uniform(0.55, 1.0)
                    qx = px + rng.uniform(-0.5, 0.5) * r - r * 0.25
                    qy = py - rng.uniform(0.1, 0.55) * r - r * 0.1
                    c2 = tuple(int(base_c[i] * 0.72 + hi_c[i] * 0.28 + rng.randint(-6, 6)) for i in range(3))
                    d.ellipse([qx - r, qy - r * 0.68, qx + r, qy + r * 0.68], fill=c2 + (alpha,))

    def new_layer():
        im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        return im, ImageDraw.Draw(im, 'RGBA')

    # ---- layer 1: far hazy wall
    im1, d1 = new_layer()
    layer = {'d': d1}
    rng.seed(1001)
    for i in range(64):
        cx = (i + rng.uniform(0.1, 0.9)) * W / 64
        top = rng.uniform(0.36, 0.56) * H
        wd = rng.uniform(90, 170)
        tree(layer, cx, top, wd, (86, 140, 148), (128, 176, 176), leaf_r=(14, 28), trunk_w=(6, 12), alpha=225)
    d1.rectangle([0, int(H * 0.62), W, H], fill=(86, 140, 148, 255))

    # ---- layer 2: main mid wall
    im2, d2 = new_layer()
    layer = {'d': d2}
    rng.seed(1002)
    for i in range(42):
        cx = (i + rng.uniform(0.15, 0.85)) * W / 42
        top = rng.uniform(0.24, 0.48) * H
        wd = rng.uniform(110, 200)
        col = rng.choice([(52, 112, 116), (46, 104, 110), (60, 120, 118)])
        tree(layer, cx, top, wd, col, (98, 154, 146), leaf_r=(12, 26), trunk_w=(10, 20),
             palm=(rng.random() < 0.25), alpha=245)
    d2.rectangle([0, int(H * 0.70), W, H], fill=(50, 108, 112, 255))

    # mist between layer 2 and 3
    mist = np.zeros((H, W, 4), float)
    yy = np.arange(H)[:, None]
    nn = stretch_noise(H, W, 1010, beta=2.2, sy=5.0, sx=1.0)
    ma = smoothstep(0.28, 0.78, yy / H) * (1 - smoothstep(0.86, 1.0, yy / H))
    mist[..., 0] = 196; mist[..., 1] = 228; mist[..., 2] = 224
    mist[..., 3] = ma * (0.22 + 0.30 * nn) * 255
    im_mist = Image.fromarray(np.clip(mist, 0, 255).astype(np.uint8), 'RGBA')

    # ---- layer 3: front emergent trees + palms
    im3, d3 = new_layer()
    layer = {'d': d3}
    rng.seed(1003)
    # palms
    for i in range(12):
        cx = (i + rng.uniform(0.1, 0.9)) * W / 12
        top = rng.uniform(0.10, 0.34) * H
        tree(layer, cx, top, rng.uniform(140, 220), (26, 78, 82), (64, 122, 110),
             leaf_r=(10, 20), trunk_w=(10, 16), palm=True, alpha=255)
    # big leafy trees
    for i in range(16):
        cx = (i + rng.uniform(0.1, 0.9)) * W / 16
        top = rng.uniform(0.02, 0.30) * H
        tree(layer, cx, top, rng.uniform(170, 260), (22, 68, 74), (58, 114, 102),
             leaf_r=(12, 26), trunk_w=(12, 24), palm=False, alpha=255)
    d3.rectangle([0, int(H * 0.80), W, H], fill=(22, 68, 74, 255))

    # composite all layers
    canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    canvas = Image.alpha_composite(canvas, im1.filter(ImageFilter.GaussianBlur(1.0)))
    canvas = Image.alpha_composite(canvas, im2)
    canvas = Image.alpha_composite(canvas, im_mist)
    canvas = Image.alpha_composite(canvas, im3)

    # final bottom mist band to soften the base into the scene fog
    mist2 = np.zeros((H, W, 4), float)
    m2 = smoothstep(0.80, 1.0, yy / H)
    mist2[..., 0] = 178; mist2[..., 1] = 214; mist2[..., 2] = 212
    mist2[..., 3] = m2 * (0.10 + 0.20 * nn) * 255
    canvas = Image.alpha_composite(canvas, Image.fromarray(np.clip(mist2, 0, 255).astype(np.uint8), 'RGBA'))

    canvas.save(os.path.join(OUT, 'bg_jungle_mid.png'))
    print('bg_jungle_mid saved')


if __name__ == '__main__':
    import sys
    which = sys.argv[1:] or ['far', 'mid']
    if 'far' in which:
        gen_far_bg()
    if 'mid' in which:
        gen_mid_treeline()
