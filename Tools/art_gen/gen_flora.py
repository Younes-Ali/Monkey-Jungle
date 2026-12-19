"""Procedural jungle trees, palms, bushes and ferns (transparent PNG, bottom-centre pivot)."""
import math, random, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from artlib import OUT, PREV, save_meta

S = 2  # supersample

# foliage palettes (dark -> mid -> light -> rim)
PAL_A = [(14, 38, 24), (24, 62, 32), (38, 92, 40), (66, 126, 50), (118, 166, 68), (166, 196, 86)]
PAL_B = [(16, 42, 28), (26, 68, 38), (42, 98, 46), (72, 132, 56), (126, 172, 74), (176, 202, 96)]
PAL_C = [(18, 40, 22), (30, 66, 28), (50, 96, 38), (86, 130, 46), (138, 168, 60), (186, 200, 82)]


def lerp(a, b, t):
    return a + (b - a) * t


def pal_col(pal, t, jitter=0.0, rng=None):
    t = max(0.0, min(1.0, t))
    x = t * (len(pal) - 1)
    i = int(min(len(pal) - 2, math.floor(x)))
    f = x - i
    c = [lerp(pal[i][k], pal[i + 1][k], f) for k in range(3)]
    if rng is not None and jitter:
        j = 1.0 + rng.uniform(-jitter, jitter)
        c = [v * j for v in c]
    return tuple(int(max(0, min(255, v))) for v in c)


def leaf_pts(cx, cy, L, Wd, ang, curl=0.0, n=10, tip=0.82, fat=0.90):
    ca, sa = math.cos(ang), math.sin(ang)
    left, right, rib = [], [], []
    for i in range(n + 1):
        u = i / n
        w = Wd * 0.5 * (math.sin(math.pi * (u ** tip)) ** fat)
        x = (u - 0.5) * L
        bend = curl * L * math.sin(math.pi * u)
        rib.append((cx + x * ca - bend * sa, cy + x * sa + bend * ca))
        left.append((cx + x * ca - (bend + w) * sa, cy + x * sa + (bend + w) * ca))
        right.append((cx + x * ca - (bend - w) * sa, cy + x * sa + (bend - w) * ca))
    return left, right, rib


def draw_leaf(d, cx, cy, L, Wd, ang, col_mid, col_hi, col_rib=None, curl=0.0, alpha=255, rib_w=1):
    left, right, rib = leaf_pts(cx, cy, L, Wd, ang, curl)
    d.polygon(left + right[::-1], fill=col_mid + (alpha,))
    # lit half: the half facing up/right (depending on local normal)
    d.polygon(rib + right[::-1], fill=col_hi + (alpha,))
    if col_rib is not None and rib_w > 0:
        d.line(rib, fill=col_rib + (int(alpha * 0.75),), width=rib_w)


def texturize(layer, seed=0, amount=0.10, scale=3.0):
    """Add subtle organic luminance variation to an RGBA layer (premultiplied-safe)."""
    arr = np.asarray(layer, dtype=float).copy()
    a = arr[..., 3:4] / 255.0
    rng = np.random.default_rng(seed)
    h, w = arr.shape[:2]
    # low-frequency blotches from downscaled noise
    small = rng.standard_normal((max(2, int(h / (18 * scale))), max(2, int(w / (18 * scale)))))
    im = Image.fromarray(((small - small.min()) / (np.ptp(small) + 1e-9) * 255).astype(np.uint8))
    n = np.asarray(im.resize((w, h), Image.BICUBIC), dtype=float) / 255.0
    n = (n - 0.5) * 2
    fine = rng.standard_normal((h, w))
    fim = Image.fromarray(((fine - fine.min()) / (np.ptp(fine) + 1e-9) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    fn = (np.asarray(fim, dtype=float) / 255.0 - 0.5) * 2
    mod = 1.0 + amount * (0.65 * n + 0.35 * fn)
    arr[..., :3] = np.clip(arr[..., :3] * mod[..., None], 0, 255)
    return Image.fromarray(arr.astype(np.uint8), 'RGBA')


def alpha_composite(a, b):
    return Image.alpha_composite(a, b)


# ============================================================================ BROADLEAF TREE
def gen_broad(seed, W=640, H=1024, pal=PAL_A, name='tree_broad_1.png', style=0):
    rng = random.Random(seed)
    rw, rh = W * S, H * S
    canvas = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))

    base_x = W * (0.5 + rng.uniform(-0.02, 0.02))
    # ------------------------------------------------------------------ skeleton
    # main trunk polyline: base -> top (trunk top ~ 0.33H)
    top_y = H * rng.uniform(0.30, 0.36)
    sway = rng.uniform(-0.035, 0.035) * W
    trunk_pts = []
    n_t = 26
    rb, rt = W * 0.072, W * 0.026
    for i in range(n_t + 1):
        u = i / n_t
        y = lerp(H - 4, top_y, u)
        x = base_x + sway * math.sin(u * math.pi * 0.9) + 0.012 * W * math.sin(u * 5.0 + seed)
        if u < 0.14:  # root flare
            f = (1 - u / 0.14)
            r = rb * (1 + 0.85 * f * f) + rt * (1 - 0.2 * f)
        else:
            r = rb * (1 - u) ** 0.72 + rt * u ** 0.72
            r *= 0.86 + 0.14 * u
        trunk_pts.append((x, y, r, u))

    trunk = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    td = ImageDraw.Draw(trunk, 'RGBA')
    # trunk polygon
    left = [(x * S - r * S, y * S) for x, y, r, u in trunk_pts]
    right = [(x * S + r * S, y * S) for x, y, r, u in trunk_pts]
    td.polygon(left + right[::-1], fill=(60, 42, 28, 255))
    # buttress root lobes
    for k in range(rng.randint(4, 6)):
        s = rng.choice((-1, 1))
        bx = base_x + s * rb * rng.uniform(0.35, 0.9)
        bw = rb * rng.uniform(0.35, 0.6)
        bh = rng.uniform(0.05, 0.11) * H
        pts = [(bx * S, (H + 4) * S), ((bx + s * bw * 1.6) * S, (H - bh * 0.15) * S),
               ((bx + s * bw * 1.15) * S, (H - bh * 0.6) * S),
               ((bx + s * bw * 0.45) * S, (H - bh) * S),
               ((bx - s * bw * 0.2) * S, (H - bh * 0.45) * S)]
        td.polygon(pts, fill=(56, 39, 26, 255))
    # limbs
    limbs = []
    n_limbs = rng.randint(4, 6)
    # candidate attach heights along trunk
    for k in range(n_limbs):
        u = 0.42 + 0.50 * (k + rng.uniform(-0.25, 0.25)) / n_limbs
        u = min(0.97, max(0.34, u))
        idx = int(u * n_t)
        tx, ty, tr, _ = trunk_pts[idx]
        side = -1 if k % 2 == 0 else 1
        if style == 1 and k == 0:
            side = 1
        ang = (-math.pi / 2) + side * rng.uniform(0.55, 1.05)
        length = W * rng.uniform(0.24, 0.37) * (1.0 - 0.25 * abs(u - 0.6))
        p0 = (tx, ty)
        p1 = (tx + math.cos(ang) * length * 0.55, ty + math.sin(ang) * length * 0.55 - rng.uniform(0, 0.02) * H)
        ang2 = ang + side * rng.uniform(-0.15, 0.35)
        p2 = (p1[0] + math.cos(ang2) * length * 0.5, p1[1] + math.sin(ang2) * length * 0.5)
        # keep inside canvas (leaving room for the foliage that will sit on the tip)
        p2 = (min(W * 0.80, max(W * 0.20, p2[0])), max(H * 0.20, p2[1]))
        w0 = tr * 0.72
        limbs.append({'pts': [p0, p1, p2], 'w0': w0, 'w1': w0 * 0.28, 'sub': []})
        # sub-branches
        for sb in range(rng.randint(2, 3)):
            t = rng.uniform(0.35, 0.95)
            if t < 0.55:
                bx = lerp(p0[0], p1[0], t / 0.55); by = lerp(p0[1], p1[1], t / 0.55)
                ba = ang
            else:
                tt = (t - 0.55) / 0.45
                bx = lerp(p1[0], p2[0], tt); by = lerp(p1[1], p2[1], tt)
                ba = ang2
            sa = ba + rng.choice((-1, 1)) * rng.uniform(0.35, 0.8) - 0.15
            sl = length * rng.uniform(0.35, 0.6)
            sp = (min(W * 0.84, max(W * 0.16, bx + math.cos(sa) * sl)),
                  max(H * 0.16, by + math.sin(sa) * sl))
            limbs[-1]['sub'].append({'p0': (bx, by), 'p1': sp, 'w': lerp(w0, w0 * 0.3, t) * 0.55})

    def taper(draw, pts, w0, w1, fill, n=14):
        # draw tapered polyline (quadratic-ish smoothing between points)
        dense = []
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            seg = max(2, n // (len(pts) - 1))
            for j in range(seg):
                t = j / seg
                dense.append((lerp(a[0], b[0], t), lerp(a[1], b[1], t)))
        dense.append(pts[-1])
        L, R = [], []
        for i, (x, y) in enumerate(dense):
            u = i / (len(dense) - 1)
            w = lerp(w0, w1, u) * S
            if i < len(dense) - 1:
                dx, dy = dense[i + 1][0] - x, dense[i + 1][1] - y
            else:
                dx, dy = x - dense[i - 1][0], y - dense[i - 1][1]
            ln = math.hypot(dx, dy) + 1e-6
            nx, ny = -dy / ln, dx / ln
            L.append(((x + nx * w) * S, (y + ny * w) * S))
            R.append(((x - nx * w) * S, (y - ny * w) * S))
        draw.polygon(L + R[::-1], fill=fill)
        # rounded tip
        tx, ty = dense[-1]
        r = w1 * S
        draw.ellipse([tx * S - r, ty * S - r, tx * S + r, ty * S + r], fill=fill)

    for lb in limbs:
        taper(td, lb['pts'], lb['w0'], lb['w1'], (56, 40, 27, 255))
        for sb in lb['sub']:
            taper(td, [sb['p0'], sb['p1']], sb['w'], sb['w'] * 0.25, (52, 37, 25, 255))

    # ------------------------------------------------------------------ bark texture + shading on trunk layer
    bark = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    bd = ImageDraw.Draw(bark, 'RGBA')
    # bark ridges: wavy vertical strokes over trunk area
    for k in range(150):
        idx = rng.randint(0, n_t - 2)
        x, y, r, u = trunk_pts[idx]
        x2, y2, r2, u2 = trunk_pts[min(n_t, idx + rng.randint(2, 7))]
        ox = rng.uniform(-0.9, 0.9) * r
        bx = x + ox
        by = y
        ex = x2 + ox * (r2 / max(r, 1.0)) + rng.uniform(-2, 2)
        ey = y2
        dark = rng.random() < 0.6
        col = (30, 19, 12, rng.randint(90, 170)) if dark else (128, 100, 68, rng.randint(70, 140))
        if ox > 0.25 * r and not dark:
            col = (168, 140, 100, rng.randint(90, 150))
        bd.line([(bx * S, by * S), (((bx + ex) / 2 + rng.uniform(-2.5, 2.5)) * S, ((by + ey) / 2) * S), (ex * S, ey * S)],
                fill=col, width=int(rng.uniform(1.2, 4.0) * S), joint='curve')
    # moss patches on the lower/left part of trunk
    for k in range(40):
        idx = rng.randint(0, int(n_t * 0.45))
        x, y, r, u = trunk_pts[idx]
        ox = rng.uniform(-0.9, -0.15) * r
        rr = rng.uniform(0.10, 0.30) * r
        bd.ellipse([(x + ox - rr) * S, (y - rr * 1.4) * S, (x + ox + rr) * S, (y + rr * 1.4) * S],
                   fill=(58, 88, 44, rng.randint(110, 190)))
    td_im = trunk
    # light from the right: horizontal shading gradient applied through trunk alpha
    arr = np.asarray(trunk, dtype=float).copy()
    # global light map via blurred copy: simple vertical/horizontal ramp inside alpha
    xs = np.arange(rw)[None, :, None] / rw
    ys = np.arange(rh)[:, None, None] / rh
    light = 0.86 + 0.30 * xs - 0.10 * (1 - ys)
    # bark is drawn only where trunk is opaque
    tr_a = (arr[..., 3:4] / 255.0)
    bark_arr = np.asarray(bark, dtype=float)
    bark_rgb = bark_arr[..., :3]
    bark_a = (bark_arr[..., 3:4] / 255.0) * tr_a
    arr[..., :3] = arr[..., :3] * (1 - bark_a) + bark_rgb * bark_a
    arr[..., :3] = np.clip(arr[..., :3] * light, 0, 255)
    trunk = Image.fromarray(arr.astype(np.uint8), 'RGBA')

    # ------------------------------------------------------------------ leaf clusters
    clusters = []
    for lb in limbs:
        p0, p1, p2 = lb['pts']
        clusters.append((p2[0], p2[1], W * rng.uniform(0.15, 0.20)))
        for sb in lb['sub']:
            clusters.append((sb['p1'][0], sb['p1'][1], W * rng.uniform(0.13, 0.19)))
        # a cluster along limb for fullness
        clusters.append((lerp(p1[0], p2[0], 0.5) + rng.uniform(-20, 20) * W / 640,
                         lerp(p1[1], p2[1], 0.5) - rng.uniform(10, 40) * H / 1024,
                         W * rng.uniform(0.14, 0.18)))
    # central crown clusters near trunk top
    tx, ty, tr, _ = trunk_pts[-1]
    for k in range(4):
        clusters.append((tx + rng.uniform(-0.14, 0.14) * W, ty - rng.uniform(0.02, 0.14) * H, W * rng.uniform(0.16, 0.21)))
    # clamp cluster centers & radii so foliage never gets cropped by the canvas
    clusters = [(min(W * 0.86, max(W * 0.14, x)), min(H * 0.46, max(H * 0.14, y)), r) for x, y, r in clusters]
    clusters = [(min(W - r * 1.52, max(r * 1.52, x)), max(r * 1.30, min(H - r * 0.9, y)), r) for x, y, r in clusters]

    # light direction factor: upper-right is bright
    cx0, cy0 = base_x, H * 0.42

    def light_at(x, y, cluster_bias=0.0, rng_=None):
        dx = (x - cx0) / (W * 0.5)
        dy = (cy0 - y) / (H * 0.45)
        l = 0.50 + 0.30 * dx + 0.30 * dy + cluster_bias
        if rng_ is not None:
            l += rng_.uniform(-0.06, 0.06)
        return max(0.0, min(1.0, l))

    foliage_back = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    foliage_mid = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    foliage_hi = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    fb, fm, fh = ImageDraw.Draw(foliage_back, 'RGBA'), ImageDraw.Draw(foliage_mid, 'RGBA'), ImageDraw.Draw(foliage_hi, 'RGBA')

    def leaf_in_cluster(draw, c, rad, t_lo, t_hi, n_leaves, Lr, Wr, curl_r, rib=True):
        cx, cy, cr = c
        for i in range(n_leaves):
            a = rng.uniform(0, 2 * math.pi)
            rr = (rng.random() ** 0.62) * rad
            # push more leaves toward the top/right for lit passes
            lx = cx + math.cos(a) * rr * 1.12
            ly = cy + math.sin(a) * rr * 0.95
            if ly > cy + rad * 0.72:
                ly = cy + rad * 0.72 - rng.uniform(0, rad * 0.1)
            ang = rng.uniform(0, 2 * math.pi)
            if rng.random() < 0.45:
                ang = math.atan2(ly - cy, lx - cx) + rng.uniform(-0.8, 0.8)
            L = rng.uniform(*Lr) * W * (0.78 + 0.30 * rr / max(rad, 1.0))
            Wd = L * rng.uniform(*Wr)
            lt = light_at(lx, ly, rng_=rng)
            # within-pass bias by position in cluster
            pos = ((lx - cx) * 0.55 + (cy - ly) * 0.55) / max(rad, 1.0)
            t = lerp(t_lo, t_hi, max(0.0, min(1.0, 0.55 + 0.45 * pos + 0.35 * (lt - 0.5))))
            mid = pal_col(pal, t, 0.10, rng)
            hi = pal_col(pal, min(1.0, t + 0.16), 0.08, rng)
            ribc = pal_col(pal, max(0.0, t - 0.18)) if rib else None
            draw_leaf(draw, lx * S, ly * S, L * S, Wd * S, ang, mid, hi, ribc,
                      curl=rng.uniform(*curl_r), alpha=255, rib_w=1 if L > 13 * W / 640 else 0)

    # pass 1: dark backing mass for each cluster (shifted slightly down-left)
    for c in clusters:
        cx, cy, cr = c
        for i in range(14):
            a = rng.uniform(0, 2 * math.pi)
            rr = rng.random() * 0.68
            lx = cx - cr * 0.08 + math.cos(a) * rr * cr * 0.92
            ly = cy + cr * 0.06 + math.sin(a) * rr * cr * 0.80
            L = cr * rng.uniform(0.26, 0.40)
            lt = light_at(lx, ly)
            t = 0.02 + 0.16 * lt
            mid = pal_col(pal, t, 0.12, rng)
            hi = pal_col(pal, t + 0.05, 0.10, rng)
            draw_leaf(fb, lx * S, ly * S, L * S, L * 0.55 * S, rng.uniform(0, 6.28), mid, hi, None,
                      curl=rng.uniform(-0.12, 0.12), rib_w=2)

    # pass 2: mid-tone leaves
    for c in clusters:
        cx, cy, cr = c
        leaf_in_cluster(fm, c, cr * 0.98, 0.28, 0.56, 100, (0.115, 0.18), (0.40, 0.50), (-0.16, 0.16))

    # pass 3: lit leaves biased toward upper-right of each cluster
    hi_clusters = [(cx + cr * 0.22, cy - cr * 0.24, cr * 0.86) for cx, cy, cr in clusters]
    for c in hi_clusters:
        cx, cy, cr = c
        for i in range(64):
            a = rng.uniform(0, 2 * math.pi)
            # keep lit pass mostly upper-right crescent
            px = cx + math.cos(a) * (rng.random() ** 0.6) * cr * 0.62 + cr * 0.10
            py = cy + math.sin(a) * (rng.random() ** 0.6) * cr * 0.52 - cr * 0.11
            ang = rng.uniform(0, 2 * math.pi)
            L = rng.uniform(0.095, 0.16) * W
            Wd = L * rng.uniform(0.40, 0.50)
            lt = light_at(px, py)
            t = lerp(0.55, 0.95, max(0.0, min(1.0, 0.25 + 0.55 * lt + rng.uniform(-0.12, 0.12))))
            mid = pal_col(pal, t, 0.08, rng)
            hi = pal_col(pal, min(1.0, t + 0.18), 0.07, rng)
            ribc = pal_col(pal, max(0.0, t - 0.14))
            draw_leaf(fh, px * S, py * S, L * S, Wd * S, ang, mid, hi, ribc, curl=rng.uniform(-0.2, 0.2), rib_w=1)

    # ------------------------------------------------------------------ vines (drawn between mid and hi)
    vines = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    vd = ImageDraw.Draw(vines, 'RGBA')
    for k in range(rng.randint(4, 7)):
        c = rng.choice(clusters[:max(3, len(clusters) // 2)])
        x0 = c[0] + rng.uniform(-0.6, 0.6) * c[2]
        y0 = c[1] + rng.uniform(0.1, 0.5) * c[2]
        vl = rng.uniform(0.12, 0.34) * H
        swayv = rng.uniform(-0.03, 0.03) * W
        pts = []
        for j in range(15):
            u = j / 14
            pts.append((x0 + swayv * math.sin(u * math.pi * rng.uniform(1.0, 2.0)) + rng.uniform(-1, 1) * 0.4,
                        y0 + vl * u))
        for j in range(len(pts) - 1):
            w = max(1, int((2.2 - 1.2 * j / 14) * S))
            vd.line([(pts[j][0] * S, pts[j][1] * S), (pts[j + 1][0] * S, pts[j + 1][1] * S)],
                    fill=(38, 56, 30, 235), width=w)
        for j in range(2, 15):
            if rng.random() < 0.85:
                px, py = pts[j]
                s = rng.choice((-1, 1))
                ang = math.pi / 2 + s * rng.uniform(0.5, 1.3)
                L = rng.uniform(0.022, 0.04) * W
                t = 0.42 + 0.35 * rng.random()
                draw_leaf(vd, (px + s * 4) * S, py * S, L * S, L * 0.45 * S, ang,
                          pal_col(pal, t, 0.1, rng), pal_col(pal, t + 0.15, 0.1, rng), None, curl=0.1, rib_w=0)

    # ------------------------------------------------------------------ compose
    out = canvas
    # trunk shadow veil behind canopy near top
    out = alpha_composite(out, trunk)
    out = alpha_composite(out, foliage_back)
    out = alpha_composite(out, foliage_mid)
    out = alpha_composite(out, vines)
    out = alpha_composite(out, foliage_hi)
    out = texturize(out, seed=seed * 7 + 3, amount=0.09)
    out = out.resize((W, H), Image.LANCZOS)
    out.save(os.path.join(OUT, name))
    print(name, 'saved')


# ============================================================================ PALM
def gen_palm(seed, W=640, H=1024, name='tree_palm_1.png', bend=0.16, n_fronds=11):
    rng = random.Random(seed)
    rw, rh = W * S, H * S
    img = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img, 'RGBA')

    base_x = W * 0.5
    top_x = base_x + bend * W
    top_y = H * 0.215
    # trunk curve
    pts = []
    n = 34
    rb, rt = W * 0.055, W * 0.030
    for i in range(n + 1):
        u = i / n
        y = lerp(H - 2, top_y, u)
        x = base_x + (top_x - base_x) * (u ** 1.8)
        r = lerp(rb, rt, u ** 0.8)
        if u < 0.1:
            r *= 1 + 0.9 * (1 - u / 0.1) ** 2
        pts.append((x, y, r, u))

    # trunk shading polygon
    left = [(x - r, y) for x, y, r, u in pts]
    right = [(x + r, y) for x, y, r, u in pts]
    poly = [(p[0] * S, p[1] * S) for p in left + right[::-1]]
    mask = Image.new('L', (rw, rh), 0)
    ImageDraw.Draw(mask).polygon(poly, fill=255)

    # trunk colour: cylindrical gradient + ring bands
    ty, tx = np.mgrid[0:rh, 0:rw].astype(float)
    # per-row center & radius lookup
    ys = np.clip((H - 2 - ty / S) / max(1.0, (H - 2 - top_y)), 0, 1)
    cx_at = base_x + (top_x - base_x) * (ys ** 1.8)
    r_at = lerp(rb, rt, ys ** 0.8)
    flank = (tx / S - cx_at) / np.maximum(r_at, 1.0)
    lightf = np.clip(0.42 + 0.42 * flank + 0.18 * ys, 0, 1)
    ring = 0.5 + 0.5 * np.sin(ty / S * (2 * math.pi / (H * 0.026)) + 2.5 * np.sin(ty / S * 0.013 + seed))
    ring_dark = np.clip(ring ** 3.2, 0, 1)
    bark_n = np.random.default_rng(seed).standard_normal((rh // 8, rw // 8))
    bn = np.asarray(Image.fromarray(((bark_n - bark_n.min()) / np.ptp(bark_n) * 255).astype(np.uint8)).resize((rw, rh), Image.BICUBIC), dtype=float) / 255.0
    base_c = np.array([122, 98, 70], float)
    dark_c = np.array([56, 42, 28], float)
    lit_c = np.array([176, 152, 112], float)
    col = base_c[None, None, :] * (1 - lightf[..., None]) + lit_c[None, None, :] * lightf[..., None]
    col = col * (1 - 0.72 * ring_dark[..., None]) + dark_c[None, None, :] * (0.72 * ring_dark[..., None])
    col *= (0.86 + 0.28 * bn[..., None])
    # mossy greenish tint low on trunk
    lowm = np.clip((ys - 0.62) / 0.38, 0, 1)
    col = col * (1 - 0.30 * lowm[..., None]) + np.array([70, 92, 52], float)[None, None, :] * (0.30 * lowm[..., None])
    trunk_arr = np.empty((rh, rw, 4), float)
    trunk_arr[..., :3] = np.clip(col, 0, 255)
    trunk_arr[..., 3] = np.asarray(mask, dtype=float)
    img = Image.fromarray(trunk_arr.astype(np.uint8), 'RGBA')
    d = ImageDraw.Draw(img, 'RGBA')

    # crown base bulge (coconut-ish fibres)
    cx_t, cy_t = pts[-1][0], pts[-1][1]
    d.ellipse([(cx_t - rt * 1.5) * S, (cy_t - rt * 1.2) * S, (cx_t + rt * 1.5) * S, (cy_t + rt * 2.2) * S],
              fill=(64, 74, 36, 255))

    # fronds
    frond_specs = []
    for k in range(n_fronds):
        a = -math.pi * (0.08 + 0.84 * (k + rng.uniform(-0.2, 0.2)) / (n_fronds - 1))
        L = W * rng.uniform(0.34, 0.44)
        droop = rng.uniform(0.40, 0.75)
        frond_specs.append((a, L, droop))
    # draw back fronds (more vertical, darker) first
    frond_specs.sort(key=lambda t: -abs(math.sin(t[0])) + rng.uniform(-0.3, 0.3))
    back = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    front = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    db = ImageDraw.Draw(back, 'RGBA')
    df = ImageDraw.Draw(front, 'RGBA')
    for idx, (a, L, droop) in enumerate(frond_specs):
        dark_f = idx < len(frond_specs) * 0.45
        dr = db if dark_f else df
        # rachis control points: start at crown, go along angle, then droop
        p0 = (cx_t, cy_t)
        dirx, diry = math.cos(a), math.sin(a)
        p1 = (cx_t + dirx * L * 0.5, cy_t + diry * L * 0.5 - L * 0.10)
        p2 = (cx_t + dirx * L * 1.0, cy_t + diry * L * 0.55 + L * droop * 0.55)

        def bez(t, p0=p0, p1=p1, p2=p2):
            return ((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
                    (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1])

        # rachis
        rpts = [bez(t) for t in np.linspace(0, 1, 22)]
        for j in range(len(rpts) - 1):
            w = max(1, int((5.5 - 3.5 * j / 21) * S))
            dr.line([(rpts[j][0] * S, rpts[j][1] * S), (rpts[j + 1][0] * S, rpts[j + 1][1] * S)],
                    fill=(74, 92, 44, 255) if dark_f else (116, 132, 62, 255), width=w)
        # leaflets
        n_pairs = 26
        for j in range(2, n_pairs):
            t = j / n_pairs
            px, py = bez(t)
            tx_ = 2 * (1 - t) * (p1[0] - p0[0]) + 2 * t * (p2[0] - p1[0])
            ty_ = 2 * (1 - t) * (p1[1] - p0[1]) + 2 * t * (p2[1] - p1[1])
            ta = math.atan2(ty_, tx_)
            ll = L * (0.36 * (math.sin(math.pi * (0.12 + 0.82 * t)) ** 0.6) + 0.06) * rng.uniform(0.85, 1.1)
            for side in (-1, 1):
                # leaflet points outward & slightly forward, drooping
                la = ta + side * rng.uniform(0.95, 1.25) + 0.18
                lx = px + math.cos(la) * ll
                ly = py + math.sin(la) * ll + ll * rng.uniform(0.18, 0.40)
                mx = px + math.cos(la) * ll * 0.5
                my = py + math.sin(la) * ll * 0.45 - ll * 0.04
                lt = 0.40 + 0.30 * (1 - t) + 0.15 * (1 if side < 0 else 0.3) + 0.12 * (-math.sin(a))
                if dark_f:
                    lt -= 0.22
                lt = max(0.0, min(1.0, lt + rng.uniform(-0.08, 0.08)))
                mid = pal_col(PAL_B, lt * 0.85, 0.08, rng)
                hi = pal_col(PAL_B, min(1.0, lt * 0.85 + 0.20), 0.07, rng)
                # curved leaflet as thin leaf polygon
                ang = math.atan2(ly - my, lx - mx)
                wd = ll * rng.uniform(0.15, 0.20)
                draw_leaf(dr, mx * S, my * S, ll * S, wd * S, ang, mid, hi,
                          pal_col(PAL_B, max(0, lt - 0.15)) if ll > W * 0.05 else None,
                          curl=rng.uniform(0.04, 0.12) * (1 if side > 0 else -1), rib_w=1)
        # tip leaflet
        px, py = bez(1.0)
        draw_leaf(dr, px * S, py * S, L * 0.13 * S, L * 0.045 * S, math.atan2(p2[1] - p1[1], p2[0] - p1[0]),
                  pal_col(PAL_B, 0.5, 0.05, rng), pal_col(PAL_B, 0.72, 0.05, rng), None, curl=0.1, rib_w=0)

    # couple of hanging dead fronds
    dead = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dead, 'RGBA')
    for k in range(2):
        s = rng.choice((-1, 1))
        pts_d = [(cx_t, cy_t + 8)]
        x, y = cx_t, cy_t + 8
        for j in range(12):
            x += s * rng.uniform(3, 9) + rng.uniform(-3, 3)
            y += rng.uniform(14, 26)
            pts_d.append((x, y))
        dd.line([(px * S, py * S) for px, py in pts_d], fill=(104, 82, 44, 235), width=int(4 * S))
        for j in range(2, len(pts_d), 2):
            for sub in range(3):
                lx, ly = pts_d[j]
                L = rng.uniform(22, 38) * W / 640
                draw_leaf(dd, lx * S + rng.uniform(-5, 5) * S, ly * S, L * S, L * 0.26 * S,
                          math.pi / 2 + rng.uniform(-0.7, 0.7), (118, 92, 48), (150, 122, 66), None, curl=0.15, alpha=240, rib_w=0)

    out = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    out = alpha_composite(out, img)
    out = alpha_composite(out, back)
    out = alpha_composite(out, dead)
    out = alpha_composite(out, front)
    out = texturize(out, seed=seed * 5 + 1, amount=0.08)
    out = out.resize((W, H), Image.LANCZOS)
    out.save(os.path.join(OUT, name))
    print(name, 'saved')


# ============================================================================ BUSH / FERN
def gen_bush(seed, W=384, H=224, pal=PAL_B, name='bush_1.png', fern=False):
    rng = random.Random(seed)
    rw, rh = W * S, H * S
    img = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    d = ImageDraw.Draw(img, 'RGBA')
    base_y = H * 0.97
    cx = W * 0.5
    if fern:
        nf = rng.randint(7, 10)
        for k in range(nf):
            a = -math.pi / 2 + rng.uniform(-1.1, 1.1)
            L = rng.uniform(0.55, 0.92) * H * (0.75 + 0.35 * (1 - abs(a + math.pi / 2) / 1.2))
            p0 = (cx + rng.uniform(-0.08, 0.08) * W, base_y)
            bend = rng.uniform(-0.4, 0.4) * L
            outward = 1 if math.cos(a) > 0 else -1
            p2 = (p0[0] + math.cos(a) * L * 1.15 + bend * 0.3, base_y - abs(math.sin(a)) * L * 0.95)
            p1 = (p0[0] + math.cos(a) * L * 0.4, base_y - abs(math.sin(a)) * L * 1.15)
            def bez(t, p0=p0, p1=p1, p2=p2):
                return ((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
                        (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1])
            rpts = [bez(t) for t in np.linspace(0, 1, 20)]
            for j in range(len(rpts) - 1):
                d.line([(rpts[j][0] * S, rpts[j][1] * S), (rpts[j + 1][0] * S, rpts[j + 1][1] * S)],
                       fill=(64, 96, 42, 255), width=max(1, int((3.6 - 2.2 * j / 19) * S)))
            for j in range(2, 22):
                t = j / 22
                px, py = bez(t)
                tx_ = 2 * (1 - t) * (p1[0] - p0[0]) + 2 * t * (p2[0] - p1[0])
                ty_ = 2 * (1 - t) * (p1[1] - p0[1]) + 2 * t * (p2[1] - p1[1])
                ta = math.atan2(ty_, tx_)
                ll = L * (0.24 * (math.sin(math.pi * t) ** 0.55) + 0.05) * rng.uniform(0.8, 1.1)
                for side in (-1, 1):
                    la = ta + side * rng.uniform(0.9, 1.2) + 0.12
                    lx, ly = px + math.cos(la) * ll, py + math.sin(la) * ll + ll * 0.25
                    lt = max(0.0, min(1.0, 0.44 + 0.30 * (1 - t) + rng.uniform(-0.1, 0.1) + (0.06 if side < 0 else 0)))
                    col_lo = pal_col(pal, lt * 0.8, 0.08, rng)
                    col_hi = pal_col(pal, min(1, lt * 0.8 + 0.18), 0.07, rng)
                    ang = math.atan2(ly - py, lx - px)
                    draw_leaf(d, ((px + lx) / 2) * S, ((py + ly) / 2) * S, ll * S, ll * 0.24 * S, ang,
                              col_lo, col_hi, None, curl=0.12 * side, rib_w=1)
        out = texturize(img, seed=seed, amount=0.08).resize((W, H), Image.LANCZOS)
        out.save(os.path.join(OUT, name))
        print(name, 'saved')
        return

    # ---- leafy bush: rounded mass of leaves with lit top
    layers = {0: Image.new('RGBA', (rw, rh), (0, 0, 0, 0)), 1: Image.new('RGBA', (rw, rh), (0, 0, 0, 0)),
              2: Image.new('RGBA', (rw, rh), (0, 0, 0, 0))}
    drs = {k: ImageDraw.Draw(v, 'RGBA') for k, v in layers.items()}
    lobes = []
    nl = rng.randint(6, 8)
    for k in range(nl):
        u = (k + 0.5) / nl
        lx = W * (0.14 + 0.72 * u + rng.uniform(-0.04, 0.04))
        ly = H * (0.42 + 0.22 * (abs(u - 0.5) * 2) ** 1.6 + rng.uniform(-0.05, 0.04))
        lr = H * rng.uniform(0.26, 0.36) * (1.0 - 0.25 * abs(u - 0.5))
        lobes.append((lx, ly, lr))

    def blit(layer_idx, x, y, L, lt, jit=0.1):
        t = max(0.0, min(1.0, lt))
        mid = pal_col(pal, t, jit, rng)
        hi = pal_col(pal, min(1.0, t + 0.16), 0.07, rng)
        ribc = pal_col(pal, max(0.0, t - 0.16))
        ang = rng.uniform(0, 2 * math.pi)
        if rng.random() < 0.5:
            ang = -math.pi / 2 + rng.uniform(-1.1, 1.1)
        draw_leaf(drs[layer_idx], x * S, y * S, L * S, L * rng.uniform(0.38, 0.48) * S, ang, mid, hi, ribc,
                  curl=rng.uniform(-0.16, 0.16), rib_w=1)

    # back dark
    for (lx, ly, lr) in lobes:
        for i in range(22):
            a = rng.uniform(0, 2 * math.pi)
            r = rng.random() ** 0.6
            blit(0, lx + math.cos(a) * r * lr, ly + math.sin(a) * r * lr * 0.8, lr * rng.uniform(0.42, 0.62), 0.03 + 0.10 * rng.random())
    # mid
    for (lx, ly, lr) in lobes:
        for i in range(34):
            a = rng.uniform(0, 2 * math.pi)
            r = rng.random() ** 0.65
            px = lx + math.cos(a) * r * lr * 0.95
            py = ly + math.sin(a) * r * lr * 0.75 - lr * 0.05
            lt = 0.30 + 0.26 * (1 - r) * 0.6 + 0.26 * (0.5 - (py - ly) / (2 * lr)) + rng.uniform(-0.06, 0.06)
            blit(1, px, py, lr * rng.uniform(0.30, 0.46), lt)
    # highlights top
    for (lx, ly, lr) in lobes:
        for i in range(22):
            a = rng.uniform(-math.pi * 0.95, -math.pi * 0.05)
            r = rng.random() ** 0.6
            px = lx + math.cos(a) * r * lr * 0.85
            py = ly + math.sin(a) * r * lr * 0.62
            lt = 0.58 + 0.26 * (0.5 - (px - lx) / (2 * lr)) + 0.10 * (1 - r) + rng.uniform(-0.06, 0.06)
            blit(2, px, py, lr * rng.uniform(0.24, 0.36), lt)

    out = Image.new('RGBA', (rw, rh), (0, 0, 0, 0))
    for k in (0, 1, 2):
        out = alpha_composite(out, layers[k])
    out = texturize(out, seed=seed * 3 + 2, amount=0.08).resize((W, H), Image.LANCZOS)
    out.save(os.path.join(OUT, name))
    print(name, 'saved')


if __name__ == '__main__':
    which = sys.argv[1:] or ['broad', 'palm', 'bush']
    if 'broad' in which:
        gen_broad(101, pal=PAL_A, name='tree_broad_1.png', style=0)
        gen_broad(202, pal=PAL_B, name='tree_broad_2.png', style=1)
        gen_broad(303, pal=PAL_C, name='tree_broad_3.png', style=0)
    if 'palm' in which:
        gen_palm(404, name='tree_palm_1.png', bend=0.14, n_fronds=11)
        gen_palm(505, name='tree_palm_2.png', bend=-0.17, n_fronds=10)
    if 'bush' in which:
        gen_bush(606, name='bush_1.png', pal=PAL_B)
        gen_bush(707, name='bush_2.png', pal=PAL_A)
        gen_bush(808, W=320, H=256, name='fern_1.png', fern=True)
