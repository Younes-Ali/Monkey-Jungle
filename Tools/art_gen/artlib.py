"""Shared helpers for the procedural jungle art generator."""
import os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Art", "Environment"))
PREV = os.path.join(os.path.dirname(__file__), "preview")
os.makedirs(OUT, exist_ok=True)
os.makedirs(PREV, exist_ok=True)


def spec_noise(h, w, seed, beta=1.8, aniso=(1.0, 1.0), low=0.0, high=1.0):
    """Periodic fractal noise in [0,1]. aniso[0] scales fx, aniso[1] scales fy."""
    rng = np.random.default_rng(seed)
    white = rng.standard_normal((h, w))
    F = np.fft.fft2(white)
    fy = np.fft.fftfreq(h)[:, None] * aniso[1]
    fx = np.fft.fftfreq(w)[None, :] * aniso[0]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1
    amp = f ** (-beta)
    amp[0, 0] = 0
    fm = f / f.max()
    amp[fm > high] = 0
    amp[fm < low] = 0
    out = np.real(np.fft.ifft2(F * amp))
    out -= out.min()
    out /= (out.max() + 1e-9)
    return out


def stretch_noise(h, w, seed, beta=1.9, sy=1.0, sx=1.0):
    """Periodic isotropic noise stretched by (sy, sx) -> smooth natural elongated features."""
    hh = max(2, int(round(h / sy)))
    ww = max(2, int(round(w / sx)))
    n = spec_noise(hh, ww, seed, beta=beta)
    from scipy.ndimage import zoom
    z = zoom(n, (h / hh, w / ww), order=3, mode='grid-wrap', grid_mode=True)
    # zoom can be off by a pixel: crop / wrap-pad to exact size
    if z.shape[0] < h:
        z = np.concatenate([z, z[:h - z.shape[0]]], axis=0)
    if z.shape[1] < w:
        z = np.concatenate([z, z[:, :w - z.shape[1]]], axis=1)
    out = z[:h, :w]
    out -= out.min()
    out /= (out.max() + 1e-9)
    return out


def noise1d(w, seed, beta=1.7, low=0.0, high=1.0):
    n = spec_noise(4, w, seed, beta=beta, low=low, high=high)
    return n[0]


def ramp(t, stops):
    t = np.clip(t, 0.0, 1.0)
    pos = np.array([s[0] for s in stops], dtype=float)
    cols = np.array([s[1] for s in stops], dtype=float)
    return np.stack([np.interp(t, pos, cols[:, c]) for c in range(3)], axis=-1)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-9), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def hexc(s):
    s = s.lstrip('#')
    return np.array([int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16)], dtype=float)


def save_rgb(arr, path, scale_to=None):
    arr = np.clip(arr, 0, 255).astype(np.uint8)
    im = Image.fromarray(arr, 'RGB')
    if scale_to:
        im = im.resize(scale_to, Image.LANCZOS)
    im.save(path)
    return im


def save_rgba(arr, path, scale_to=None):
    arr = np.clip(arr, 0, 255).astype(np.uint8)
    im = Image.fromarray(arr, 'RGBA')
    if scale_to:
        im = im.resize(scale_to, Image.LANCZOS)
    im.save(path)
    return im


def rgba_arr(im):
    return np.asarray(im.convert('RGBA'), dtype=float)


def over(dst, src):
    """Alpha-over src RGBA float array onto dst RGBA float array (both HxWx4, 0..255)."""
    sa = src[..., 3:4] / 255.0
    da = dst[..., 3:4] / 255.0
    oa = sa + da * (1 - sa)
    out_rgb = (src[..., :3] * sa + dst[..., :3] * da * (1 - sa)) / np.maximum(oa, 1e-6)
    out = np.empty_like(dst)
    out[..., :3] = out_rgb
    out[..., 3:4] = oa * 255.0
    return out


def leaf_poly(cx, cy, length, width, angle, curl=0.0, n=9, tip=0.78):
    """Pointed leaf outline (list of points) along `angle` (radians)."""
    ca, sa = math.cos(angle), math.sin(angle)
    left, right = [], []
    for i in range(n + 1):
        u = i / n
        # width profile: pointed at both ends, widest around 45%
        w = width * 0.5 * (math.sin(math.pi * (u ** tip)) ** 0.85)
        x = (u - 0.5) * length
        bend = curl * length * math.sin(math.pi * u)
        for side, lst in ((1, left), (-1, right)):
            px = x
            py = bend + side * w
            lst.append((cx + px * ca - py * sa, cy + px * sa + py * ca))
    return left + right[::-1]


def draw_leaf(draw, cx, cy, length, width, angle, color, curl=0.0, alpha=255, rib=None):
    pts = leaf_poly(cx, cy, length, width, angle, curl)
    col = tuple(int(max(0, min(255, c))) for c in color)
    draw.polygon(pts, fill=col + (int(alpha),))
    if rib is not None:
        ca, sa = math.cos(angle), math.sin(angle)
        p0 = (cx - 0.45 * length * ca, cy - 0.45 * length * sa)
        p1 = (cx + 0.42 * length * ca, cy + 0.42 * length * sa)
        rc = tuple(int(max(0, min(255, c))) for c in rib)
        draw.line([p0, p1], fill=rc + (int(alpha * 0.55),), width=max(1, int(width * 0.08)))


def blade_poly(x0, y_base, height, bend, width, n=10):
    """Curved grass blade polygon growing up from (x0, y_base)."""
    left, right = [], []
    for i in range(n + 1):
        u = i / n
        x = x0 + bend * (u ** 1.8) + 0.15 * bend * math.sin(math.pi * u)
        y = y_base - height * u
        w = width * 0.5 * (1 - u) ** 0.8 + 0.6
        left.append((x - w, y))
        right.append((x + w, y))
    return left + right[::-1]


def tint_image(im, color):
    """Multiply an RGBA image by a colour (float rgb 0..1)."""
    arr = np.asarray(im.convert('RGBA'), dtype=float).copy()
    arr[..., 0] *= color[0]
    arr[..., 1] *= color[1]
    arr[..., 2] *= color[2]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGBA')


def save_meta(png_path, guid, ppu=128, pivot=(0.5, 0.5), max_size=2048):
    """Write a Unity TextureImporter .meta for a single sprite PNG."""
    sprite_id = guid  # unique enough per asset
    meta = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 0
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 9
  spritePivot: {{x: {pivot[0]}, y: {pivot[1]}}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    with open(png_path + '.meta', 'w', encoding='utf-8', newline='\n') as f:
        f.write(meta)
