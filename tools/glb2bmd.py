"""Static .glb (one mesh, one texture) -> MU .bmd (plain version 10, one bone) + texture as WebP.

usage: glb2bmd.py model.glb out.bmd out_texture.webp texture_name.jpg scale [y|z] [degrees] [--water water_name.jpg]

- y|z: the up axis of the .glb (standard glTF is y; the files made with the Blender scripts on the PC are z).
- degrees: turn around the up axis.
- --water: copies the faces painted in water colours (turquoise/blue) into a second mesh lying just above them,
  with texture coordinates that run down the falls and outwards over the basins. The game draws that mesh
  additively and scrolls it, so the water flows. Its texture (water_name) is made by water_texture() below.
"""
import io
import struct
import sys

import numpy as np
import trimesh
from PIL import Image, ImageFilter

args = [a for a in sys.argv[1:] if not a.startswith('--')]
water_name = None
if '--water' in sys.argv:
    water_name = sys.argv[sys.argv.index('--water') + 1]
    args.remove(water_name)
fit = None
if '--fit' in sys.argv:
    i = sys.argv.index('--fit')
    k = 7 if len(sys.argv) > i + 6 and sys.argv[i + 6].lstrip('-').replace('.', '', 1).isdigit() else 6
    fit = [float(a) for a in sys.argv[i + 1:i + k]]   # x, y, z stretch, x, y [, z] offset (MU units, after scale)
    for a in sys.argv[i + 1:i + k]:
        args.remove(a)
plants = None
if '--plants' in sys.argv:
    i = sys.argv.index('--plants')
    plants = sys.argv[i + 1:i + 5]          # texture_name.jpg, half length, half width (glb units), count
    for a in plants:
        args.remove(a)
src, out_bmd, out_tex, tex_name, scale = args[0], args[1], args[2], args[3], float(args[4])
up = args[5] if len(args) > 5 else 'z'
turn = np.radians(float(args[6])) if len(args) > 6 else 0.0

m = trimesh.load(src, force='mesh', process=False)
v = np.asarray(m.vertices, dtype=np.float32)
n = np.asarray(m.vertex_normals, dtype=np.float32)
if up == 'y':
    v = np.stack([v[:, 0], -v[:, 2], v[:, 1]], axis=1)
    n = np.stack([n[:, 0], -n[:, 2], n[:, 1]], axis=1)
rot = np.array([[np.cos(turn), -np.sin(turn), 0], [np.sin(turn), np.cos(turn), 0], [0, 0, 1]], dtype=np.float32)
v = (v @ rot.T) * scale
n = n @ rot.T
v[:, 2] -= v[:, 2].min()
v[:, :2] -= (v[:, :2].max(0) + v[:, :2].min(0)) / 2
if fit:
    v = v * np.array(fit[:3], np.float32)
    n = n / np.array(fit[:3], np.float32)
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9
    v[:, 0] += fit[3]
    v[:, 1] += fit[4]
    if len(fit) > 5:
        v[:, 2] += fit[5]
uv = np.asarray(m.visual.uv, dtype=np.float32)
uv = np.stack([uv[:, 0], 1.0 - uv[:, 1]], axis=1)   # trimesh flips V on load, MU reads it from the top
f = np.asarray(m.faces)
img = m.visual.material.baseColorTexture if hasattr(m.visual.material, 'baseColorTexture') else m.visual.material.image
img = img.convert('RGB')

meshes = [(v, n, uv, f, tex_name)]

if water_name:
    pix = np.asarray(img).astype(np.int32)
    h, w = pix.shape[:2]
    cuv = uv[f].mean(axis=1)
    c = pix[np.clip((cuv[:, 1] * (h - 1)).astype(int), 0, h - 1), np.clip((cuv[:, 0] * (w - 1)).astype(int), 0, w - 1)]
    is_water = (c[:, 2] > c[:, 0] + 25) & (c[:, 1] > c[:, 0] + 10)
    wf = f[is_water]
    used = np.unique(wf)
    remap = -np.ones(len(v), dtype=np.int64)
    remap[used] = np.arange(len(used))
    wv = v[used] + n[used] * (0.006 * scale)          # a hair above the painted water
    wn = n[used]
    height = max(float(v[:, 2].max()), 1e-3)
    radius = np.linalg.norm(wv[:, :2], axis=1)
    angle = np.arctan2(wv[:, 1], wv[:, 0])
    # v grows downwards and outwards, u goes around: scrolling v makes the water fall and spread.
    wuv = np.stack([angle / (2 * np.pi) * 3.0, (height - wv[:, 2]) / height * 2.5 + radius / height * 1.5], axis=1)
    meshes.append((wv, wn, wuv.astype(np.float32), remap[wf], water_name))
    print('water faces', len(wf), 'of', len(f))

if plants:
    import plants_mesh
    pname, hx, hy, count = plants[0], float(plants[1]) * scale, float(plants[2]) * scale, int(plants[3])
    inside = (np.abs(v[:, 0]) < hx * 0.8) & (np.abs(v[:, 1]) < hy * 0.8)
    floor = float(np.median(v[inside, 2])) if inside.any() else 0.0
    pv, pn, puv, pf = plants_mesh.build(hx, hy, floor, count, scale)
    meshes.append((pv, pn, puv, pf, pname))
    print('plants', count, 'floor', floor)

for mv, _, _, mf, _ in meshes:
    assert len(mv) < 32767 and len(mf) < 32767, (len(mv), len(mf))


def s32(t):
    return t.encode('ascii')[:31].ljust(32, b'\0')


b = io.BytesIO()
b.write(b'BMD\x0a')
b.write(s32(tex_name.rsplit('.', 1)[0]))
b.write(struct.pack('<HHH', len(meshes), 1, 1))
for slot, (mv, mn, muv, mf, mtex) in enumerate(meshes):
    # The texture slot is what the game compares with an object's BlendMesh, so each mesh gets its own.
    b.write(struct.pack('<hhhhh', len(mv), len(mv), len(muv), len(mf), slot))
    for p in mv:
        b.write(struct.pack('<hxxfff', 0, *p))
    for i, p in enumerate(mn):
        b.write(struct.pack('<hxxfffhxx', 0, *p, i))
    for t in muv:
        b.write(struct.pack('<ff', *t))
    for t in mf:
        i = [int(t[0]), int(t[1]), int(t[2]), 0]
        b.write(struct.pack('<Bx4h4h4hxx8fhxx', 3, *i, *i, *i, *([0.0] * 8), 0))
    b.write(s32(mtex))
b.write(struct.pack('<h?', 1, False))            # one action, one key
b.write(struct.pack('<?', False))
b.write(s32('root'))
b.write(struct.pack('<h', -1))
b.write(struct.pack('<fff', 0, 0, 0))
b.write(struct.pack('<fff', 0, 0, 0))
open(out_bmd, 'wb').write(b.getvalue())
img.save(out_tex, quality=92)
print(len(v), 'vertices', len(f), 'triangles', 'size', v.max(0) - v.min(0), img.size)


def water_texture(path, size=256, seed=7):
    """Bright painted streaks on black, tileable: drawn additively it reads as moving water."""
    rng = np.random.default_rng(seed)
    a = np.zeros((size, size), np.float32)
    yy, xx = np.mgrid[0:size, 0:size] / size
    for _ in range(26):
        x0, ph, wid, amp = rng.random(), rng.random() * 6.283, 0.008 + rng.random() * 0.02, 0.03 + rng.random() * 0.05
        cx = (x0 + amp * np.sin(yy * 6.283 * 2 + ph)) % 1.0
        d = np.minimum(np.abs(xx - cx), 1 - np.abs(xx - cx))
        length = 0.25 + rng.random() * 0.5
        start = rng.random()
        t = (yy - start) % 1.0
        fade = np.clip(1 - t / length, 0, 1) * np.clip(t / 0.05, 0, 1)
        a = np.maximum(a, np.clip(1 - d / wid, 0, 1) * fade * (0.5 + rng.random() * 0.5))
    rgb = np.stack([a * 0.55, a * 0.95, a * 1.0], axis=2)
    im = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    im.save(path, quality=92)


if plants:
    plants_mesh.texture().save(out_tex.replace(tex_name.rsplit('.', 1)[0], plants[0].rsplit('.', 1)[0]), lossless=True)

if water_name:
    water_texture(out_tex.replace(tex_name.rsplit('.', 1)[0], water_name.rsplit('.', 1)[0]))
