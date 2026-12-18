"""Hand-painted look for a texture: flat colour patches with soft edges, fuller colour, lighter shadows."""
import sys, cv2, numpy as np
def paint(img, sat=1.35, lift=0.10):
    a = img[:, :, 3:] if img.shape[2] == 4 else None
    c = img[:, :, :3]
    h, w = c.shape[:2]
    # work tiled so wrapping textures stay seamless
    t = np.tile(c, (3, 3, 1))[h - h // 2: 2 * h + h // 2, w - w // 2: 2 * w + w // 2]
    for _ in range(3):
        t = cv2.bilateralFilter(t, 9, 45, 7)
    t = cv2.pyrMeanShiftFiltering(t, 6, 18)
    t = cv2.bilateralFilter(t, 7, 30, 5)
    c = t[h // 2: h // 2 + h, w // 2: w // 2 + w]
    hsv = cv2.cvtColor(c, cv2.COLOR_BGR2HSV).astype(np.float32)
    hsv[..., 1] = np.clip(hsv[..., 1] * sat, 0, 255)
    v = hsv[..., 2] / 255.0
    v = v + lift * (1 - v)              # lighter darks
    v = 0.5 + (v - 0.5) * 1.08
    hsv[..., 2] = np.clip(v * 255, 0, 255)
    c = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2BGR)
    return np.dstack([c, a]) if a is not None else c
if __name__ == "__main__":
    src, dst = sys.argv[1], sys.argv[2]
    img = cv2.imread(src, cv2.IMREAD_UNCHANGED)
    if img.ndim == 2: img = cv2.cvtColor(img, cv2.COLOR_GRAY2BGR)
    cv2.imwrite(dst, paint(img), [cv2.IMWRITE_WEBP_QUALITY, 92])
