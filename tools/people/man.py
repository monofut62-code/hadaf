"""The men of the rooftop with a real anatomy: head, neck, arms, hands and legs of an MPFB (MakeHuman) body, put on the skeleton of the older players and into their kits.
  python tools/people/man.py h1.npz ours.npz game/Assets/Hadaf/Street/Player OUT     (body.py and ours.py write the first two; then export.py in Blender writes the FBX)
One keeper and one field player for all, and ten sheets as before: OUT/men.npz, OUT/Kit_n.png, OUT/Kit_n_normal.png, and OUT/Face_n.png, the ten painted heads wrapped round the new one.
The head is bent so that its features lie where they lie on the older heads (tools/faces/bake.py MODEL): faces, expressions and hair made for those fit it as they are."""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "faces")); import bake
M, O = np.load(sys.argv[1]), np.load(sys.argv[2]); PLAYER, OUT = sys.argv[3:5]; os.makedirs(OUT, exist_ok=True); load = lambda n: np.asarray(Image.open(f"{PLAYER}/{n}.png").convert("RGBA")).astype(float) / 255; sheet = load("Look_0")
P, W, names, Q = M["p"], M["W"].astype(float), list(M["names"]), M["f"]; body = W[:, names.index("body")] > 0; eyes = (W[:, names.index("helper-l-eye")] > 0) | (W[:, names.index("helper-r-eye")] > 0)
T = np.vstack([Q[:, :3], Q[Q[:, 3] >= 0][:, [0, 2, 3]]]); G = [str(g) for g in O["Body_g"]]; G += [g for g in ("Spine2", "Neck", "Head") if g not in G]; norm = lambda v: v / np.linalg.norm(v)
bones = [i for i, x in enumerate(names) if x.startswith("mixamorig:")]; W[:, bones] /= np.maximum(W[:, bones].sum(1), 1e-6)[:, None]       # MPFB leaves some points (the palm) with a sum far below one
up = lambda p: np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1); down = lambda v: np.stack([v[:, 0], -v[:, 2], v[:, 1]], 1)       # Blender <-> x across, y up, z forward

# ------------------------------------------------------------------ the head
V = up(P)
def depth(v, t, S=2500, org=(-.12, 1.80), size=(600, 700)):
    D = np.full(size[::-1], -9.0); X, Y, Z = (v[:, 0] - org[0]) * S, (org[1] - v[:, 1]) * S, v[:, 2]
    for f in t:
        a, b = X[f], Y[f]; x0, x1, y0, y1 = int(max(0, a.min())), int(min(size[0] - 1, a.max() + 1)), int(max(0, b.min())), int(min(size[1] - 1, b.max() + 1))
        if x1 < x0 or y1 < y0: continue
        x, y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); den = (b[1] - b[2]) * (a[0] - a[2]) + (a[2] - a[1]) * (b[0] - b[2])
        if abs(den) < 1e-9: continue
        p = ((b[1] - b[2]) * (x - a[2]) + (a[2] - a[1]) * (y - b[2])) / den; q = ((b[2] - b[0]) * (x - a[2]) + (a[0] - a[2]) * (y - b[2])) / den; z = p * Z[f[0]] + q * Z[f[1]] + (1 - p - q) * Z[f[2]]
        m = (p > -1e-6) & (q > -1e-6) & (p + q < 1 + 1e-6) & (z > D[y0:y1 + 1, x0:x1 + 1]); D[y0:y1 + 1, x0:x1 + 1][m] = z[m]
    return lambda x, y: D[np.clip(((org[1] - np.asarray(y)) * S).astype(int), 0, size[1] - 1), np.clip(((np.asarray(x) - org[0]) * S).astype(int), 0, size[0] - 1)]
part = (body | eyes) & (V[:, 1] > 1.40) & (np.abs(V[:, 0]) < .12); ht = T[part[T].all(1)]; front = depth(V, ht)
at = dict(pupil=(.0300, 1.6732), eyeOut=(.0455, 1.6710), eyeIn=(.0165, 1.6680), browIn=(.0120, 1.6865), browPk=(.0365, 1.6915), browOut=(.0530, 1.6850), alar=(.0190, 1.6310), mouthC=(.0275, 1.5995), jaw=(.0595, 1.5980, .0815), jawLow=(.0545, 1.5750, .0900), cheek=(.0711, 1.6420, .0850),
    skull=(.0737, 1.7040, .0500), earOut=(.0876, 1.6693, .0358), earTop=(.0823, 1.6799, .0479), earBot=(.0751, 1.6235, .0527), tip=(0, 1.6330, .1713), base=(0, 1.6220, .1612), mouth=(0, 1.5995, .1580), upLip=(0, 1.6075, .1646), loLip=(0, 1.5910, .1606), chin=(0, 1.5700, .1536), chinBot=(0, 1.5550, .1390), bridge=(0, 1.6732, .1512), brow=(0, 1.6895, .1550), fore=(0, 1.7220, .1500), top=(0, 1.7841, .0410), back=(0, 1.7000, -.0514), nape=(0, 1.5950, -.0185))
src, dst = [], []
for k, a in at.items():
    if len(a) == 2: a = (*a, float(front(a[0], a[1])))
    for s in ((0,) if a[0] == 0 else (-1, 1)): m = bake.MODEL[k]; src.append((s * a[0] if s else 0, a[1], a[2])); dst.append((s * m[0] if s else 0, m[1], m[2]))
for y, to in ((1.520, 1.540), (1.470, 1.490)):
    for a in range(0, 360, 45): x, z = .058 * np.cos(np.radians(a)), .030 + .058 * np.sin(np.radians(a)); src.append((x, y, z)); dst.append((x, to, z - .063))
bend, _ = bake.tps(np.array(src), np.array(dst), 1e-5)
# Away with what is inside the mouth and behind the eyes.
below = np.stack([V[:, 0], V[:, 2], -V[:, 1]], 1); under = depth(below, ht, org=(-.12, .24)); gap = front(V[:, 0], V[:, 1]) - V[:, 2]; gap2 = under(V[:, 0], V[:, 2]) - below[:, 2]
inside = body & (gap > .004) & (gap2 > .004) & (np.abs(V[:, 0]) < .036) & (V[:, 1] > 1.557) & (V[:, 1] < 1.648) & (V[:, 2] > .035) & ~((V[:, 1] > 1.618) & (V[:, 2] > .140)); mouth = inside & (V[:, 1] < 1.625); inside |= eyes & (V[:, 2] < .1290)
H = np.full(V.shape, 9.0); H[part] = bend(V[part]); t = np.clip((1.598 - H[:, 1]) / .036, 0, 1); t = t * t * (3 - 2 * t); far = np.hypot(H[:, 0] / .0555, (H[:, 2] + .026) / .0610); pull = np.where(far > 1, 1 / far, 1) * t + 1 - t; H[:, 0] *= pull; H[:, 2] = (H[:, 2] + .026) * pull - .026; ok = part & ~inside & (H[:, 1] > 1.562) & (np.abs(H[:, 0]) < .095); hf = T[ok[T].all(1)]
own = np.arange(len(V))                                                   # only the outside of the head and the two eyes: no throat, no loose bits
for _ in range(200):
    was = own.copy(); m = own[hf].min(1); [np.minimum.at(own, hf[:, j], m) for j in range(3)]
    if (was == own).all(): break
size = np.bincount(own[hf[:, 0]], minlength=len(V)); hf = hf[(own[hf[:, 0]] == size.argmax()) | eyes[hf[:, 0]]]
# The lips are closed by a skin between them, on which the shader paints the inside of the mouth when the jaw drops.
e = np.vstack([hf[:, [0, 1]], hf[:, [1, 2]], hf[:, [2, 0]]]); have = {(a, b) for a, b in e.tolist()}; edge = {a: b for a, b in have if (b, a) not in have}; near = np.zeros(len(V), bool); near[np.unique(T[mouth[T].any(1)])] = True; loops, left_ = [], dict(edge)
while left_:
    a, _ = next(iter(left_.items())); loop = []
    while a in left_: loop.append(a); a = left_.pop(a)
    if len(loop) > 5 and near[loop].mean() > .8: loops.append(loop)
print("mouth", [(len(l), H[l].mean(0).round(3).tolist()) for l in loops])
for l in loops:
    if len(l) > 20: H[l, 1] = 1.632 + (H[l, 1] - 1.632) * .15; H[l, 2] += .005                       # lips that meet
    x = H[l][:, 0]; a, b = int(x.argmin()), int(x.argmax()); go = lambda i, j: [l[(i + k) % len(l)] for k in range((j - i) % len(l) + 1)]; one, two = go(a, b), go(b, a)[::-1]; i = j = 0; new = []
    while i < len(one) - 1 or j < len(two) - 1:
        if j == len(two) - 1 or (i < len(one) - 1 and H[one[i + 1], 0] < H[two[j + 1], 0]): new.append((one[i], one[i + 1], two[j])); i += 1
        else: new.append((one[i], two[j + 1], two[j])); j += 1
    new = np.array([t for t in new if len(set(t)) == 3]); same = sum((a, b) in edge.items() for t in new for a, b in zip(t, np.roll(t, -1))); hf = np.vstack([hf, new if same < len(new) / 2 else new[:, ::-1]])
# The neck is cut above the shoulders and goes on as a tube, down inside the collar.
e = np.vstack([hf[:, [0, 1]], hf[:, [1, 2]], hf[:, [2, 0]]]); have = {(a, b) for a, b in e.tolist()}; edge = {a: b for a, b in have if (b, a) not in have and H[a, 1] < 1.600 and H[b, 1] < 1.600}; best = []
while edge:
    a = next(iter(edge)); loop = []
    while a in edge: loop.append(a); a = edge.pop(a)
    best = max(best, loop, key=len)
edge0 = H[best].copy()
for y, rx, rz, z, k_ in ((1.547, .0545, .0590, -.026, .15), (1.530, .0545, .0590, -.026, .4), (1.505, .0535, .0600, -.027, .8), (1.455, .0530, .0620, -.027, 1)):
    a = np.arctan2((H[best][:, 2] + .026) / rz, H[best][:, 0] / rx); new = np.arange(len(H), len(H) + len(best)); H = np.vstack([H, np.stack([np.cos(a) * rx * k_ + edge0[:, 0] * (1 - k_), y + (edge0[:, 1] - edge0[:, 1].mean()) * (1 - k_), (np.sin(a) * rz + z) * k_ + edge0[:, 2] * (1 - k_)], 1)]); n = len(best); hf = np.vstack([hf] + [[[best[(k + 1) % n], best[k], new[k]], [best[(k + 1) % n], new[k], new[(k + 1) % n]]] for k in range(n)]); best = list(new)
print("neck", len(best)); used = np.unique(hf); new = np.full(len(H), -1); new[used] = np.arange(len(used)); hv, hf = H[used], new[hf]
up_ = np.clip((hv[:, 1] - 1.520) / .060, 0, 1); up_ = up_ * up_ * (3 - 2 * up_); low = np.clip((1.500 - hv[:, 1]) / .045, 0, 1) * .6; hw = np.zeros((len(hv), len(G))); hw[:, G.index("Head")] = up_; hw[:, G.index("Neck")] = (1 - up_) * (1 - low); hw[:, G.index("Spine2")] = (1 - up_) * low
print("head", len(hv), "points", len(hf), "triangles", hv.min(0).round(3), hv.max(0).round(3))

# ------------------------------------------------------------------ the limbs, from his standing pose to arms held out
B = {}                                                                     # MPFB's joints (h1.blend), left side
B = dict(Arm=((.201, -.018, 1.427), (.372, -.017, 1.230)), ForeArm=((.372, -.017, 1.230), (.510, -.214, 1.098)), Hand=((.510, -.214, 1.098), (.559, -.302, 1.043)), UpLeg=((.111, .007, .957), (.152, -.028, .520)), Leg=((.152, -.028, .520), (.203, -.014, .074)))
A = dict(Arm=((.178, .012, 1.432), (.450, .012, 1.432)), ForeArm=((.450, .012, 1.432), (.702, .012, 1.432)), Hand=((.702, .012, 1.432), (.802, .012, 1.432)), UpLeg=((.096, .01, .925), (.108, 0, .5)), Leg=((.108, 0, .5), (.114, .02, .085)))
def frame(a, s): a = norm(np.array(a, float)); s = np.array(s, float); s = norm(s - a * (a @ s)); return np.stack([a, s, np.cross(a, s)], 1)
d = {k: (np.array(b) - np.array(a)) for k, (a, b) in B.items()}; bendaxis = np.cross(d["Arm"], d["ForeArm"]); knuckles = np.array([.541, -.322, 1.056]) - np.array([.569, -.262, 1.023]); fwd = (0, -1, 0)
def move(k, p, s, s2, size, along=None):
    (h, t), (H2, T2) = [np.array(x) for x in B[k]], [np.array(x) for x in A[k]]; F, F2 = frame(t - h, s), frame(T2 - H2, s2); L, L2 = np.linalg.norm(t - h), np.linalg.norm(T2 - H2); q = (p - h) @ F; f = q[:, 0] / L; q = q * [along or L2 / L, size, size]; return q, F2, H2, np.clip(f, 0, 1)
def put(q, F2, H2, twist=None):
    if twist is not None: c, s = np.cos(twist), np.sin(twist); q = np.stack([q[:, 0], q[:, 1] * c - q[:, 2] * s, q[:, 1] * s + q[:, 2] * c], 1)
    return q @ F2.T + H2
def angle(k, a, a2, b, b2):                                                # by how much the end of a bone turns about it more than its beginning
    (h, t), (H2, T2) = [np.array(x) for x in B[k]], [np.array(x) for x in A[k]]; F, F2 = frame(t - h, a), frame(T2 - H2, a2); u = np.array(b, float) @ F; v = np.array(b2, float) @ F2; x = np.arctan2(v[2], v[1]) - np.arctan2(u[2], u[1]); return (x + np.pi) % (2 * np.pi) - np.pi
left = P[:, 0] > 0; half = P.copy(); half[~left, 0] *= -1; w = {}
for k in B: w[k] = np.where(left, W[:, names.index("mixamorig:Left" + k)], W[:, names.index("mixamorig:Right" + k)])
for f in ("Index", "Middle", "Pinky", "Ring", "Thumb"):
    for j in "123": w["Hand"] = w["Hand"] + np.where(left, W[:, names.index(f"mixamorig:LeftHand{f}{j}")], W[:, names.index(f"mixamorig:RightHand{f}{j}")])
turn = angle("ForeArm", bendaxis, (0, 0, -1), knuckles, fwd); print("forearm turns", round(np.degrees(turn)))
to = {}; q, F2, H2, f = move("Arm", half, bendaxis, (0, 0, -1), 1.03); to["Arm"] = put(q, F2, H2); q, F2, H2, f = move("ForeArm", half, bendaxis, (0, 0, -1), 1.03); to["ForeArm"] = put(q, F2, H2, turn * f)
q, F2, H2, f = move("Hand", half, knuckles, fwd, 1.04, 1.04); to["Hand"] = put(q, F2, H2)
for k in ("UpLeg", "Leg"): q, F2, H2, f = move(k, half, fwd, fwd, 1.0); to[k] = put(q, F2, H2)
def limb(ks, keep):
    s = sum(w[k] for k in ks); p = sum(w[k][:, None] * to[k] for k in ks) / np.maximum(s, 1e-6)[:, None]; m = body & (s > .5) & keep(p); fs = T[m[T].all(1)]; return p, m, fs, s
arm, am, af, asum = limb(("Arm", "ForeArm", "Hand"), lambda p: p[:, 0] > .335); leg, lm, lf, lsum = limb(("UpLeg", "Leg"), lambda p: (p[:, 2] > .098) & (p[:, 2] < .860))
half2 = np.where((lm & ~am)[:, None], leg, arm); lt = np.vstack([af, lf])
m = am & (half2[:, 0] > .782) & (half2[:, 1] > -.062); s_ = half2[m][:, 0] - .782; k_ = 9.5; th = np.minimum(s_, .10) * k_; h_ = half2[m][:, 2] - 1.424; half2[m, 0] = .782 + np.sin(th) * (1 / k_ + h_) ; half2[m, 2] = 1.424 - 1 / k_ + np.cos(th) * (1 / k_ + h_)        # fingers half closed, as a hand hangs
isarm = np.r_[np.ones(len(af), bool), np.zeros(len(lf), bool)]
nrm = np.zeros_like(P); fn = np.cross(half2[lt[:, 1]] - half2[lt[:, 0]], half2[lt[:, 2]] - half2[lt[:, 0]]); sgn = np.where(left[lt[:, 0]], 1, -1)[:, None]
for j in range(3): np.add.at(nrm, lt[:, j], fn * sgn)
nrm /= np.linalg.norm(nrm, axis=1)[:, None] + 1e-12
st = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
tuck = lm & ~am; half2[tuck] -= nrm[tuck] * (.022 * st(half2[tuck][:, 2], .600, .655))[:, None]       # no thigh through the shorts; it goes up to the hip, or a lifted knee opens a hole
# Over the skin: the sleeve, the glove, the sock (its top is a step).
x, z = half2[:, 0], half2[:, 2]; shin = np.where(z < .455, .0035 + .0016 * (z > .430), 0); sleeve = .0060 * (1 - st(x, .665, .690)) + .0025 + .0020 * st(x, .705, .725)
def dressed(keeper): f = half2 + nrm * np.where(am, sleeve if keeper else 0, shin)[:, None]; f[:, 0] *= np.where(left, 1, -1); return f
lu = np.unique(lt); ln = np.full(len(P), -1); ln[lu] = np.arange(len(lu))
lw = np.zeros((len(P), len(G)))
for k in B:
    for s, side in ((left, "Left"), (~left, "Right")): lw[s, G.index(side + k)] += w[k][s]
lw /= np.maximum(lw.sum(1), 1e-6)[:, None]

# ------------------------------------------------------------------ what stays of the kit: shirt, shorts and boots
bp, bt, buv = O["Body_p"], O["Body_t"], O["Body_uv"]; c = buv.mean(1); N = sheet.shape[0]; px = sheet[np.clip(((1 - c[:, 1]) * N).astype(int), 0, N - 1), np.clip((c[:, 0] * N).astype(int), 0, N - 1)]; skin = (px[:, 3] > .37) & (px[:, 3] < .41)
q = bp[bt]; gone = (np.abs(q[:, :, 0]).min(1) > .384) | (q[:, :, 2].max(1) < .612) & (q[:, :, 2].min(1) > .140) & (np.abs(q[:, :, 0]).max(1) < .3) | skin & (q[:, :, 2].max(1) < .72); kt, kuv = bt[~gone], buv[~gone]
bp = bp.copy(); m = np.zeros(len(bp), bool); m[np.unique(kt)] = True; m &= (bp[:, 2] > .142) & (bp[:, 2] < .40) & (np.abs(bp[:, 0]) < .3)             # the top of the boot
for s in (-1, 1): k = m & (bp[:, 0] * s > 0); c = np.array([.1135 * s, .017]); bp[k, :2] = c + (bp[k, :2] - c) * .95
bp[m, 2] = .146

# ------------------------------------------------------------------ his own part of the sheet: the top third, where the older body has its head
R = dict(arm=((.010, .685), (.170, .985)), hand=((.180, .685), (.350, .985)), leg=((.362, .685), (.592, .985)))       # the hair stays where it is, right of this
def place(r, u, v): (a, b), (c, d) = R[r]; return np.stack([a + (c - a) * u, b + (d - b) * v], -1)
fv = half2[lt]; mid = fv.mean(1); hand = isarm & (mid[:, 0] > .700); luv = np.zeros((len(lt), 3, 2)); right = ~left[lt[:, 0]]
def around(p, c0, c1): a = np.arctan2(p[..., c1[0]] - c1[1], p[..., c0[0]] - c0[1]) / (2 * np.pi); a = np.where(a - a[:, :1] > .5, a - 1, np.where(a - a[:, :1] < -.5, a + 1, a)); return a
a = around(fv, (1, .012), (2, 1.432)); m = isarm & ~hand; luv[m] = place("arm", (np.clip(a, -.56, .56) / 1.12 + .5)[m], ((fv[..., 0] - .33) / .38)[m])
top = np.cross(fv[:, 1] - fv[:, 0], fv[:, 2] - fv[:, 0])[:, 2] * np.where(right, -1, 1) > 0; u = np.clip((fv[..., 1] + .13) / .26, 0, 1); luv[hand] = place("hand", np.where(top[:, None], u * .49, .51 + u * .49)[hand], ((fv[..., 0] - .695) / .235)[hand])
a = around(fv, (0, .110), (1, .004)); luv[~isarm] = place("leg", (np.clip(a, -.56, .56) / 1.12 + .5)[~isarm], (np.minimum(fv[..., 2] - .09, .60) / .61)[~isarm])
N = sheet.shape[0]; seen = np.zeros((N, N), bool); spots = []                # every point of the sheet that a limb covers: where, which triangle, where in it
for k in np.nonzero(~right)[0]:
    X, Y = luv[k, :, 0] * N - .5, (1 - luv[k, :, 1]) * N - .5; x0, x1, y0, y1 = int(X.min()) - 2, int(X.max()) + 3, int(Y.min()) - 2, int(Y.max()) + 3; gx, gy = np.meshgrid(np.arange(max(0, x0), min(N - 1, x1)), np.arange(max(0, y0), min(N - 1, y1))); den = (Y[1] - Y[2]) * (X[0] - X[2]) + (X[2] - X[1]) * (Y[0] - Y[2])
    if abs(den) < 1e-9 or gx.size == 0: continue
    p = ((Y[1] - Y[2]) * (gx - X[2]) + (X[2] - X[1]) * (gy - Y[2])) / den; q = ((Y[2] - Y[0]) * (gx - X[2]) + (X[0] - X[2]) * (gy - Y[2])) / den; b = np.stack([p, q, 1 - p - q], -1); e = -1.5 / max(1, np.sqrt(abs(den))) - .02; core = b.min(-1) > -1e-6; m = (b.min(-1) > e) & (core | ~seen[gy, gx])
    if m.any(): spots.append(np.c_[gy[m], gx[m], np.full(m.sum(), k), b[m]]); seen[gy[core], gx[core]] = True
spots = np.vstack(spots); gy, gx, tri = spots[:, :3].astype(int).T; at = (spots[:, 3:, None] * fv[tri]).sum(1); n = (spots[:, 3:, None] * nrm[lt[tri]]).sum(1); n /= np.linalg.norm(n, axis=1)[:, None] + 1e-9; X3, Y3, Z3 = at.T; onarm = isarm[tri]; skin4 = [(.78, .57, .43), (.55, .36, .25), (.78, .57, .43), (.38, .24, .17), (.69, .48, .35), (.69, .48, .35), (.78, .57, .43), (.55, .36, .25), (.86, .66, .53), (.69, .48, .35)]
def paint(i):
    img = load(f"Look_{i}"); c = O["Body_uv"].mean(1); q = O["Body_p"][O["Body_t"]].mean(1); tex = img[np.clip(((1 - c[:, 1]) * N).astype(int), 0, N - 1), np.clip((c[:, 0] * N).astype(int), 0, N - 1), :3]; mid = lambda m: np.median(tex[m], 0); ax = np.abs(q[:, 0])
    sleeve, sock, lining = mid((ax > .5) & (ax < .6)), mid((q[:, 2] > .22) & (q[:, 2] < .34) & (ax < .3)), mid((q[:, 2] > .70) & (q[:, 2] < .80) & (ax < .3)) * .85; trim = np.array([.075, .072, .11]) if i < 5 else np.array([.92, .91, .88]); keeper = i % 5 == 0; bare = np.array(skin4[i]); col = np.zeros((len(at), 4)); a = onarm; wave = np.sin(X3 * 95 + 3 * np.sin(Z3 * 40) + Y3 * 60)
    if keeper:
        col[a, :3] = sleeve * (.95 + .05 * wave * (1 - st(X3, .52, .66)))[a, None]; col[a, 3] = .26; col[a & (X3 > .665)] = [*trim, .30]; g = a & (X3 > .712); back = n[:, 2] > -.05; col[g] = np.where(back[g][:, None], [1.0, .45, .06, .34], [.93, .92, .88, .30]); col[g & back & (np.abs(np.sin((Y3 - .01) * 145)) < .10) & (X3 < .80), :3] *= .72
    else:                                                                    # bare arms: the elbow and the knuckles a little redder, the palm paler
        bend_ = np.exp(-((X3 - .450) / .030) ** 2) * np.clip(-n[:, 2], 0, 1) + .8 * np.exp(-((X3 - .795) / .016) ** 2) * np.clip(n[:, 2], 0, 1); palm = st(X3, .715, .735) * np.clip(-n[:, 2] * 1.5, 0, 1); col[a, :3] = (bare * (1 - np.outer(.12 * bend_, [.4, 1, 1.1])) * (1 + np.outer(palm, [.10, .14, .16]) * (1.6 - bare[0])))[a]; col[a, 3] = .39
    l = ~a; rib = .94 + .06 * np.sign(np.sin(np.arctan2(Y3 - .004, X3 - .110) * 46)); col[l, :3] = sock * rib[l, None]; col[l, 3] = .24; col[l & (((Z3 > .395) & (Z3 < .408)) | ((Z3 > .372) & (Z3 < .385)))] = [*trim, .24]
    nude = l & (Z3 > .455); knee = np.exp(-((Z3 - .515) / .035) ** 2) * np.clip(-n[:, 1], 0, 1); col[nude, :3] = (bare * (1 - np.outer(.10 * knee, [.4, 1, 1.1])) * (1 - .10 * st(Z3, .60, .66))[:, None])[nude]; col[nude, 3] = .39; col[l & (Z3 > .640)] = [*lining, .26]                      # above the hem: the lining of the shorts
    top = int(N * .333); img[:top, :int(N * .600)] = [*(sock if i else sleeve), .3]; img[gy, gx] = col; Image.fromarray((np.clip(img, 0, 1) * 255 + .5).astype("uint8"), "RGBA").save(f"{OUT}/Kit_{i}.png")
    nm = np.asarray(Image.open(f"{PLAYER}/Normal_{i}.png").convert("RGB")).copy(); nm[:int(len(nm) * .333), :int(len(nm) * .600)] = [128, 128, 255]; Image.fromarray(nm).save(f"{OUT}/Kit_{i}_normal.png")

# ------------------------------------------------------------------ the ten painted heads, wrapped round the new one as a face from pictures is
def face(i):
    W_, H_ = 1024, 512; hp, ht_ = O[f"Head_{i}_p"], O[f"Head_{i}_t"]; v = up(hp); az = np.arctan2(v[:, 0], v[:, 2] + .02); el = np.degrees(np.arctan2(v[:, 1] - 1.690, np.hypot(v[:, 0], v[:, 2] + .02))); far = np.linalg.norm(v - [0, 1.690, -.02], axis=1); look = load(f"Look_{i}"); out = np.zeros((H_, W_, 4)); D = np.full((H_, W_), -1.0)
    U, V_ = (az / (2 * np.pi) + .5) * W_, (90 - el) / 165 * H_
    for t, (tv, uv) in enumerate(zip(ht_, HUV[i])):
        a, b = U[tv].copy(), V_[tv]
        if a.max() - a.min() > W_ / 2: a[a < W_ / 2] += W_
        x0, x1, y0, y1 = int(a.min()), int(a.max()) + 2, max(0, int(b.min())), min(H_, int(b.max()) + 2)
        if y1 <= y0: continue
        x, y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1)); den = (b[1] - b[2]) * (a[0] - a[2]) + (a[2] - a[1]) * (b[0] - b[2])
        if abs(den) < 1e-9: continue
        p = ((b[1] - b[2]) * (x - a[2]) + (a[2] - a[1]) * (y - b[2])) / den; q = ((b[2] - b[0]) * (x - a[2]) + (a[0] - a[2]) * (y - b[2])) / den; w3 = np.stack([p, q, 1 - p - q], -1); d = w3 @ far[tv]; xx = x % W_; m = (w3.min(-1) > -.02) & (d > D[y, xx])
        if m.any(): D[y[m], xx[m]] = d[m]; c = w3[m] @ uv; out[y[m], xx[m]] = look[np.clip(((1 - c[:, 1]) * N).astype(int), 0, N - 1), np.clip((c[:, 0] * N).astype(int), 0, N - 1)]
    from scipy.ndimage import distance_transform_edt as edt
    j = edt(D < 0, return_distances=False, return_indices=True); out = out[j[0], j[1]]
    # The older heads had their hollows painted on: round the eyes and beside the nose the new one has them in its shape.
    from scipy.ndimage import binary_dilation, gaussian_filter
    y, x = np.mgrid[:H_, :W_]; lum = out[:, :, :3] @ [.3, .59, .11]; skin = np.median(lum[300:318, 440:470]); r = lum / skin; drawn = binary_dilation((r < .58) | (r > 1.25) | (out[:, :, 3] > .6), iterations=3); nose = (np.abs(x - 512) < 17) & (y > 312); zone = gaussian_filter(((y > 240) & (y < 330) & (np.abs(x - 512) < 95) & ~nose & ~drawn).astype(float), 1.0)[:, :, None]; soft = gaussian_filter(np.where(drawn, skin, lum), 1.5)[:, :, None]
    out[:, :, :3] = out[:, :, :3] * (1 - zone) + out[:, :, :3] * np.clip(skin / soft, 1, 1.9) * zone; Image.fromarray((out * 255 + .5).astype("uint8"), "RGBA").save(f"{OUT}/Face_{i}.png")
HUV = [O[f"Head_{i}_uv"] if f"Head_{i}_uv" in O else None for i in range(10)]
if __name__ == "__main__":
    from concurrent.futures import ThreadPoolExecutor
    with ThreadPoolExecutor(3) as pool: list(pool.map(paint, range(10))); list(pool.map(lambda i: face(i) if HUV[i] is not None else None, range(10)))
    np.savez(f"{OUT}/men.npz", head_p=down(hv), head_t=hf, head_w=hw, keeper_p=dressed(True)[lu], field_p=dressed(False)[lu], limb_t=ln[lt], limb_uv=luv, limb_w=lw[lu], kit_p=bp, kit_t=kt, kit_uv=kuv, kit_w=np.pad(O["Body_W"], ((0, 0), (0, len(G) - O["Body_W"].shape[1]))), groups=np.array(G)); print("limbs", len(lu), "points", len(lt), "triangles; kit", len(kt), "triangles")
