"""Static .glb (one mesh, one texture) -> MU .bmd (plain version 10, one bone) + texture as WebP.
usage: glb2bmd.py model.glb out.bmd out_texture.webp texture_name.jpg scale [y|z]"""
import sys, struct, io
import numpy as np, trimesh
from PIL import Image
src, out_bmd, out_tex, tex_name, scale = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], float(sys.argv[5])
up = sys.argv[6] if len(sys.argv) > 6 else 'z'   # 'y' for standard glTF, 'z' for files exported Z up
m = trimesh.load(src, force='mesh', process=False)
v = np.asarray(m.vertices, dtype=np.float32)
# glTF is Y up, MU is Z up; rest the model on the ground, centred
if up == 'y':
    v = np.stack([v[:, 0], -v[:, 2], v[:, 1]], axis=1)
turn = np.radians(float(sys.argv[7])) if len(sys.argv) > 7 else 0.0   # degrees around the up axis
rot = np.array([[np.cos(turn), -np.sin(turn), 0], [np.sin(turn), np.cos(turn), 0], [0, 0, 1]], dtype=np.float32)
v = (v @ rot.T) * scale
v[:, 2] -= v[:, 2].min()
v[:, :2] -= (v[:, :2].max(0) + v[:, :2].min(0)) / 2
n = np.asarray(m.vertex_normals, dtype=np.float32)
if up == 'y':
    n = np.stack([n[:, 0], -n[:, 2], n[:, 1]], axis=1)
n = n @ rot.T
uv = np.asarray(m.visual.uv, dtype=np.float32)
uv = np.stack([uv[:, 0], 1.0 - uv[:, 1]], axis=1)   # trimesh flips V on load, MU wants it from the top
f = np.asarray(m.faces)
assert len(v) < 32767 and len(f) < 32767, (len(v), len(f))
def s32(t): return t.encode('ascii')[:31].ljust(32, b'\0')
b = io.BytesIO()
b.write(b'BMD\x0a'); b.write(s32(tex_name.rsplit('.', 1)[0]))
b.write(struct.pack('<HHH', 1, 1, 1))
b.write(struct.pack('<hhhhh', len(v), len(v), len(uv), len(f), 0))
for p in v: b.write(struct.pack('<hxxfff', 0, *p))
for i, p in enumerate(n): b.write(struct.pack('<hxxfffhxx', 0, *p, i))
for t in uv: b.write(struct.pack('<ff', *t))
for t in f:
    i = [int(t[0]), int(t[1]), int(t[2]), 0]
    b.write(struct.pack('<Bx4h4h4hxx8fhxx', 3, *i, *i, *i, *([0.0] * 8), 0))
b.write(s32(tex_name))
b.write(struct.pack('<h?', 1, False))            # one action, one key
b.write(struct.pack('<?', False)); b.write(s32('root')); b.write(struct.pack('<h', -1))
b.write(struct.pack('<fff', 0, 0, 0)); b.write(struct.pack('<fff', 0, 0, 0))
open(out_bmd, 'wb').write(b.getvalue())
img = m.visual.material.baseColorTexture if hasattr(m.visual.material, 'baseColorTexture') else m.visual.material.image
img.convert('RGB').save(out_tex, quality=92)
print(len(v), 'vertices', len(f), 'triangles', 'size', v.max(0) - v.min(0), img.size)
