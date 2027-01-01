"""Faces and hair of the rooftop men, made for the head that man.py bends into shape (all of it drawn by formulas: original work).
  python tools/people/looks.py h1.npz ours.npz hair.npz (older_hair.py) game/Assets/Hadaf/Street/Player OUT    then   blender -b art/street-player/Street_Player_Work.blend -P tools/people/export.py -- OUT/men.npz OUT/Men.fbx
OUT/Skin.png   what skin does to his colour (128 is none), lips in alpha         OUT/Hairs.png   single hairs: brows, beard, scalp, each as bright as it is early to grow; how far inside the hairline in alpha
OUT/Strands.png   locks for the cards, eight across: four straight, two wavy, two curled; brightness, which hair, along the hair, cover
OUT/men.npz    as man.py wrote it there before, with points of their own for the skin between the lips, colours (shut-in-ness, mouth, eye), and ten heads of hair: a cap underneath and cards over it.
The pictures lie round the head as Wrapped() of HaibaPlayer.shader reads them."""
import sys, os, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter, zoom
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); a = sys.argv; OUT = a[5]; HAIR = np.load(a[3]); PLAYER = a[4]; sys.argv = ["man.py", a[1], a[2], PLAYER, OUT]
import man
V, F = man.hv.copy(), man.hf.copy(); W_, H_ = 2048, 1024; C = np.array([0, 1.690, -.02]); R = np.random.default_rng(7); st = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); unit = lambda v: v / (np.linalg.norm(v, axis=-1, keepdims=True) + 1e-12)
def polar(p): v = p - C; return np.degrees(np.arctan2(v[..., 0], v[..., 2])), np.degrees(np.arctan2(v[..., 1], np.hypot(v[..., 0], v[..., 2])))
def pixel(p): az, el = polar(p); return (az / 360 + .5) * W_ - .5, (90 - el) / 165 * H_ - .5

# ------------------------------------------------------------------ points: the eyes, the skin between the lips, and how shut in each place is
n = len(V); own = np.arange(n); strip = np.zeros(len(F), bool)
for i, j, *_ in man.lips: strip[i:j] = True
was = np.unique(np.vstack([man.hf[strip]])); at = np.full(len(man.H), -1); at[man.used] = np.arange(len(man.used)); one, two = (at[np.array(c)] for c in man.lips[0][2:]); upper, lower = (one, two) if V[one, 1].mean() > V[two, 1].mean() else (two, one)
mend = lambda c: (lambda o: (V[c][o, 0], V[c][o, 1]))(np.argsort(V[c][:, 0])); seam = lambda x: (np.interp(x, *mend(upper)) + np.interp(x, *mend(lower))) / 2                   # the line where the lips meet
q = np.abs(V[:, 0]) - .0318; lift = np.clip(1 - (q / .0165) ** 2, 0, 1); V[:, 1] += np.where((V[:, 2] > .045) & ~np.isin(np.arange(n), was), .0019 * lift * np.exp(-((V[:, 1] - 1.7050) / .0042) ** 2), 0)               # eyes a little more open
e = (np.abs(V[:, 0]) > .0745) & (V[:, 1] > 1.690); ed_ = np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); ed_ = np.vstack([ed_, ed_[:, ::-1]])                                    # ears round at the top: each point there goes towards its neighbours
for _ in range(7): m = np.zeros_like(V); c = np.zeros(n); np.add.at(m, ed_[:, 0], V[ed_[:, 1]]); np.add.at(c, ed_[:, 0], 1); V[e] += .5 * (m[e] / np.maximum(c[e], 1)[:, None] - V[e])
skinF = F[~strip]
for _ in range(300):
    was = own.copy(); m = own[skinF].min(1); [np.minimum.at(own, skinF[:, j], m) for j in range(3)]
    if (was == own).all(): break
eye = own != np.bincount(own).argmax(); used = np.zeros(n, bool); used[np.unique(skinF)] = True; eye &= used; print("eye points", eye.sum())
ids = np.unique(F[strip]); new = np.arange(n); new[ids] = np.arange(n, n + len(ids)); F[strip] = new[F[strip]]; V = np.vstack([V, V[ids]]); src = np.r_[np.arange(n), ids]; isMouth = np.arange(len(V)) >= n; eye = eye[src]
N = np.zeros_like(V); fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
for j in range(3): np.add.at(N, F[:, j], fn)
N = unit(N); tri = V[F]
def shut(at, n_, rays=96, far=.05):
    """the part of the sky a point does not see, by rays against the head's own triangles"""
    d = R.normal(size=(rays, 3)); d = unit(d); e1, e2 = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]; hit = np.zeros(len(at)); total = np.zeros(len(at)); mid = tri.mean(1)
    for r in d:
        c = n_ @ r; go = np.nonzero(c > .05)[0]; h = np.cross(r, e2); det = (e1 * h).sum(1); ok = np.abs(det) > 1e-14; side = unit(np.cross(r, [.3, .9, .1])); up_ = np.cross(r, side); B = cKDTree(np.stack([mid @ side, mid @ up_], 1)); near = B.query_ball_point(np.stack([at[go] @ side, at[go] @ up_], 1), .006)
        ln = np.array([len(x) for x in near]); I = np.repeat(go, ln); T = np.concatenate([np.array(x, int) for x in near]); s = at[I] + n_[I] * .0006 - tri[T, 0]; f = 1 / np.where(ok[T], det[T], 1); u = f * (s * h[T]).sum(1); q = np.cross(s, e1[T]); v = f * (q @ r); t = f * (e2[T] * q).sum(1)
        g = ok[T] & (u > 0) & (v > 0) & (u + v < 1) & (t > .0008) & (t < far); w = np.zeros(len(at)); w[I[g]] = np.maximum(w[I[g]], 1 - t[g] / far * .7); hit += w * np.maximum(c, 0); total += np.maximum(c, 0)
    return 1 - hit / np.maximum(total, 1e-6)
ao = shut(V, N); near = cKDTree(V).query(V, 7)[1]; ao = np.where(eye, ao, .5 * ao + .5 * ao[near].mean(1)); ring = np.zeros(len(V), bool); ring[np.unique(F[strip])] = True; ring[ids] = True; low = V[:, 1] < seam(V[:, 0]); low[upper] = False; low[lower] = True; low[n:] = low[ids]          # the edge of the lips: their real opening, however nearly they meet
x_ = np.abs(V[:, 0]); oval = np.sqrt(np.clip(1 - (x_ / .0240) ** 2, 0, 1)) ** .8; jaw = np.where(low, oval + (1 - oval) * st(1.632 - V[:, 1], 0, .024), 0) * (1 - st(x_, .044, .078)) * st(V[:, 2], .018, .053) * st(V[:, 1], 1.545, 1.575)
colour = np.stack([ao, isMouth * 1., eye * 1., jaw], 1); print("lips", ring.sum(), "low", (ring & low).sum(), "jaw there", jaw[ring & low].max().round(2)); print("open sky", np.percentile(ao, [1, 10, 50, 90]).round(2))

# ------------------------------------------------------------------ where things are on the pictures
X, Y = np.meshgrid(np.arange(W_), np.arange(H_)); AZ, EL = ((X + .5) / W_ - .5) * 360, 90 - (Y + .5) / H_ * 165; vis = ~eye & ~isMouth; azv, elv = polar(V[vis]); far = np.linalg.norm(V[vis] - C, axis=1)
dirs = lambda az, el: np.stack([np.sin(np.radians(az)) * np.cos(np.radians(el)), np.sin(np.radians(el)), np.cos(np.radians(az)) * np.cos(np.radians(el))], -1)
def reach(tris, holes):
    """how far the head goes, by direction: its triangles drawn on a picture of half the size"""
    w, h = W_ // 2, H_ // 2; out = np.zeros((h, w)); az, el = polar(V); r = np.linalg.norm(V - C, axis=1)
    for t in tris:
        a, b = (az[t] / 360 + .5) * w - .5, (90 - el[t]) / 165 * h - .5
        if a.max() - a.min() > w / 2: a[a < w / 2] += w
        x0, x1, y0, y1 = int(np.floor(a.min())), int(np.ceil(a.max())) + 1, max(0, int(np.floor(b.min()))), min(h, int(np.ceil(b.max())) + 1)
        if y1 <= y0: continue
        x, y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); den = (b[1] - b[2]) * (a[0] - a[2]) + (a[2] - a[1]) * (b[0] - b[2])
        if abs(den) < 1e-9: continue
        p = ((b[1] - b[2]) * (x - a[2]) + (a[2] - a[1]) * (y - b[2])) / den; q = ((b[2] - b[0]) * (x - a[2]) + (a[0] - a[2]) * (y - b[2])) / den; m = (np.minimum(np.minimum(p, q), 1 - p - q) > -.02); d = p * r[t[0]] + q * r[t[1]] + (1 - p - q) * r[t[2]]; np.maximum.at(out, (y[m], x[m] % w), d[m])
    from scipy.ndimage import distance_transform_edt as edt
    j = edt(out <= 0, return_distances=False, return_indices=True); out = out[j[0], j[1]]; return gaussian_filter(out, (1.2, 1.2), mode=("nearest", "wrap"))
earV = (np.abs(polar(V)[0]) > 66) & (np.abs(polar(V)[0]) < 108) & (polar(V)[1] > -32) & (polar(V)[1] < 16) & (np.abs(V[:, 0]) > .070); faceF = F[~eye[F].any(1)]; FAR = reach(faceF[~earV[faceF].any(1)], 0)
from scipy.ndimage import map_coordinates
def skull(d):                                                               # how far the head goes in a direction, without the ears
    az, el = polar(C + d); return map_coordinates(FAR, [np.clip((90 - el) / 165 * (H_ // 2) - .5, 0, H_ // 2 - 1), (az / 360 + .5) * (W_ // 2) - .5], order=1, mode="grid-wrap")
small = dirs(AZ[::4, ::4], EL[::4, ::4]); P3 = C + small * skull(small.reshape(-1, 3)).reshape(small.shape[:2])[..., None]; big = lambda m: zoom(m, 4, order=1, mode="nearest", grid_mode=True); px, py, pz = (big(P3[..., k]) for k in range(3)); ax = np.abs(px)
knots = np.array([(0, 36.5), (16, 37), (30, 38.5), (39, 36), (44, 30), (47, 21), (51, 11), (54, 3), (57, -4), (60, -13), (68, -14), (72, -5), (75, 5), (81, 13), (94, 15), (101, 6), (105, -9), (113, -24), (130, -32), (180, -35)], float)
def inside(az, el):                                                         # how far inside the hairline, degrees
    z = np.abs(az); d = lambda z, el: np.interp(z, knots[:, 0], knots[:, 1]); s = [el - d(z + o, el) for o in (-1.5, 0, 1.5)]; return np.sum(s, 0) / 3 * np.where((z > 41) & (z < 62) | (z > 70) & (z < 80) | (z > 97) & (z < 113), .55, 1)
calm = .25 + .75 * np.clip((EL + 62) / 25, 0, 1)
def noise(size, k=0): r = np.random.default_rng(50 + k); g = gaussian_filter(r.normal(size=(H_, W_)), (size, size), mode=("nearest", "wrap")); return g / g.std() * calm

# ------------------------------------------------------------------ the skin
blob = lambda cx, cy, r, ry=None: np.exp(-((ax - cx) / r) ** 2 - ((py - cy) / (ry or r)) ** 2) * (pz > 0)
skin = np.ones((H_, W_, 3)); add = lambda m, c: skin.__imul__(1 + m[..., None] * np.array(c)); red = blob(.041, 1.672, .017, .014) * .9 + blob(0, 1.668, .012) * 1.0 + blob(.016, 1.663, .008) * .7 + .35 * blob(0, 1.600, .016); red += np.exp(-((np.abs(AZ) - 86) / 9) ** 4 - ((EL + 8) / 17) ** 4) * .9
add(red * (1 + .15 * noise(9, 1)), (.05, -.10, -.11)); add(blob(.032, 1.690, .018, .0085), (-.13, -.16, -.10)); add(blob(.0165, 1.697, .006, .008), (-.10, -.16, -.13)); add(blob(0, 1.752, .045, .018), (.03, .03, -.01)); add(blob(0, 1.684, .006, .018), (.04, .04, .03))
add(.030 * noise(22, 2) + .022 * noise(7, 3), (.6, 1, 1)); add(.018 * noise(1.1, 4), (1, 1, 1)); pore = np.clip(noise(.8, 5) - 1.55, 0, 2); add(pore * (blob(0, 1.668, .020) + blob(.030, 1.668, .022) + .35 * blob(0, 1.745, .05, .025)), (-.10, -.12, -.12)); add(st(py, 1.585, 1.560) * (pz > -.01), (-.06, -.07, -.06))
for cx in (0.,): add(np.exp(-((ax - .0026) / .0011) ** 2) * st(py, 1.641, 1.644) * (1 - st(py, 1.652, 1.656)) * (pz > .05), (.05, .05, .05))
lips = np.clip(gaussian_filter(zoom(np.asarray(Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "lips.png"))) / 255., 2, order=1), 1.6), 0, 1); upper = st(py, 1.6305, 1.6335); crack = np.clip(1 + .5 * np.sin(AZ * 7 + 2 * noise(6, 6)) * noise(3, 7) * .25, .6, 1.4); add(lips * (1 + .25 * upper), (-.16, -.38, -.33)); add(lips * (crack - 1), (.10, .10, .10)); edge = gaussian_filter(lips, 5) - lips; add(np.clip(edge, 0, 1) * .5, (.06, .05, .04))
Image.fromarray((np.clip(np.dstack([skin / 2, lips]), 0, 1) * 255 + .5).astype("uint8"), "RGBA").save(f"{OUT}/Skin.png")

# ------------------------------------------------------------------ single hairs
def draw(lines, early, S=2):
    """lines: n hairs of m points on the head (n, m, 3); brighter: earlier. Drawn twice as fine, the brightest wins."""
    w, h = W_ * S, H_ * S; img = np.zeros((h, w), np.float32); n_, m_ = lines.shape[:2]; k = 7; t = np.linspace(0, m_ - 1.001, (m_ - 1) * k); i = t.astype(int); f = (t - i)[None, :, None]; p = lines[:, i] * (1 - f) + lines[:, i + 1] * f; x, y = pixel(p); x, y = ((x + .5) * S).astype(int) % w, np.clip(((y + .5) * S).astype(int), 0, h - 1)
    e = np.repeat(early[:, None], len(t), 1) * (1 - .35 * (t / m_) ** 2)[None]; np.maximum.at(img, (y.ravel(), x.ravel()), e.ravel().astype(np.float32)); thick = np.maximum(img, np.maximum(np.roll(img, 1, 1), np.roll(img, 1, 0)) * .8); return thick.reshape(H_, S, W_, S).mean((1, 3)) * .55 + thick.reshape(H_, S, W_, S).max((1, 3)) * .45
def on(d, lift=0.): d = unit(d); return C + d * (skull(d.reshape(-1, 3)).reshape(d.shape[:-1]) + lift)[..., None]
def face_at(x, y):                                                          # the front of the face at x, y
    g = np.stack([x, y - C[1], np.full_like(x, .11)], -1)
    for _ in range(6): p = on(g); g = np.stack([x, y - C[1], p[..., 2] - C[2]], -1)
    return p
brow = []; early = []
for s in (-1, 1):
    k = 620; u = R.beta(1.1, 1.25, k); x = .0118 + u * .0420; line = np.interp(x, [.010, .024, .040, .055], [1.7120, 1.7143, 1.7152, 1.7122]); half = np.interp(u, [0, .12, .55, 1], [.0027, .0036, .0031, .0012]); off = R.normal(0, .52, k); y = line + off * half
    ang = np.radians(np.interp(u, [0, .15, .4, 1], [72, 42, 16, -9]) + R.normal(0, 9, k) - 22 * off * (u > .15)); L = np.interp(u, [0, .3, 1], [.0048, .0066, .0042]) * R.uniform(.7, 1.15, k); t = np.linspace(0, 1, 4)[None]; xx = x[:, None] + np.cos(ang)[:, None] * L[:, None] * t; yy = y[:, None] + np.sin(ang)[:, None] * L[:, None] * t - .0010 * t ** 2; brow.append(face_at(s * xx, yy)); early.append(np.clip(1.02 - .42 * np.abs(off) - .25 * R.random(k), .12, 1))
brows = draw(np.concatenate(brow), np.concatenate(early))
k = 44000; az = R.uniform(-105, 105, k); el = R.uniform(-60, 0, k); d = dirs(az, el); p0 = on(d); flow = np.stack([.25 * np.sin(np.radians(az)), np.full(k, -1.), np.full(k, .1)], 1) + R.normal(0, .22, (k, 3)); L = R.uniform(.0016, .0036, k); beard = draw(np.stack([on(p0 + flow * (L * t)[:, None] - C) for t in np.linspace(0, 1, 3)], 1), R.uniform(.12, 1, k))
k = 190000; d = R.normal(size=(k, 3)); d = unit(d); d = d[d[:, 1] > -.72]; k = len(d); p0 = on(d); whorl = np.array([.012, 1.800, -.075]); flow = p0 - whorl; flow[:, 1] -= .05; flow = unit(flow) + R.normal(0, .15, (k, 3)); L = R.uniform(.0012, .0026, k); scalp = draw(np.stack([on(p0 + flow * (L * t)[:, None] - C) for t in np.linspace(0, 1, 3)], 1), R.uniform(.15, 1, k))
line = inside(AZ, EL) + 1.1 * noise(14, 8) + .5 * noise(4, 9)
Image.fromarray((np.clip(np.dstack([brows, beard, scalp, .5 + line / 40]), 0, 1) * 255 + .5).astype("uint8"), "RGBA").save(f"{OUT}/Hairs.png")

# ------------------------------------------------------------------ locks for the cards: v runs from the root (bottom of the picture) to the tip
TW, TH = 1024, 512; SS = 2; col = TW // 8 * SS; sheet = np.zeros((TH * SS, TW * SS, 4), np.float32); t = np.linspace(0, 1, TH * SS)
for c in range(8):
    for h in range(46 if c < 4 else 40):
        x0 = R.uniform(.10, .90); ends = 1 - .55 * R.random() ** 1.6 if c < 6 else R.uniform(.7, 1); begin = .22 * R.random() ** 2; bunch = .5 + (x0 - .5) * (1 - .45 * t ** 1.5) + R.normal(0, .05) * t ** 2
        wave = 0 if c < 4 else .055 * np.sin(t * (9 if c < 6 else 17) + x0 * 2.0 + c) * st(t, 0, .2); x = bunch + wave + .006 * np.sin(t * 21 + h); bright, who = R.uniform(.55, 1), R.random(); wide = R.uniform(1.6, 3.0) * SS * (1 - .6 * t ** 2)
        for y in range(int(begin * len(t)), int(ends * len(t))):
            a, b = x[y] * col - wide[y] / 2, x[y] * col + wide[y] / 2; i, j = int(max(3, a)), int(min(col - 3, b + 1))
            if j > i: q = (np.arange(i, j) - (a + b) / 2) / max(wide[y] / 2, .5); row = len(t) - 1 - y; sheet[row, c * col + i:c * col + j] = np.stack([bright * (1 - .35 * q ** 2), np.full(j - i, who), np.full(j - i, t[y]), np.ones(j - i)], 1)
s = sheet.reshape(TH, SS, TW, SS, 4); cover = s[..., 3].mean((1, 3)); rgb = s[..., :3].sum((1, 3)) / np.maximum(s[..., 3].sum((1, 3)), 1e-6)[..., None]; from scipy.ndimage import distance_transform_edt as edt; j = edt(cover < .02, return_distances=False, return_indices=True); rgb = rgb[j[0], j[1]]
Image.fromarray((np.clip(np.dstack([rgb, cover]), 0, 1) * 255 + .5).astype("uint8"), "RGBA").save(f"{OUT}/Strands.png")

# ------------------------------------------------------------------ ten heads of hair
def height(i):
    """how high the older hair of this kind stands above the head, by direction"""
    p, t_ = HAIR[f"p{i}"], HAIR[f"t{i}"]; p = man.up(p); w = R.dirichlet((1, 1, 1), (len(t_), 6)); q = (w[..., None] * p[t_][:, None]).sum(2).reshape(-1, 3); q = np.vstack([q, p]); d = unit(q - C); h = np.linalg.norm(q - C, axis=1) - skull(d); m = h > .001; q, d, h = q[m], d[m], h[m]; T = cKDTree(d)
    def f(e): r, j = T.query(unit(e), 10); top = np.take_along_axis(h[j], np.argsort(-h[j], 1)[:, 2:7], 1).mean(1); return top * st(r[:, 0], .10, .03)
    return f
def go(p, d, up):                                                           # along d, but along the head
    return unit(d - up * (d * up).sum(-1, keepdims=True))
def cards(style, count, long, wide, flow, cap, lift=(.0, .0015, .0035), seg=5, cols=(0, 1, 2, 3), keep=None, curl=0, edge=-1.2, mess=.12):
    d = unit(R.normal(size=(count * 14, 3))); az, el = polar(C + d); ok = inside(az, el) > edge; ok &= True if keep is None else keep(C + d * .1, az, el); d = d[ok]; pick = [0]; D = np.full(len(d), 9.0)      # roots far from one another
    for _ in range(min(count, len(d)) - 1): D = np.minimum(D, np.linalg.norm(d - d[pick[-1]], axis=1)); pick.append(int(D.argmax()))
    d = d[pick]; k = len(d); az, el = polar(C + d); low = st(inside(az, el), -1.5, 7); p = C + d * (skull(d) + cap(d) * (.25 + .55 * low))[:, None]; dir_ = unit(flow(p) + R.normal(0, mess, (k, 3))); Ls = long(p, az, el) * R.uniform(.75, 1.2, k); Ps = []; Us = []; turn = R.choice([-1, 1], k); phase = R.uniform(0, 6.28, k); rise = R.uniform(.6, 1.25, k); base = R.uniform(0, 1, k) ** 1.5
    for j in range(seg + 1):
        v = j / seg; up = unit(p - C); h = cap(up); want = skull(up) + h * (.30 + .70 * st(np.full(k, v), 0, .35)) * (.35 + .65 * np.maximum(low, v)) + np.interp(v, [0, .5, 1], lift) * rise - .0022 * base; want = np.maximum(want, skull(up) + .0012); q = C + up * want[:, None]; side = np.cross(dir_, up)
        if curl: ph = phase + turn * v * 6.28 * 1.15; q = q + up * (curl * (1.0 + .8 * v + np.sin(ph) * .6))[:, None] + side * (curl * np.cos(ph))[:, None]
        Ps.append(q); Us.append(up); dir_ = go(p, unit(flow(p) * .30 + dir_), up); p = p + dir_ * (Ls / seg)[:, None]
    Ps, Us = np.stack(Ps, 1), np.stack(Us, 1); T_ = unit(np.gradient(Ps, axis=1)); sd = unit(np.cross(T_, Us)); w = (wide * R.uniform(.7, 1.25, k))[:, None, None] * np.interp(np.linspace(0, 1, seg + 1), [0, .2, .7, 1], [.8, 1, .95, .7])[None, :, None] / 2
    A, B = Ps - sd * w - Us * .0009, Ps + sd * w - Us * .0009; n_ = unit(.75 * Us + .25 * unit(np.cross(sd, T_)) * np.sign((np.cross(sd, T_) * Us).sum(-1, keepdims=True))); P = np.stack([A, B], 2).reshape(-1, 3); Nn = np.stack([unit(n_ - .25 * sd), unit(n_ + .25 * sd)], 2).reshape(-1, 3)
    c = R.choice(cols, k); flip = R.random(k) < .5; u0, u1 = (c + np.where(flip, .97, .03)) / 8, (c + np.where(flip, .03, .97)) / 8; v = np.linspace(.01, .99, seg + 1); uv = np.stack([np.stack([np.repeat(u0[:, None], seg + 1, 1), np.repeat(v[None], k, 0)], -1), np.stack([np.repeat(u1[:, None], seg + 1, 1), np.repeat(v[None], k, 0)], -1)], 2).reshape(-1, 2)
    o = (np.arange(k)[:, None] * (seg + 1) + np.arange(seg)[None]).ravel() * 2; t_ = np.concatenate([np.stack([o, o + 1, o + 3], 1), np.stack([o, o + 3, o + 2], 1)]); shade = np.repeat(.55 + .45 * (1 - base), (seg + 1) * 2); return P, t_, uv, Nn, shade
def under(cap, keep=None, sink=.0035):
    """the dark mass beneath the cards: the hair's own height a little lower, run down to the skin at its edge"""
    u, v = np.meshgrid(np.linspace(-180, 180, 49), np.linspace(-36, 90, 22)); az, el = u.ravel(), v.ravel(); d = dirs(az, el); L_ = inside(az, el); ok = L_ > .5
    if keep is not None: ok &= keep(C + d * .1, az, el)
    h = np.maximum(cap(d) * .74 - sink * .5, .0006) * st(L_, 0, 9) + .0004; p = C + d * (skull(d) + h)[:, None]; i = (np.arange(21)[:, None] * 49 + np.arange(48)[None]).ravel(); t_ = np.concatenate([np.stack([i, i + 1, i + 50], 1), np.stack([i, i + 50, i + 49], 1)]); t_ = t_[ok[t_].all(1)]; return p, t_, np.stack([-1.5 - .5 * np.arctan2(p[:, 0], p[:, 1] - 1.66) / np.pi, np.full(len(p), .5)], 1), d, np.full(len(p), .4)                 # the first place tells which way a hair lies
def join(parts): P, T, U, N_, S_ = [], [], [], [], []; n = 0; [(P.append(p), T.append(t + n), U.append(u), N_.append(m), S_.append(s), n := n + len(p)) for p, t, u, m, s in parts]; return [np.concatenate(x) for x in (P, T, U, N_, S_)]
W0 = np.array([.012, 1.800, -.075]); bun = np.array([0, 1.772, -.125]); y_of = lambda p: p[..., 1]; vec = lambda *c: np.array(c, float)
def ahead(p): v = p - W0; v[:, 1] -= .035; return unit(unit(v) + [0, 0, .25])                           # from the whorl outwards, forward on top
def aside_(p): v = p - W0; v[:, 1] -= .030; return unit(unit(v) + [.75, 0, .15])
def upback(p): f = st(p[:, 2], -.02, .055)[:, None] * st(p[:, 1], 1.735, 1.765)[:, None]; return unit(f * vec(.06, .75, -.75) + (1 - f) * (vec(0, -.30, -.9) + np.stack([p[:, 0] * 2, 0 * p[:, 0], 0 * p[:, 0]], 1)))
def back(p): f = st(p[:, 1], 1.76, 1.66)[:, None]; return unit((1 - f) * vec(0, -.05, -1) + f * vec(0, -.85, -.55))
def gather(p): return unit(bun - p)
def out_(p): return unit(unit(p - C) * .2 + R.normal(size=p.shape))
def level(a, b): return lambda p, az, el: y_of(p) + .004 * np.sin(az * .2) > a
rim = lambda p, az, el: (inside(az, el) < 6) & (np.abs(az) < 52)
L_ = lambda top, side: (lambda p, az, el: side + (top - side) * st(p[:, 1], 1.715, 1.775))
def make(i):
    cap = height(i)
    if i in (1, 5): return None                                             # shaved: painted on the skin only
    if i == 0: return [under(cap, level(1.718, 0)), cards(i, 800, L_(.038, .020), .0095, ahead, cap, (0, .0010, .0020), 4, keep=level(1.712, 0)), cards(i, 130, L_(.019, .012), .008, ahead, cap, (.0003, .0010, .0008), 3, keep=rim, edge=-.5)]
    if i == 9: return [under(cap, level(1.718, 0)), cards(i, 760, L_(.044, .021), .0095, aside_, cap, (0, .0015, .0030), 5, keep=level(1.712, 0)), cards(i, 130, L_(.024, .012), .008, aside_, cap, (.0003, .0010, .0008), 4, keep=rim, edge=-.5)]
    if i == 4: return [under(cap, level(1.735, 0)), cards(i, 700, L_(.055, .023), .0110, upback, cap, (0, .0020, .0040), 6, keep=level(1.728, 0))]
    if i == 2: return [under(cap, level(1.738, 0), .005), cards(i, 560, L_(.020, .014), .012, out_, lambda d: cap(d) * .85, (0, .0010, .0020), 6, (6, 7), level(1.733, 0), .0032, edge=.7, mess=.4)]
    if i == 7: return [under(cap, level(1.712, 0), .005), cards(i, 640, L_(.026, .016), .013, out_, lambda d: cap(d) * .9, (0, .0015, .0030), 6, (4, 5, 6), level(1.706, 0), .0036, edge=.7, mess=.4)]
    if i == 3: return [under(cap, None, .006), cards(i, 760, L_(.022, .020), .013, out_, lambda d: cap(d) * .93, (0, .0010, .0025), 6, (6, 7), None, .0036, edge=.7, mess=.5)]
    if i == 6: return [under(cap), cards(i, 720, L_(.060, .050), .0105, gather, cap, (0, .0005, .0010), 6, mess=.05)]
    if i == 8: return [under(cap), cards(i, 760, L_(.062, .052), .0105, back, cap, (0, .0015, .0035), 6, mess=.08)]
hair = {}
for i in range(10):
    m = make(i)
    if m is None: continue
    P, T, U, N_, S_ = join(m); hair.update({f"hair{i}_p": man.down(P), f"hair{i}_t": T, f"hair{i}_uv": U[T], f"hair{i}_n": man.down(N_), f"hair{i}_c": np.stack([S_, S_, S_, np.ones(len(S_))], 1)}); print("hair", i, len(P), "points", len(T), "triangles", P.min(0).round(3), P.max(0).round(3))
old = dict(np.load(f"{OUT}/men.npz")) if os.path.exists(f"{OUT}/men.npz") else None
if old is None: sys.exit("run man.py first")
old.update(head_p=man.down(V), head_t=F, head_w=man.hw[src], head_c=colour, **hair); np.savez(f"{OUT}/men.npz", **old); print("saved", len(V), "points in the head")
