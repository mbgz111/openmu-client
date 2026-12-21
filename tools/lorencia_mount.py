"""Put a remade Lorencia object (.glb, Y up, from the PC) in the client in place of the original Object1/<name>.bmd.

usage: lorencia_mount.py Name model.glb [uniform|stretch] [bonedump.json]
The new model is fitted to the original's bounding box (centre and ground level kept), written as
Client.Main/Assets/NewModels/Lorencia/<Name>.bmd with its texture in Assets/Remaster/Lorencia/<Name>.webp;
BMDLoader then loads it for "Object1/<Name>.bmd".
"""
import json, os, subprocess, sys
import numpy as np, trimesh

name, glb = sys.argv[1], sys.argv[2]
mode = sys.argv[3] if len(sys.argv) > 3 else 'stretch'
dump = sys.argv[4] if len(sys.argv) > 4 else f'/tmp/ro/{name}.json'
here = os.path.dirname(os.path.abspath(__file__))
A = os.path.join(here, '..', 'Client.Main', 'Assets')
sys.path.insert(0, os.path.join(here, 'skin')); from mu import load, world

d = load(dump); W = world(d['bones'])
P = np.array([(np.array([v[1], v[2], v[3], 1]) @ W[int(v[0])])[:3] if int(v[0]) < len(W) else np.array(v[1:4])
              for m in d['meshes'] for v in m['v']])
lo, hi = P.min(0), P.max(0); size = hi - lo; ctr = (hi + lo) / 2

m = trimesh.load(glb, force='mesh', process=False)
v = np.asarray(m.vertices); v = np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1)
gsize = v.max(0) - v.min(0)
st = size / np.maximum(gsize, 1e-6)
if mode == 'uniform':
    st = np.full(3, min(st[0], st[1], st[2]))
os.makedirs(f'{A}/NewModels/Lorencia', exist_ok=True); os.makedirs(f'{A}/Remaster/Lorencia', exist_ok=True)
cmd = ['python3', os.path.join(here, 'glb2bmd.py'), glb, f'{A}/NewModels/Lorencia/{name}.bmd', f'{A}/Remaster/Lorencia/{name}.webp',
       f'{name}.jpg', '1', 'y', '0', '--fit', *[f'{x:.4f}' for x in st], f'{ctr[0]:.2f}', f'{ctr[1]:.2f}', f'{lo[2]:.2f}']
print(' '.join(cmd)); subprocess.run(cmd, check=True)
