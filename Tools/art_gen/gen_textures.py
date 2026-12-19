"""Ground, grass fringe, water and mossy cliff textures."""
import math, random, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage
from artlib import (spec_noise, noise1d, ramp, smoothstep, hexc, save_rgb, save_rgba,
                    rgba_arr, over, leaf_poly, blade_poly, draw_leaf, OUT, PREV)


# ============================================================ GROUND TILE 512x512
def gen_ground():
    S = 2
    W = H = 512 * S
    rng = random.Random(11)
    yy = np.arange(H)[:, None] * np.ones((1, W))
    xx = np.arange(W)[None, :] * np.ones((H, 1))

    # --- grass / soil boundary (periodic in x)
    n1 = noise1d(W, 101, beta=1.9)
    n2 = noise1d(W, 102, beta=1.2)
    edge = (0.185 + 0.045 * (n1 - 0.5) + 0.018 * (n2 - 0.5)) * H
    edge_map = edge[None, :] * np.ones((H, 1))
    grass_mask = smoothstep(edge_map + 5, edge_map - 5, yy)  # 1 above boundary

    # --- grass colour
    g_depth = np.clip(yy / np.maximum(edge_map, 1), 0, 1)
    gtex_vert = spec_noise(H, W, 111, beta=1.25, aniso=(2.6, 0.35))  # vertical blade streaks
    gtex_blot = spec_noise(H, W, 112, beta=2.0)
    gt = np.clip(0.12 + 0.72 * g_depth + 0.28 * (gtex_vert - 0.5) + 0.20 * (gtex_blot - 0.5), 0, 1)
    grass_rgb = ramp(gt, [
        (0.00, (118, 164, 70)), (0.10, (96, 148, 58)), (0.30, (68, 122, 48)),
        (0.55, (42, 94, 38)), (0.80, (26, 64, 30)), (1.0, (16, 40, 24))])
    # sunlit tips near the top
    top_glow = smoothstep(0.045, 0.0, yy / H)
    grass_rgb = grass_rgb * (1 - 0.15 * top_glow[..., None]) + hexc('#cfe883') * (0.15 * top_glow[..., None])
    # little darker clumps & light specks (tiny blades / clover)
    speck = spec_noise(H, W, 113, beta=0.9, high=0.75)
    grass_rgb *= (0.88 + 0.24 * speck[..., None])

    # --- soil colour
    soil_n1 = spec_noise(H, W, 121, beta=2.1)
    soil_n2 = spec_noise(H, W, 122, beta=1.3)
    strata = spec_noise(H, W, 123, beta=1.9, aniso=(0.35, 2.4))
    grain = spec_noise(H, W, 124, beta=0.8, high=0.8)
    sdepth = np.clip((yy - edge_map) / np.maximum(H - edge_map, 1), 0, 1)
    st = np.clip(0.10 + 0.50 * sdepth + 0.28 * (soil_n1 - 0.5) + 0.22 * (strata - 0.5) + 0.06 * (grain - 0.5), 0, 1)
    soil_rgb = ramp(st, [
        (0.00, (34, 22, 14)), (0.16, (62, 40, 23)), (0.34, (92, 60, 34)),
        (0.55, (78, 52, 30)), (0.80, (48, 31, 19)), (1.0, (28, 18, 11))])
    # clods / pebble-like lighter warm patches
    clod = smoothstep(0.60, 0.80, spec_noise(H, W, 125, beta=1.7))
    soil_rgb = soil_rgb * (1 - 0.20 * clod[..., None]) + hexc('#7c6340') * (0.20 * clod[..., None])

    rgb = grass_rgb * grass_mask[..., None] + (1 - grass_mask[..., None]) * soil_rgb
    # dark seam / soil peeking at boundary
    seam = np.exp(-((yy - edge_map) / (7.0 * S)) ** 2)
    rgb *= (1 - 0.28 * seam[..., None])

    # shadow gradient toward the very bottom of the platform
    bot = smoothstep(0.80, 1.0, yy / H)
    rgb *= (1 - 0.30 * bot[..., None])

    im = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), 'RGB').convert('RGBA')

    # --- embedded rocks (drawn wrapped for seamless tiling)
    rocks = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rocks)
    for i in range(46):
        cx = rng.uniform(0, W)
        cy = rng.uniform(edge[int(cx) % W] + 26 * S, H - 20 * S)
        r = rng.uniform(7, 20) * S * (1.0 if rng.random() < 0.8 else 1.5)
        asp = rng.uniform(0.55, 0.85)
        tone = rng.choice(['#7a7062', '#8a7c68', '#655b50', '#9a8a72', '#6e6355'])
        base = hexc(tone)
        for ox in (-W, 0, W):
            bx = cx + ox
            if bx < -60 or bx > W + 60:
                continue
            # shadow
            rd.ellipse([bx - r * 1.05, cy - r * asp * 0.85, bx + r * 1.05, cy + r * asp * 1.15],
                       fill=(20, 13, 8, 150))
            rd.ellipse([bx - r, cy - r * asp, bx + r, cy + r * asp],
                       fill=tuple(int(c * 0.78) for c in base) + (255,))
            rd.ellipse([bx - r * 0.86, cy - r * asp * 0.95, bx + r * 0.78, cy + r * asp * 0.62],
                       fill=tuple(int(c) for c in base) + (255,))
            rd.ellipse([bx - r * 0.52, cy - r * asp * 0.78, bx + r * 0.30, cy + r * asp * 0.05],
                       fill=tuple(int(min(255, c * 1.28)) for c in base) + (235,))
            rd.ellipse([bx - r * 0.30, cy - r * asp * 0.64, bx - r * 0.02, cy - r * asp * 0.22],
                       fill=tuple(int(min(255, c * 1.5)) for c in base) + (210,))
    rocks = rocks.filter(ImageFilter.GaussianBlur(0.8 * S))
    # blur slightly reduces alpha; restore and composite
    im = Image.alpha_composite(im, rocks)

    # --- roots hanging out of the grass layer into the soil
    roots = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    rdraw = ImageDraw.Draw(roots)
    for k in range(15):
        x0 = rng.uniform(0, W)
        y0 = edge[int(x0) % W] - 6 * S
        length = rng.uniform(50, 150) * S
        sway = rng.uniform(-30, 30) * S
        thick = rng.uniform(2.2, 5.5) * S
        pts = []
        for j in range(16):
            u = j / 15
            x = x0 + sway * math.sin(u * math.pi * rng.uniform(0.7, 1.4) + k) * u + rng.uniform(-3, 3) * S * u
            y = y0 + length * u
            pts.append((x, y))
        for ox in (-W, 0, W):
            pp = [(x + ox, y) for x, y in pts]
            for j in range(len(pp) - 1):
                w = max(1, int(thick * (1 - j / len(pp))))
                rdraw.line([pp[j], pp[j + 1]], fill=(38, 25, 14, 235), width=w + 2)
            for j in range(len(pp) - 1):
                w = max(1, int(thick * 0.55 * (1 - j / len(pp))))
                rdraw.line([pp[j], pp[j + 1]], fill=(118, 84, 48, 235), width=max(1, w))
            # side rootlet
            if rng.random() < 0.6:
                j0 = rng.randint(4, 10)
                bx, by = pp[j0]
                ex, ey = bx + rng.uniform(-34, 34) * S, by + rng.uniform(12, 34) * S
                rdraw.line([(bx, by), ((bx + ex) * 0.5 + rng.uniform(-6, 6) * S, (by + ey) * 0.5), (ex, ey)],
                           fill=(100, 70, 40, 220), width=max(1, int(thick * 0.5)))
    roots = roots.filter(ImageFilter.GaussianBlur(0.7 * S))
    im = Image.alpha_composite(im, roots)

    # --- grass overhanging blades / small ferns at the boundary
    over_g = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(over_g)
    palette = [(34, 78, 30), (48, 104, 38), (66, 128, 46), (90, 152, 58), (118, 176, 70)]
    for i in range(120):
        x = rng.uniform(0, W)
        ey = edge[int(x) % W] + rng.uniform(-10, 38) * S
        h = rng.uniform(14, 46) * S
        bend = rng.uniform(-16, 16) * S
        w = rng.uniform(3, 6.5) * S
        col = palette[rng.randint(0, len(palette) - 1)]
        for ox in (-W, 0, W):
            pts = blade_poly(x + ox, ey, h, bend, w)
            gd.polygon(pts, fill=tuple(int(c * rng.uniform(0.85, 1.05)) for c in col) + (245,))
    over_g = over_g.filter(ImageFilter.GaussianBlur(0.6 * S))
    im = Image.alpha_composite(im, over_g)

    out = im.resize((512, 512), Image.LANCZOS)
    out.convert('RGB').save(os.path.join(OUT, 'ground_tile.png'))
    print('ground_tile saved')


# ============================================================ GRASS FRINGE 512x192
def _blade(draw, rng, x, base_y, h, bend, w, col, alpha=255):
    pts = blade_poly(x, base_y, h, bend, w, n=9)
    draw.polygon(pts, fill=col + (alpha,))


def gen_grass_fringe():
    S = 2
    W, H = 512 * S, 192 * S
    rng = random.Random(23)
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(im)

    dark = [(18, 46, 24), (24, 58, 28), (30, 70, 32)]
    mid = [(42, 92, 36), (54, 110, 42), (66, 126, 46)]
    light = [(90, 150, 58), (112, 172, 66), (134, 190, 78), (156, 202, 92)]
    yellow = [(176, 208, 102), (198, 220, 124)]

    def pick(pal, r):
        c = pal[r.randint(0, len(pal) - 1)]
        f = r.uniform(0.9, 1.08)
        return (int(min(255, c[0] * f)), int(min(255, c[1] * f)), int(min(255, c[2] * f)))

    # dense back mass so there are no holes at the soil line
    for ox in (-W, 0, W):
        draw.rectangle([ox, H - 34 * S, ox + W, H], fill=(20, 48, 24, 255))

    # back blades: tall, dark, soft
    back = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    bd = ImageDraw.Draw(back)
    for i in range(210):
        x = rng.uniform(0, W)
        h = rng.uniform(70, 172) * S
        bend = rng.uniform(-42, 42) * S
        w = rng.uniform(4.5, 9.0) * S
        col = pick(dark + mid[:1], rng)
        for ox in (-W, 0, W):
            bd.polygon(blade_poly(x + ox, H - 6, h, bend, w, n=10), fill=col + (235,))
    back = back.filter(ImageFilter.GaussianBlur(1.4 * S))
    im = Image.alpha_composite(im, back)

    # mid blades
    midl = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    md = ImageDraw.Draw(midl)
    for i in range(240):
        x = rng.uniform(0, W)
        h = rng.uniform(46, 138) * S
        bend = rng.uniform(-38, 38) * S
        w = rng.uniform(4, 8) * S
        col = pick(mid + light[:1], rng)
        for ox in (-W, 0, W):
            md.polygon(blade_poly(x + ox, H - 2, h, bend, w, n=10), fill=col + (245,))
    im = Image.alpha_composite(im, midl)

    # front brighter blades + sunlit tips
    front = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    fd = ImageDraw.Draw(front)
    for i in range(260):
        x = rng.uniform(0, W)
        h = rng.uniform(26, 98) * S
        bend = rng.uniform(-34, 34) * S
        w = rng.uniform(3.5, 7.0) * S
        col = pick(light + yellow[1:], rng)
        for ox in (-W, 0, W):
            fd.polygon(blade_poly(x + ox, H - 1, h, bend, w, n=9), fill=col + (255,))
        # bright tip
        tx = x + bend + 0.15 * bend * 0.0
        ty = H - 1 - h
        tc = pick(yellow, rng)
        for ox in (-W, 0, W):
            fd.ellipse([tx + ox - 2.5 * S, ty - 5 * S, tx + ox + 2.5 * S, ty + 3 * S],
                       fill=tc + (220,))
    im = Image.alpha_composite(im, front)

    # small ferns / broad leaves
    leaves = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ld = ImageDraw.Draw(leaves)
    for k in range(11):
        cx = rng.uniform(0, W)
        cy = H - rng.uniform(4, 14) * S
        n = rng.randint(5, 8)
        base_ang = rng.uniform(-1.25, 1.25)
        L = rng.uniform(42, 86) * S
        for j in range(n):
            ang = base_ang + (j - (n - 1) / 2) * rng.uniform(0.32, 0.46)
            a2 = -math.pi / 2 + ang
            col = pick(mid + light, rng)
            for ox in (-W, 0, W):
                draw_leaf(ld, cx + ox, cy, L * rng.uniform(0.75, 1.1), L * 0.30, a2,
                          col, curl=rng.uniform(-0.12, 0.12), alpha=248,
                          rib=(min(255, col[0] + 34), min(255, col[1] + 34), col[2] + 10))
    im = Image.alpha_composite(im, leaves)

    # tiny wild flowers
    fl = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    fdd = ImageDraw.Draw(fl)
    flower_cols = [(246, 240, 214), (250, 212, 96), (238, 158, 140), (238, 228, 250), (252, 232, 130)]
    for k in range(16):
        x = rng.uniform(0, W)
        h = rng.uniform(56, 126) * S
        bend = rng.uniform(-16, 16) * S
        col = pick(mid, rng)
        for ox in (-W, 0, W):
            fdd.line([(x + ox, H), (x + ox + bend * 0.5, H - h * 0.5), (x + ox + bend, H - h)],
                     fill=(58, 112, 44, 255), width=max(1, int(2.2 * S)))
            cx, cy = x + ox + bend, H - h
            fc = flower_cols[rng.randint(0, len(flower_cols) - 1)]
            r = rng.uniform(4, 7) * S
            for a in range(5):
                pa = a * 2 * math.pi / 5 + rng.random()
                fdd.ellipse([cx + math.cos(pa) * r * 0.8 - r * 0.62, cy + math.sin(pa) * r * 0.8 - r * 0.62,
                             cx + math.cos(pa) * r * 0.8 + r * 0.62, cy + math.sin(pa) * r * 0.8 + r * 0.62],
                            fill=fc + (250,))
            fdd.ellipse([cx - r * 0.55, cy - r * 0.55, cx + r * 0.55, cy + r * 0.55],
                        fill=(210, 150, 44, 255))
    im = Image.alpha_composite(im, fl)

    out = im.resize((512, 192), Image.LANCZOS)
    out.save(os.path.join(OUT, 'grass_fringe.png'))
    print('grass_fringe saved')


# ============================================================ WATER TILE 512x256
def gen_water():
    S = 2
    W, H = 512 * S, 512 * S
    yy, xx = np.mgrid[0:H, 0:W].astype(float)
    u = xx / W
    v = yy / H

    # wavy top surface line (periodic in x)
    surf = (0.040 + 0.014 * np.sin(2 * np.pi * (u * 3 + 0.10)) +
            0.008 * np.sin(2 * np.pi * (u * 7 + 0.55)) +
            0.004 * np.sin(2 * np.pi * (u * 13 + 0.22))) * H
    depth = np.clip((yy - surf) / (H - surf), 0, 1)

    # base depth gradient
    rgb = ramp(depth, [
        (0.00, (206, 248, 236)), (0.035, (124, 226, 214)), (0.10, (58, 190, 192)),
        (0.24, (32, 150, 170)), (0.45, (20, 112, 144)), (0.70, (14, 78, 112)),
        (1.00, (7, 42, 72))])

    # rolling horizontal wave bands
    wave = spec_noise(H, W, 301, beta=2.0, aniso=(0.18, 3.2))
    ripple = spec_noise(H, W, 302, beta=1.5, aniso=(0.28, 2.2))
    broad = spec_noise(H, W, 303, beta=2.4, aniso=(0.7, 1.4))
    light = np.clip(0.50 + 0.9 * (wave - 0.5) + 0.7 * (ripple - 0.5), 0, 1)
    # bright wave crests (thin where light is high)
    crest = smoothstep(0.62, 0.84, light) * (1 - depth * 0.55)
    rgb = rgb + hexc('#b4f4e8')[None, None, :] * (crest[..., None] * 0.42)
    # deeper troughs
    trough = smoothstep(0.42, 0.18, light)
    rgb = rgb * (1 - 0.16 * trough[..., None])

    # caustic network lines
    n = spec_noise(H, W, 304, beta=1.6, aniso=(0.9, 1.4))
    ridged = 1.0 - np.abs(2.0 * n - 1.0)
    caust = smoothstep(0.86, 0.985, ridged) * smoothstep(0.08, 0.35, depth) * (1 - 0.5 * depth)
    rgb = rgb + hexc('#9cf0e0')[None, None, :] * (caust[..., None] * 0.34)

    # soft diagonal sun shafts
    shaft = 0.5 + 0.5 * np.sin(2 * np.pi * (u * 2.0 + v * 1.15 + 0.25 * broad))
    shaft = smoothstep(0.55, 1.0, shaft) * (1 - 0.65 * depth) * smoothstep(0.02, 0.2, depth)
    rgb = rgb + hexc('#bdf7e6')[None, None, :] * (shaft[..., None] * 0.11)

    # surface foam band right under the wave line
    foam_band = np.exp(-((yy - surf) / (5.0 * S)) ** 2)
    foam_n = spec_noise(H, W, 305, beta=1.2, aniso=(0.35, 2.6))
    foam = foam_band * smoothstep(0.35, 0.78, foam_n)
    rgb = rgb * (1 - foam[..., None] * 0.75) + hexc('#f2fffb') * (foam[..., None] * 0.75)

    # alpha: wavy top
    alpha = smoothstep(surf - 2.0 * S, surf + 2.0 * S, yy) * 255.0
    # brighter rim on the very top 2 px
    rim = np.exp(-((yy - (surf + 1.0 * S)) / (1.8 * S)) ** 2) * 0.55
    rgb = rgb * (1 - rim[..., None]) + hexc('#eafff8') * rim[..., None]

    arr = np.empty((H, W, 4), float)
    arr[..., :3] = rgb
    arr[..., 3] = alpha
    im = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGBA').resize((512, 512), Image.LANCZOS)

    # tiny sun sparkles on top of water
    rng = random.Random(37)
    sp = Image.new('RGBA', (512, 512), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sp)
    for i in range(70):
        x = rng.uniform(0, 512)
        y = 20 + rng.uniform(0, 44)
        r = rng.uniform(0.8, 2.4)
        a = rng.randint(120, 235)
        sd.ellipse([x - r * 2.4, y - r * 0.6, x + r * 2.4, y + r * 0.6], fill=(240, 255, 250, a // 2))
        sd.ellipse([x - r, y - r, x + r, y + r], fill=(250, 255, 252, a))
    sp = sp.filter(ImageFilter.GaussianBlur(0.5))
    im = Image.alpha_composite(im, sp)
    im.save(os.path.join(OUT, 'water_tile.png'))
    print('water_tile saved')


# ============================================================ MOSSY CLIFF TILE 512x512
def gen_cliff():
    S = 2
    W = H = 512 * S
    yy, xx = np.mgrid[0:H, 0:W].astype(float)
    yy /= H
    xx /= W

    n1 = spec_noise(H, W, 401, beta=2.0)
    n2 = spec_noise(H, W, 402, beta=1.4)
    n3 = spec_noise(H, W, 403, beta=1.0, aniso=(1.3, 0.8))
    crackn = spec_noise(H, W, 404, beta=1.5, aniso=(1.0, 1.3))
    ridged = 1.0 - np.abs(2.0 * crackn - 1.0)
    cracks = smoothstep(0.90, 0.995, ridged)

    t = np.clip(0.18 + 0.55 * n1 + 0.28 * (n2 - 0.5), 0, 1)
    rock = ramp(t, [
        (0.0, (26, 22, 19)), (0.25, (48, 40, 34)), (0.5, (74, 63, 52)),
        (0.75, (98, 85, 70)), (1.0, (126, 112, 94))])
    rock *= (0.86 + 0.26 * n3[..., None])
    rock *= (1 - 0.55 * cracks[..., None])
    # warm lighting from upper-left
    light = np.clip(0.5 - 0.55 * (yy - 0.5) - 0.25 * (xx - 0.5), 0, 1)
    rock *= (0.82 + 0.36 * light[..., None])

    # moss and small ferns patches (periodic)
    moss_n = spec_noise(H, W, 405, beta=2.1)
    moss_n2 = spec_noise(H, W, 406, beta=1.3)
    moss_mask = smoothstep(0.52, 0.68, moss_n * 0.72 + moss_n2 * 0.28) * (0.55 + 0.45 * (1 - yy))
    moss_rgb = ramp(np.clip(moss_n2 * 1.1, 0, 1), [
        (0.0, (22, 44, 22)), (0.3, (40, 74, 32)), (0.65, (72, 112, 44)),
        (1.0, (118, 152, 66))])
    rgb = rock * (1 - moss_mask[..., None] * 0.88) + moss_rgb * (moss_mask[..., None] * 0.88)

    # subtle vertical darkening at tile edges to hide seams
    out = np.empty((H, W, 4), float)
    out[..., :3] = rgb
    out[..., 3] = 255
    im = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), 'RGBA').resize((512, 512), Image.LANCZOS)
    im.convert('RGB').save(os.path.join(OUT, 'cliff_tile.png'))
    print('cliff_tile saved')


if __name__ == '__main__':
    import sys
    which = sys.argv[1:] or ['ground', 'grass', 'water', 'cliff']
    if 'ground' in which:
        gen_ground()
    if 'grass' in which:
        gen_grass_fringe()
    if 'water' in which:
        gen_water()
    if 'cliff' in which:
        gen_cliff()
