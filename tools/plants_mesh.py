"""Small 3D plants for the new flower beds: crossed cards (grass tufts and flowers) with a painted RGBA atlas.

build() scatters them over a rectangle (half sizes hx, hy, already in model units) on the bed floor;
texture() draws the 4 x 1 atlas: grass, pink flower, yellow flower, white daisies.
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SPRITES = 4


def texture(size=256):
    rng = np.random.default_rng(3)
    atlas = Image.new('RGBA', (size * SPRITES, size), (0, 0, 0, 0))
    for k in range(SPRITES):
        im = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        base = size - 2
        blades = 14 if k == 0 else 6
        for _ in range(blades):
            x = size * (0.25 + rng.random() * 0.5)
            top = size * (0.15 + rng.random() * 0.35) if k == 0 else size * (0.45 + rng.random() * 0.3)
            lean = (rng.random() - 0.5) * size * 0.35
            w = size * (0.03 + rng.random() * 0.03)
            g = (int(105 + rng.random() * 40), int(140 + rng.random() * 40), int(55 + rng.random() * 25), 255)
            d.polygon([(x - w, base), (x + w, base), (x + lean, top)], fill=g)
        if k:
            petal = [(240, 120, 170), (250, 200, 70), (250, 250, 240)][k - 1]
            for _ in range(3 if k < 3 else 5):
                cx = size * (0.3 + rng.random() * 0.4)
                cy = size * (0.22 + rng.random() * 0.25)
                r = size * (0.07 if k < 3 else 0.05)
                d.line([(cx, cy), (cx + (rng.random() - 0.5) * 10, base)], fill=(60, 140, 50, 255), width=max(2, size // 64))
                for a in range(5):
                    ang = a * 2 * np.pi / 5 + rng.random()
                    px, py = cx + np.cos(ang) * r, cy + np.sin(ang) * r
                    d.ellipse([px - r * 0.75, py - r * 0.75, px + r * 0.75, py + r * 0.75], fill=petal + (255,))
                c = (250, 210, 60) if k != 2 else (220, 120, 40)
                d.ellipse([cx - r * 0.45, cy - r * 0.45, cx + r * 0.45, cy + r * 0.45], fill=c + (255,))
        im = im.filter(ImageFilter.SMOOTH)
        atlas.paste(im, (k * size, 0))
    return atlas


def build(hx, hy, floor, count, scale, seed=11):
    rng = np.random.default_rng(seed)
    verts, norms, uvs, faces = [], [], [], []
    for i in range(count):
        x = (rng.random() * 2 - 1) * hx * 0.88
        y = (rng.random() * 2 - 1) * hy * 0.8
        k = 0 if rng.random() < 0.45 else 1 + int(rng.random() * 3)
        h = scale * (0.28 + rng.random() * 0.2) * (0.8 if k == 0 else 1.0)
        w = h * 0.9
        a0 = rng.random() * np.pi
        u0, u1 = k / SPRITES + 0.002, (k + 1) / SPRITES - 0.002
        for a in (a0, a0 + np.pi / 2):
            dx, dy = np.cos(a) * w / 2, np.sin(a) * w / 2
            quad = [(x - dx, y - dy, floor), (x + dx, y + dy, floor), (x + dx, y + dy, floor + h), (x - dx, y - dy, floor + h)]
            b = len(verts)
            verts += quad
            norms += [(0.0, 0.0, 1.0)] * 4
            uvs += [(u0, 1.0), (u1, 1.0), (u1, 0.0), (u0, 0.0)]
            faces += [(b, b + 1, b + 2), (b, b + 2, b + 3), (b, b + 2, b + 1), (b, b + 3, b + 2)]
    return (np.array(verts, np.float32), np.array(norms, np.float32), np.array(uvs, np.float32), np.array(faces, np.int64))
