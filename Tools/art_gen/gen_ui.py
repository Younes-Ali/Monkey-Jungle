"""Generate the soft radial halo used behind the monkey portrait in the menus (Assets/Art/UI/ui_halo.png)."""
import os, hashlib
import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
D = os.path.join(ROOT, 'Assets', 'Art', 'UI')
os.makedirs(D, exist_ok=True)

N = 512
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
x = (xx / (N - 1) - 0.5) * 2
y = (yy / (N - 1) - 0.5) * 2
r = np.sqrt(x * x + y * y)
a = np.clip((1.0 - r) / 0.55, 0, 1)
a = a * a * (3 - 2 * a)
edge = np.exp(-((r - 0.62) / 0.045) ** 2) * 0.35
alpha = np.clip(a * 0.62 + edge, 0, 1)
g = np.clip(0.5 - y * 0.45, 0.25, 1.0)
col = np.stack([g * 0.98, g * 0.90, g * 0.46], -1)
rgb = np.clip(col * 255, 0, 255).astype(np.uint8)
arr = np.dstack([rgb, (alpha * 255).astype(np.uint8)])
Image.fromarray(arr, 'RGBA').save(os.path.join(D, 'ui_halo.png'))

g1 = hashlib.md5(b'monkeyjungle.env.ui_halo.png').hexdigest()
sid = hashlib.md5(b'monkeyjungle.sprite.ui_halo.png').hexdigest()

src = open(os.path.join(ROOT, 'Tools', 'art_gen', 'write_metas.py'), encoding='utf-8').read()
i = src.index('TEMPLATE = """') + len('TEMPLATE = """')
j = src.index('"""', i)
tpl = src[i:j]
txt = tpl.format(guid=g1, px=0.5, py=0.5, ppu=100, compression=0, sprite_id=sid)
txt = txt.replace('wrapU: 1', 'wrapU: 0').replace('wrapV: 1', 'wrapV: 0')  # clamp is fine for a UI glow
with open(os.path.join(D, 'ui_halo.png.meta'), 'w', encoding='utf-8', newline='\n') as f:
    f.write(txt)
print('ui_halo saved', g1)
