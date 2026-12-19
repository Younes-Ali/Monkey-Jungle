"""Tileable mid-distance misty jungle treeline (parallax layer)."""
import math, random, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from artlib import stretch_noise, smoothstep, noise1d, OUT, PREV

W, H = 2048, 640


def mix(a, b, t):
    return tuple(int(a[i] * (1 - t) + b[i] * t) for i in range(3))


def blobs_layer(size, items):
    """items: list of (x, y, rx, ry, fill_rgba_255). Drawn with wrap copies."""
    im = Image.new('RGBA', size, (0, 0, 0, 0))
    d = ImageDraw.Draw(im, 'RGBA')
    Wd = size[0]
    for (x, y, rx, ry, col) in items:
        for ox in (-Wd, 0, Wd):
            px = x + ox
            if px + rx < 0 or px - rx > Wd:
                continue
            d.ellipse([px - rx, y - ry, px + rx, y + ry], fill=col)
    return im


def gen_crown_blobs(cx, cy, rx, ry, rng, pal, density=1.0):
    """Return layers (dark, mid, hi) of blob ellipses for an organic tree crown."""
    base, mid, hi = pal
    dark, mids, his = [], [], []
    n = int(20 * density)
    centers = []
    for i in range(n):
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(rng.random()) * 0.80
        bx = cx + math.cos(a) * r * rx
        by = cy + math.sin(a) * r * ry
        br = rng.uniform(0.30, 0.52) * min(rx, ry) * (1.0 - 0.22 * r)
        centers.append((bx, by, br))
        dark.append((bx, by, br * 1.05, br * 0.86, base + (255,)))
    for (bx, by, br) in centers:
        for k in range(rng.randint(1, 2)):
            qx = bx - rng.uniform(0.15, 0.55) * br
            qy = by - rng.uniform(0.20, 0.62) * br
            r2 = rng.uniform(0.50, 0.82) * br
            mids.append((qx, qy, r2, r2 * 0.80, mix(base, mid, rng.uniform(0.55, 0.95)) + (255,)))
    for i in range(int(n * 0.55)):
        bx, by, br = rng.choice(centers)
        r2 = rng.uniform(0.28, 0.52) * br
        qx = bx - rng.uniform(0.25, 0.70) * br
        qy = by - rng.uniform(0.30, 0.72) * br
        his.append((qx, qy, r2, r2 * 0.76, mix(mid, hi, rng.uniform(0.5, 1.0)) + (255,)))
    return dark, mids, his


def add_crown(layers, cx, cy, rx, ry, rng, pal, density=1.0):
    d, m, h = gen_crown_blobs(cx, cy, rx, ry, rng, pal, density)
    layers[0].extend(d); layers[1].extend(m); layers[2].extend(h)
    # loose leaf sprigs around the edge
    base, mid, hi = pal
    for i in range(int(16 * density)):
        a = rng.uniform(0, 2 * math.pi)
        px = cx + math.cos(a) * rx * rng.uniform(0.88, 1.10)
        py = cy + math.sin(a) * ry * rng.uniform(0.85, 1.10)
        r1 = rng.uniform(0.055, 0.11) * min(rx, ry) + 4
        r2 = r1 * rng.uniform(1.3, 2.0)
        ang = a + rng.uniform(-0.5, 0.5)
        layers[0].append((px, py, r2, r1, mix(base, mid, rng.uniform(0.2, 0.7)) + (255,)))


def render_crown_layers(size, crown_layers, blur=1.2):
    im = blobs_layer(size, crown_layers[0]).filter(ImageFilter.GaussianBlur(blur))
    im = Image.alpha_composite(im, blobs_layer(size, crown_layers[1]).filter(ImageFilter.GaussianBlur(blur)))
    im = Image.alpha_composite(im, blobs_layer(size, crown_layers[2]).filter(ImageFilter.GaussianBlur(blur * 0.7)))
    return im


def fill_wall(size, heights, color, rng, pal_hi, bumps=60, crown_r=(70, 140), density=0.9):
    im = Image.new('RGBA', size, (0, 0, 0, 0))
    d = ImageDraw.Draw(im, 'RGBA')
    pts = [(float(x), float(heights[x % len(heights)])) for x in range(0, W + 1, 3)]
    d.polygon(pts + [(W, H), (0, H)], fill=color + (255,))
    layers = [[], [], []]
    for i in range(bumps):
        cx = rng.uniform(0, W)
        cy = float(heights[int(cx) % len(heights)]) + rng.uniform(-4, 40)
        rx = rng.uniform(*crown_r)
        ry = rng.uniform(rx * 0.45, rx * 0.72)
        pal = (color, mix(color, pal_hi, 0.5), pal_hi)
        add_crown(layers, cx, cy, rx, ry, rng, pal, density=density)
    # interior foliage texture
    for i in range(bumps * 2):
        cx = rng.uniform(0, W)
        top = float(heights[int(cx) % len(heights)])
        cy = rng.uniform(top + 30, H)
        rx = rng.uniform(36, 74)
        ry = rx * rng.uniform(0.45, 0.7)
        pal = (mix(color, (14, 46, 52), 0.30), mix(color, pal_hi, 0.32), mix(color, pal_hi, 0.55))
        add_crown(layers, cx, cy, rx, ry, rng, pal, density=0.55)
    crowns = render_crown_layers(size, layers, blur=1.0)
    return Image.alpha_composite(im, crowns)


def trunk(layer_img, cx, top_y, width, col, rng, lean=0.0, alpha=255):
    d = ImageDraw.Draw(layer_img, 'RGBA')
    h = H - top_y
    for ox in (-W, 0, W):
        x = cx + ox
        if x < -150 or x > W + 150:
            continue
        pts = [(x - lean * 40, H + 20), (x + lean * h * 0.45, top_y + h * 0.5), (x + lean * h * 0.9, top_y + h * 0.08)]
        d.line(pts, fill=col + (alpha,), width=int(width), joint='curve')
        # lit side
        d.line([(px - width * 0.22, py) for px, py in pts], fill=mix(col, (140, 172, 150), 0.28) + (alpha,),
               width=max(1, int(width * 0.26)), joint='curve')
        # a couple of thick branches reaching into the crown
        for b in range(3):
            by = top_y + h * rng.uniform(0.12, 0.42)
            bx = cx + ox + lean * h * (0.9 - 0.65 * (by - top_y) / h)
            s = rng.choice((-1, 1))
            ex = bx + s * rng.uniform(50, 120)
            ey = by - rng.uniform(8, 40)
            d.line([(bx, by), ((bx + ex) / 2, (by + ey) / 2 + 10), (ex, ey)],
                   fill=col + (alpha,), width=max(2, int(width * 0.30)))


def gen_mid():
    rng = random.Random(4242)
    xs = np.arange(W)

    def pn(seed, beta=2.0, low=0.001, high=0.045):
        n = noise1d(W, seed, beta=beta, low=low, high=high)
        return (n - n.min()) / (n.max() - n.min() + 1e-9)

    size = (W, H)

    # ---------------- far wall
    far_h = H * (0.40 - 0.10 * pn(201, high=0.03) - 0.025 * np.abs(np.sin(xs / W * 2 * math.pi * 26 + 2.2 * pn(202, high=0.06))))
    im_far = fill_wall(size, far_h, (114, 162, 166), rng, (168, 200, 192), bumps=70, crown_r=(72, 140), density=0.85)
    im_far = im_far.filter(ImageFilter.GaussianBlur(1.4))

    # ---------------- mid wall
    mid_h = H * (0.50 - 0.16 * pn(211, high=0.05) - 0.04 * np.abs(np.sin(xs / W * 2 * math.pi * 16 + 3.0 * pn(212, high=0.07))))
    mid_col = (56, 114, 118)
    im_mid = fill_wall(size, mid_h, mid_col, rng, (128, 172, 158), bumps=80, crown_r=(78, 150), density=0.95)
    # few trunks visible through the mid wall
    tr = Image.new('RGBA', size, (0, 0, 0, 0))
    for i in range(12):
        cx = rng.uniform(0, W)
        top = float(mid_h[int(cx) % W]) - rng.uniform(20, 80)
        trunk(tr, cx, top, rng.uniform(9, 17), (38, 82, 88), rng, lean=rng.uniform(-0.08, 0.08), alpha=235)
    im_mid = Image.alpha_composite(im_mid, tr)

    # ---------------- mist between mid and front
    yy = np.arange(H)[:, None] * np.ones((1, W))
    nn = stretch_noise(H, W, 221, beta=2.0, sy=4.0, sx=1.0)
    mist = np.zeros((H, W, 4), float)
    mist[..., 0] = 186; mist[..., 1] = 224; mist[..., 2] = 218
    mist[..., 3] = (smoothstep(0.34, 0.74, yy / H) * (1 - smoothstep(0.90, 1.0, yy / H)) *
                    (0.16 + 0.34 * nn)) * 255
    im_mist = Image.fromarray(np.clip(mist, 0, 255).astype(np.uint8), 'RGBA')

    # ---------------- front layer: tall emergent trees + dense undergrowth
    front_base = (26, 74, 78)
    front_layers = [[], [], []]
    front_pal = (front_base, (48, 100, 96), (92, 140, 120))
    trunks = Image.new('RGBA', size, (0, 0, 0, 0))

    specs = []
    for i in range(9):
        cx = (i + rng.uniform(0.1, 0.9)) * W / 9
        top = rng.uniform(0.02, 0.20) * H
        w = rng.uniform(190, 290)
        specs.append((cx, top, w, rng.uniform(-0.07, 0.07)))
    rng.shuffle(specs)
    for cx, top, w, lean in specs:
        h = H - top
        trunk(trunks, cx, top + h * 0.10, rng.uniform(13, 24), (22, 58, 64), rng, lean=lean)
        # main crown made of several big overlapping masses
        for k in range(rng.randint(5, 8)):
            ox = rng.uniform(-0.45, 0.45) * w
            oy = rng.uniform(-0.04, 0.18) * h
            rx = rng.uniform(0.25, 0.40) * w
            ry = rng.uniform(0.085, 0.15) * h
            add_crown(front_layers, cx + lean * h * 0.8 + ox, top + h * 0.12 + oy, rx, ry, rng, front_pal, density=1.0)
        # a side lower crown
        for k in range(2):
            ox = rng.choice((-1, 1)) * rng.uniform(0.3, 0.55) * w
            add_crown(front_layers, cx + ox, top + h * rng.uniform(0.28, 0.42), rng.uniform(70, 110), rng.uniform(34, 56),
                      rng, front_pal, density=0.8)

    # undergrowth: continuous mass of ferns and bushes along the bottom
    under_top = H * (0.74 - 0.05 * pn(231, beta=1.8, high=0.09) - 0.025 * np.abs(np.sin(xs / W * 2 * math.pi * 34 + 1.5 * pn(232))))
    under_layers = [[], [], []]
    under_pal = ((22, 64, 70), (40, 92, 90), (74, 124, 108))
    for i in range(95):
        cx = (i + rng.uniform(0.0, 1.0)) * W / 95
        cy = float(under_top[int(cx) % W]) + rng.uniform(0, 55)
        rx = rng.uniform(40, 92)
        ry = rng.uniform(24, 52)
        add_crown(under_layers, cx, cy, rx, ry, rng, under_pal, density=0.85)
    # a row of upright fern fronds breaking the undergrowth line
    frond_layers = [[], [], []]
    for i in range(46):
        cx = rng.uniform(0, W)
        base_y = float(under_top[int(cx) % W]) + rng.uniform(10, 44)
        n = rng.randint(4, 7)
        for f in range(n):
            ang = -math.pi / 2 + rng.uniform(-1.05, 1.05)
            L = rng.uniform(44, 92)
            for k in range(4, 9):
                u = k / 8
                fx = cx + math.cos(ang) * L * u
                fy = base_y + math.sin(ang) * L * u + 16 * u * u
                r = (0.24 - 0.15 * u) * L * 0.5
                col = mix(under_pal[0], under_pal[1], rng.uniform(0.35, 0.9)) + (255,)
                frond_layers[1].append((fx, fy, r * 1.5, r * 0.8, col))
    im_under = fill_wall(size, under_top, (22, 64, 70), rng, (70, 120, 104), bumps=0, density=0.0)
    im_under = Image.alpha_composite(im_under, render_crown_layers(size, under_layers, blur=0.9))
    im_under = Image.alpha_composite(im_under, render_crown_layers(size, frond_layers, blur=0.8))

    im_front = render_crown_layers(size, front_layers, blur=1.0)
    im_front = Image.alpha_composite(im_front, trunks)
    # make sure tree trunks stay behind their crowns: redraw crowns over trunks
    im_front = Image.alpha_composite(im_front, render_crown_layers(size, front_layers, blur=1.0))
    im_front = Image.alpha_composite(im_front, im_under)

    canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    canvas = Image.alpha_composite(canvas, im_far)
    canvas = Image.alpha_composite(canvas, im_mid)
    m2 = mist.copy(); m2[..., 3] *= 0.5
    canvas = Image.alpha_composite(canvas, Image.fromarray(np.clip(m2, 0, 255).astype(np.uint8), 'RGBA'))
    canvas = Image.alpha_composite(canvas, im_front)
    # bottom haze to blend into the scene
    m3 = np.zeros((H, W, 4), float)
    m3[..., 0] = 170; m3[..., 1] = 208; m3[..., 2] = 204
    m3[..., 3] = smoothstep(0.86, 1.0, yy / H) * (0.12 + 0.25 * nn) * 255
    canvas = Image.alpha_composite(canvas, Image.fromarray(np.clip(m3, 0, 255).astype(np.uint8), 'RGBA'))

    canvas.save(os.path.join(OUT, 'bg_jungle_mid.png'))
    print('bg_jungle_mid saved')


if __name__ == '__main__':
    gen_mid()
