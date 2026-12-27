"""Puts a man from a face sheet onto the modelled head: where each of his features lies in the pictures against where it lies on the model gives
the shape (a displacement of the head, NAME.txt) and the skin (one picture wrapped round the head by angle, NAME.png). Run: python tools/faces/bake.py heads.npz OUT"""
import sys, numpy as np
from PIL import Image

# The model's features, metres: x (both sides), y, z.
MODEL = dict(pupil=(.0318, 1.6985, .084), eyeOut=(.0466, 1.697, .072), eyeIn=(.0170, 1.697, .083), browIn=(.0140, 1.715, .095), browPk=(.0400, 1.7185, .086), browOut=(.0585, 1.711, .066), alar=(.0185, 1.6630, .088),
    mouthC=(.0235, 1.6322, .083), jaw=(.0660, 1.6322, .020), jawLow=(.0570, 1.6080, .030), cheek=(.0705, 1.6680, .030), skull=(.0757, 1.7300, -.010), earOut=(.0870, 1.6820, -.018), earTop=(.0815, 1.7030, -.015), earBot=(.0775, 1.6500, -.008),
    tip=(0, 1.669, .113), base=(0, 1.6575, .096), mouth=(0, 1.6322, .091), upLip=(0, 1.6400, .094), loLip=(0, 1.6225, .093), chin=(0, 1.6000, .091), chinBot=(0, 1.5830, .072), bridge=(0, 1.6980, .096), brow=(0, 1.7180, .096), fore=(0, 1.7500, .0885), top=(0, 1.8185, -.020), back=(0, 1.7150, -.1148), nape=(0, 1.6100, -.0875))
# In the pictures. `front`: left and right in the picture, or one point; `side`: his profile, facing left; `ear`: the middle of the ear there; crops of the back view: left, right, top of the head, bottom of the hair.
MEN = {
 "0.0": dict(sheet=1, shirt="green", box=((5, 5, 585, 750), (1095, 5, 1339, 374), (843, 381, 1088, 750)), front=dict(pupil=((232, 294), (362, 294)), eyeOut=((202, 298), (392, 298)), eyeIn=((259, 299), (333, 299)), browIn=((267, 267), (316, 267)), browPk=((223, 262), (378, 260)), browOut=((180, 281), (410, 278)), alar=((257, 376), (332, 373)), mouthC=((241, 435), (348, 436)),
        jaw=((166, 435), (427, 435)), jawLow=((202, 500), (385, 500)), cheek=((157, 361), (433, 361)), skull=((134, 215), (456, 215)), earOut=((122, 311), (469, 311)), earTop=((131, 287), (458, 287)), earBot=((155, 395), (432, 395)), tip=(293, 361), base=(294, 389), mouth=(294, 435), upLip=(294, 424), loLip=(297, 458), chinBot=(296, 541), hairline=(297, 157), top=(297, 58)),
        side=dict(tip=(1121.5, 174), bridge=(1141.7, 147), brow=(1136.7, 136), fore=(1147, 98), upLip=(1134.8, 202), loLip=(1136.7, 214), mouth=(1141, 208), chin=(1137.9, 230), chinBot=(1152, 249), base=(1137, 187), back=(1307.7, 118), nape=(1280, 202), top=(1218, 44)), ear=(1232, 167), back=(890, 1042, 421, 640)),
 "3.0": dict(sheet=2, shirt="purple", box=((5, 5, 668, 750), (675, 255, 1005, 500), (675, 507, 1005, 750)), front=dict(pupil=((262, 292), (410, 292)), eyeOut=((229.5, 294), (439, 295)), eyeIn=((291, 296), (382, 296)), browIn=((297, 263), (368, 263)), browPk=((239, 249), (430, 249)), browOut=((205, 281), (467, 280)), alar=((291, 382), (375, 380)), mouthC=((279, 450), (400.5, 450)),
        jaw=((178, 450), (495, 450)), jawLow=((205, 525), (473, 525)), cheek=((177, 365), (497, 365)), skull=((174, 198), (500, 198)), earOut=((147, 315), (526, 315)), earTop=((158, 281), (515, 281)), earBot=((174, 408), (500, 408)), tip=(333, 371), base=(336, 396), mouth=(337.5, 450), upLip=(337, 436), loLip=(337, 470), chinBot=(341, 596), top=(341, 65)),
        side=dict(tip=(754.7, 379), bridge=(773, 352), brow=(769.4, 343), fore=(771, 322), upLip=(766.5, 403), loLip=(768.5, 415), mouth=(772, 409), chin=(764, 433), chinBot=(790, 460), base=(768, 390), back=(915.6, 340), nape=(902, 405), top=(853, 275)), ear=(860, 372), back=(774, 907, 527, 690)),
 "4.0": dict(sheet=3, shirt="purple", box=((5, 5, 585, 750), (1095, 5, 1339, 374), (843, 381, 1088, 750)), front=dict(pupil=((223, 290), (366.5, 290)), eyeOut=((190, 293), (403.6, 294)), eyeIn=((250.5, 296), (338, 296)), browIn=((257, 268), (318, 271)), browPk=((201, 256), (380, 255)), browOut=((173, 278), (426, 284)), alar=((249, 376), (338, 373)), mouthC=((229, 449), (365, 449)),
        jaw=((144, 447), (441, 447)), jawLow=((179.5, 515), (411, 515)), cheek=((141, 349), (450, 349)), skull=((130, 188), (462, 188)), earOut=((101, 305), (490, 305)), earTop=((113, 281), (480, 281)), earBot=((140, 409), (452, 409)), tip=(294, 367), base=(297, 397), mouth=(297, 447), upLip=(297, 438), loLip=(297, 463), chinBot=(297, 562), hairline=(297, 135), top=(300, 58)),
        side=dict(tip=(1111, 191), bridge=(1136, 156), brow=(1129, 143), fore=(1143.6, 97.5), upLip=(1127.6, 219), loLip=(1129, 232), mouth=(1133, 226), chin=(1131, 255), chinBot=(1152, 276), base=(1127, 203), back=(1319, 137), nape=(1303, 215), top=(1236, 49)), ear=(1240, 178), back=(877, 1055, 426, 600)),
}
CZ, CY, W, H, LOW, HIGH = -0.02, 1.690, 2048, 1024, -75.0, 90.0       # the axis it is wrapped round (HaibaPlayer.shader has the same numbers)

def tps(src, dst, smooth=1e-9):
    """A smooth map of the plane (or of space) through the pairs; returns f(points)."""
    n, d = src.shape; k = (lambda r: r) if d == 3 else (lambda r: np.where(r > 0, r * r * np.log(np.maximum(r, 1e-9)), 0))
    r = np.linalg.norm(src[:, None] - src[None], axis=2); P = np.hstack([np.ones((n, 1)), src]); A = np.block([[k(r) + smooth * np.eye(n), P], [P.T, np.zeros((d + 1, d + 1))]]); w = np.linalg.solve(A, np.vstack([dst, np.zeros((d + 1, dst.shape[1]))]))
    return (lambda q: k(np.linalg.norm(q[:, None] - src[None], axis=2)) @ w[:n] + np.hstack([np.ones((len(q), 1)), q]) @ w[n:]), w

def pixel(im, p):
    x, y = np.clip(p[:, 0], 0, im.shape[1] - 1.01), np.clip(p[:, 1], 0, im.shape[0] - 1.01); i, j = x.astype(int), y.astype(int); a, b = (x - i)[:, None], (y - j)[:, None]
    return (im[j, i] * (1 - a) + im[j, i + 1] * a) * (1 - b) + (im[j + 1, i] * (1 - a) + im[j + 1, i + 1] * a) * b

def only(im, box, shirt):
    """The picture in `box` with the wall behind him and his shirt gone: each of their points becomes the nearest one of his."""
    import cv2; from scipy.ndimage import distance_transform_edt as edt
    x0, y0, x1, y1 = box; c = (im[y0:y1, x0:x1] * 255).astype("uint8"); h, w = c.shape[:2]; g = cv2.GaussianBlur(c, (0, 0), 1.2); m = np.zeros((h + 2, w + 2), "uint8")
    for x, y in [(3, 3), (w - 4, 3), (3, h // 3), (w - 4, h // 3), (3, h // 2), (w - 4, h // 2), (w // 4, 3), (3 * w // 4, 3)]: 
        if m[y + 1, x + 1] == 0: cv2.floodFill(g, m, (x, y), 0, (11,) * 3, (11,) * 3, 4 | (255 << 8) | cv2.FLOODFILL_MASK_ONLY | cv2.FLOODFILL_FIXED_RANGE)
    out = m[1:-1, 1:-1] > 0; f = c.astype(float) / 255; green, purple = f[..., 1] - np.maximum(f[..., 0], f[..., 2]) > .03, (f[..., 2] - f[..., 1] > .06) & (f[..., 0] > f[..., 1]); cloth = (green if shirt == "green" else purple) & (np.arange(h)[:, None] > h * .6)
    bad = cv2.dilate((out | cloth).astype("uint8"), np.ones((3, 3), "uint8"), iterations=max(2, round(w / 110))) > 0; i = edt(bad, return_distances=False, return_indices=True); r = im.copy(); far = f[i[0], i[1]]; r[y0:y1, x0:x1] = far; return r

def wrap(v): return np.degrees(np.arctan2(v[:, 0], v[:, 2] - CZ)), np.degrees(np.arctan2(v[:, 1] - CY, np.hypot(v[:, 0], v[:, 2] - CZ)))

def surface(parts):
    """The head as seen from its axis: for each texel of the wrapped picture the place on the model."""
    R = np.zeros((H, W)); at = np.zeros((H, W, 3))
    for v, t in parts:
        u, e = wrap(v); r = np.linalg.norm(v - [0, CY, CZ], axis=1)
        for f in t:
            a = u[f].copy(); 
            if a.max() - a.min() > 180: a[a < 0] += 360
            X, Y = (a / 360 + .5) * W, (HIGH - e[f]) / (HIGH - LOW) * H; x0, x1, y0, y1 = int(X.min()), int(X.max()) + 1, max(0, int(Y.min())), min(H - 1, int(Y.max()) + 1)
            if y1 < y0 or x1 - x0 > 900: continue
            x, y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); den = (Y[1] - Y[2]) * (X[0] - X[2]) + (X[2] - X[1]) * (Y[0] - Y[2])
            if abs(den) < 1e-9: continue
            p = ((Y[1] - Y[2]) * (x - X[2]) + (X[2] - X[1]) * (y - Y[2])) / den; q = ((Y[2] - Y[0]) * (x - X[2]) + (X[0] - X[2]) * (y - Y[2])) / den; s = 1 - p - q; z = p * r[f[0]] + q * r[f[1]] + s * r[f[2]]; xx = x % W
            m = (p > -.02) & (q > -.02) & (s > -.02) & (z > R[y, xx]); R[y[m], xx[m]] = z[m]; at[y[m], xx[m]] = (p[..., None] * v[f[0]] + q[..., None] * v[f[1]] + s[..., None] * v[f[2]])[m]
    hole = R == 0
    if hole.any():
        from scipy.ndimage import distance_transform_edt as edt
        i = edt(hole, return_distances=False, return_indices=True); at = at[i[0], i[1]]
    return at

def man(name, d, head, hair, sheets, out, turn=(128, 150)):
    MODEL = dict(globals()["MODEL"]); parts = [head] + ([hair] if hair else []); v = np.vstack([p[0] for p in parts]); MODEL["top"] = (0, v[:, 1].max(), -.020); mid = v[np.abs(v[:, 1] - 1.73) < .014]; MODEL["skull"] = (np.abs(mid[:, 0]).max(), 1.73, -.010); MODEL["back"] = (0, 1.715, v[np.abs(v[:, 1] - 1.715) < .014][:, 2].min())
    im = np.asarray(Image.open(f"{sheets}/Character_Face_{d['sheet']}.jpg").convert("RGB")).astype(float) / 255; F, S = d["front"], d["side"]
    (pl, py), (pr, _) = F["pupil"]; scale = (pr - pl) / (2 * MODEL["pupil"][0]); mx = (pl + pr) / 2; drop = F["chinBot"][1] - F["pupil"][0][1]; ss = scale * (S["chinBot"][1] - S["top"][1]) / (F["chinBot"][1] - F["top"][1])
    X = lambda p: ((p[0] - mx) / scale, MODEL["pupil"][1] - (p[1] - py) / scale)                      # where he has it, in metres, his eyes on the model's
    zs = {k: (d["ear"][0] - p[0]) / ss for k, p in S.items()}; zoff = np.mean([MODEL[k][2] - zs[k] for k in ("bridge", "brow", "upLip", "loLip", "back")]); zs = {k: z + zoff for k, z in zs.items()}
    src, dst = [], []
    for k, m in MODEL.items():
        if m[0] == 0:
            y = X(F[k])[1] if k in F else m[1]; z = zs.get(k, m[2]); src.append(m); dst.append((0, y, m[2] + .85 * (z - m[2])))
        else:
            a, b = X(F[k][0]), X(F[k][1]); x, y = (b[0] - a[0]) / 2, (a[1] + b[1]) / 2; dz = 0
            for s in (-1, 1): src.append((s * m[0], m[1], m[2])); dst.append((s * x, y, m[2] + dz))
    for a in range(0, 360, 45):                                                                       # the neck stays where the shirt is
        for y in (1.545, 1.50): p = (.062 * np.cos(np.radians(a)), y, .058 * np.sin(np.radians(a)) + .02); src.append(p); dst.append(p)
    src, dst = np.array(src, float), np.array(dst, float); shape, w = tps(src, dst - src, 1e-4)
    rows = np.vstack([np.hstack([src, w[:len(src)]]), np.hstack([np.zeros((4, 3)), w[len(src):]])])
    a, b = [], []
    for k, p in F.items():
        m = (0, 1.7625, 0) if k == "hairline" else MODEL[k]
        if m[0] == 0: a.append((0, m[1])); b.append(p)
        else: a += [(-m[0], m[1]), (m[0], m[1])]; b += [p[0], p[1]]
    nx = lambda q: q * [10, 10]; front, _ = tps(nx(np.array(a)), np.array(b, float), 1e-4)
    a, b = [], []
    for k, p in S.items(): a.append((MODEL[k][2], MODEL[k][1])); b.append(p)
    a.append((-.015, 1.677)); b.append(d["ear"]); fs = ss / scale                                     # heights at the ear are the front picture's
    a.append((-.015, 1.703)); b.append((d["ear"][0] + 2, S["top"][1] + (F["earTop"][0][1] - F["top"][1]) * fs)); a.append((-.010, 1.650)); b.append((d["ear"][0] - 5, S["top"][1] + (F["earBot"][0][1] - F["top"][1]) * fs)); side, _ = tps(nx(np.array(a)), np.array(b, float), 1e-3)
    at = surface(parts).reshape(-1, 3); fp = front(nx(at[:, :2])); sp = side(nx(at[:, [2, 1]])); l, r, top, low = d["back"]; ky = (low - top) / (MODEL["top"][1] - 1.61)
    bp = np.stack([(l + r) / 2 + at[:, 0] / .0757 * (r - l) * .5 * .86, top + (MODEL["top"][1] - at[:, 1]) * ky], 1)
    fb, sb, bb = d["box"]; cf, cs, cb = (pixel(only(im, x, d["shirt"]), q) for x, q in ((fb, fp), (sb, sp), (bb, bp))); ang = np.abs(np.degrees(np.arctan2(at[:, 0], at[:, 2] - CZ)))
    st = lambda x, lo, hi: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))
    near = (ang > 30) & (ang < 47) & (at[:, 1] > 1.64) & (at[:, 1] < 1.72); cs = cs * np.clip(cf[near].mean() / cs[near].mean(), .85, 1.2); wf = 1 - st(ang, 30, 47); wb = st(ang, *turn); c = cf * wf[:, None] + cs * ((1 - wf) * (1 - wb))[:, None] + cb * wb[:, None]
    if hair is None:                                                                   # the crown, where the three pictures would meet like the slices of a cake: hair from the back of the head laid flat on it
        q = np.stack([(l + r) / 2 + at[:, 0] * ky, top + (MODEL["top"][1] - 1.735 + at[:, 2] - CZ) * ky], 1); f = st(at[:, 1], MODEL["top"][1] - .030, MODEL["top"][1] - .012)[:, None]; c = c * (1 - f) + pixel(only(im, bb, d["shirt"]), q) * f
    skin = np.median(cf[(ang < 38) & (at[:, 1] > 1.665) & (at[:, 1] < 1.685) & (np.abs(at[:, 0]) > .03)], 0)
    # Below the jaw no picture is taken straight on: skin of the neck, with the pictures' grain fading out.
    neck = 1 - st(at[:, 1], 1.555, 1.585); c = c * (1 - neck)[:, None] + (skin * .94)[None] * neck[:, None]
    with open(f"{out}/{name}.txt", "w", newline="\n") as g: g.write(f"{len(src)} " + " ".join(f"{x:.4f}" for x in skin) + f" {int(hair is None)}\n" + "\n".join(" ".join(f"{x:.6g}" for x in r) for r in rows) + "\n")
    Image.fromarray((np.clip(c, 0, 1).reshape(H, W, 3) * 255 + .5).astype("uint8")).save(f"{out}/{name}.png"); print(name, "skin", [round(float(x), 3) for x in skin], "moved, mm", (np.abs(dst - src).max(0) * 1000).round(1)); return shape

if __name__ == "__main__":
    d = np.load(sys.argv[1]); HAIR = {"0.0": "Hair_0"}                                 # the others are shaven: painted on the head
    if len(sys.argv) > 3:                                                               # one man with a head of his own (tools/people/man.py): NAME MAN.npz
        n, own = sys.argv[3], np.load(sys.argv[4]); p = own["head_p"]; d = dict(d, Head_9_v=np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1), Head_9_t=own["head_t"]); man(n, MEN[n], (d["Head_9_v"], d["Head_9_t"]), None, "New-3d", sys.argv[2], (120, 138)); sys.exit()   # his head is drawn out to the hair in the picture: no cap over it
    for n, m in MEN.items(): man(n, m, (d["Head_9_v"], d["Head_9_t"]), (d[HAIR[n] + "_v"], d[HAIR[n] + "_t"]) if n in HAIR else None, "New-3d", sys.argv[2])
