"""Colours of the rooftop players, worked out point by point from where on the body each texel lies. Returns sRGB 0..1 and smoothness."""
import numpy as np
import street_sdf as S

INK, WHITE = (0.07, 0.07, 0.09), (0.94, 0.93, 0.90)
KITS = {
    "us": dict(shirt=(1.0, 0.76, 0.07), dark=(0.93, 0.62, 0.03), trim=INK, shorts=(0.09, 0.09, 0.115), socks=(1.0, 0.76, 0.07), number=INK, look="slash"),
    "us1": dict(shirt=(0.13, 0.62, 0.34), dark=(0.08, 0.47, 0.25), trim=INK, shorts=(0.09, 0.09, 0.115), socks=(0.13, 0.62, 0.34), number=WHITE, look="hoops", long=True),
    "them": dict(shirt=(0.80, 0.10, 0.15), dark=(0.60, 0.05, 0.10), trim=WHITE, shorts=(0.92, 0.91, 0.88), socks=(0.80, 0.10, 0.15), number=WHITE, look="stripes"),
    "them1": dict(shirt=(0.46, 0.30, 0.78), dark=(0.34, 0.20, 0.62), trim=WHITE, shorts=(0.12, 0.10, 0.20), socks=(0.46, 0.30, 0.78), number=WHITE, look="hoops", long=True),
}
SKINS = [(0.86, 0.66, 0.53), (0.78, 0.57, 0.43), (0.69, 0.48, 0.35), (0.55, 0.36, 0.25), (0.38, 0.24, 0.17)]
BLACK, BROWN, DARK, FAIR = (0.055, 0.045, 0.045), (0.20, 0.125, 0.08), (0.11, 0.075, 0.055), (0.47, 0.33, 0.18)


def man(kit, number, skin, hair, colour, boots, beard=0.0, eyes=(0.27, 0.16, 0.09), band=None, sleeve=None, **face):
    return dict(kit=KITS[kit], number=number, skin=np.array(SKINS[skin]), hair=hair, colour=np.array(colour), boots=np.array(boots), beard=beard, eyes=np.array(eyes), band=band, sleeve=sleeve, face=face)


# in the order of the simulation: keeper, then four men, for each side
MEN = [
    man("us1", 1, 1, "crop", DARK, (0.95, 0.95, 0.93), beard=0.75, jaw=1.06, brow=1.15),
    man("us", 4, 3, "buzz", BLACK, (0.10, 0.75, 0.80), beard=0.35, jaw=1.08, nose=1.12, lips=1.2),
    man("us", 7, 1, "curly", DARK, (0.95, 0.28, 0.12), beard=0.0, cheek=1.05, chin=0.95),
    man("us", 11, 4, "afro", BLACK, (0.96, 0.96, 0.94), beard=0.0, nose=1.18, lips=1.35),
    man("us", 10, 2, "quiff", BLACK, (0.98, 0.20, 0.45), beard=0.55, jaw=0.97, eyes=(0.30, 0.22, 0.10)),
    man("them1", 1, 2, "buzz", BLACK, (0.92, 0.80, 0.15), beard=0.9, jaw=1.10, brow=1.2),
    man("them", 4, 1, "bun", BROWN, (0.12, 0.12, 0.14), beard=0.8, jaw=1.02),
    man("them", 7, 3, "curly", BLACK, (0.96, 0.96, 0.94), beard=0.25, nose=1.1, lips=1.2),
    man("them", 11, 0, "band", FAIR, (0.15, 0.40, 0.95), beard=0.15, eyes=(0.24, 0.40, 0.36), band=(0.94, 0.93, 0.90), jaw=0.95),
    man("them", 10, 2, "crop", BLACK, (0.99, 0.62, 0.08), beard=0.0, cheek=1.08, chin=1.1),
]

FONT = {  # strokes on a 0..1 box
    "0": [[0, 0, 1, 0, 1, 1, 0, 1, 0, 0]], "1": [[.6, 0, .6, 1], [.25, .75, .6, 1]], "2": [[0, 1, 1, 1, 1, .5, 0, .5, 0, 0, 1, 0]], "3": [[0, 1, 1, 1, 1, 0, 0, 0], [.2, .5, 1, .5]],
    "4": [[0, 1, 0, .42, 1, .42], [.78, 1, .78, 0]], "5": [[1, 1, 0, 1, 0, .52, 1, .52, 1, 0, 0, 0]], "6": [[1, 1, 0, 1, 0, 0, 1, 0, 1, .52, 0, .52]], "7": [[0, 1, 1, 1, .4, 0]],
    "8": [[0, 0, 1, 0, 1, 1, 0, 1, 0, 0], [0, .52, 1, .52]], "9": [[0, 0, 1, 0, 1, 1, 0, 1, 0, .48, 1, .48]]}


def cover(d, soft=0.0008):
    """1 inside (d < 0), 0 outside, a texel or so of blend."""
    return np.clip(0.5 - d / (2 * soft), 0, 1)


def text(x, y, s, cx, cy, w, h, gap, half):
    """Distance to the digits of `s`, centred at (cx, cy); x grows to the reader's right."""
    out = np.full(x.shape, 9.0)
    n = len(s); left = cx - (n * w + (n - 1) * gap) / 2
    for i, ch in enumerate(s):
        u, v = x - (left + i * (w + gap)) - half, y - (cy - h / 2) - half
        for line in FONT[ch]:
            pts = np.array(line, float).reshape(-1, 2) * [w - 2 * half, h - 2 * half]
            for a, b in zip(pts[:-1], pts[1:]):
                ab = b - a; t = np.clip(((u - a[0]) * ab[0] + (v - a[1]) * ab[1]) / max(ab @ ab, 1e-9), 0, 1)
                out = np.minimum(out, np.hypot(u - a[0] - t * ab[0], v - a[1] - t * ab[1]) - half)
    return out


def grit(p, size):
    """One random number for every cell of `size` metres: stubble, cropped hair."""
    i = np.floor(p.astype(np.float64) / size)
    h = np.sin(i @ np.array([127.1, 311.7, 74.7])) * 43758.5453
    return h - np.floor(h)


FADED = {"crop": 0.45, "curly": 0.50, "quiff": 0.55, "buzz": 1.0}               # how much skin shows through the short sides


def mix(c, k, a):
    return c * (1 - a[:, None]) + np.asarray(k) * a[:, None]


def skin(p, n, m):
    c = np.tile(m["skin"], (len(p), 1))
    c = c * (1 + 0.035 * S.noise(p.astype(np.float32), 60, 11) + 0.02 * S.noise(p.astype(np.float32), 190, 12))[:, None]
    return c


def body(D, m):
    p, n, ids, k = D["p"], D["n"], D["id"], m["kit"]
    x, y, z = p.T; ax = np.abs(x)
    q = p.copy(); q[:, 0] = ax
    t = (q - S.SHO) @ S.D
    c = skin(p, n, m); s = np.full(len(p), 0.38)
    # knees, elbows and knuckles a little redder
    red = np.exp(-(np.linalg.norm(q - (S.J["LeftLeg"] + [0, -0.045, 0]), axis=1) / 0.035) ** 2) + np.exp(-(np.linalg.norm(q - (S.ELB + [0, 0.035, 0]), axis=1) / 0.03) ** 2) + 0.6 * np.exp(-(np.linalg.norm(q - (S.WRI + S.D * 0.085), axis=1) / 0.03) ** 2)
    c = c * (1 - np.clip(red, 0, 1)[:, None] * np.array([0.03, 0.14, 0.14]))
    # keepers: long sleeves and gloves
    if k.get("long"):
        tw = (q - S.WRI) @ S.D; arm = (ids == S.SKIN) & (z > 0.80) | (ids == S.SKIN) & (ax > 0.22)
        c = np.where((arm & (tw < 0.012))[:, None], k["shirt"], c); s = np.where(arm & (tw < 0.012), 0.22, s)
        c = np.where((arm & (tw > -0.012) & (tw < 0.012))[:, None], k["trim"], c)
        pal = np.cross(S.D, [0, -1, 0]); pal *= -1 if pal[0] > 0 else 1
        nn = n.copy(); nn[:, 0] *= np.sign(x + 1e-9)
        g = np.where((nn @ pal > 0.1)[:, None], (0.90, 0.90, 0.88), (0.98, 0.45, 0.10)); strap = (tw > 0.012) & (tw < 0.034)
        c = np.where((arm & (tw >= 0.012))[:, None], g, c); c = np.where((arm & strap)[:, None], (0.10, 0.10, 0.12), c); s = np.where(arm & (tw >= 0.012), 0.30, s)
    # ---- shirt
    f = p.astype(np.float32); sh = ids == S.SHIRT; col = np.tile(np.array(k["shirt"]), (len(p), 1)); sleeve = (t > 0.045) & (ax > 0.19)
    if k["look"] == "stripes":
        a = cover(np.abs((x + 0.045) % 0.09 - 0.045) - 0.0225) * ~sleeve; col = mix(col, k["dark"], a)
    elif k["look"] == "hoops":
        a = cover(np.abs((z + 0.02) % 0.10 - 0.05) - 0.020) * (~sleeve) * cover(1.02 - z); col = mix(col, k["dark"], a * 0.9)
    else:                                                         # a slash of ink from the hip to the ribs, broken like paint
        u = x * 0.82 + (z - 1.06) * 0.57; w = S.noise(f, 42, 21) * 0.012
        a = cover(np.abs(u) - 0.030 + w, 0.0015) * ~sleeve; b = cover(np.abs(u - 0.052) - 0.007 + w * 0.6, 0.0015) * ~sleeve
        col = mix(col, k["trim"], np.clip(a + b, 0, 1) * (y < 0.014)); col = mix(col, k["dark"], np.clip(a + b, 0, 1) * (y >= 0.014))
    neck = np.sqrt(x ** 2 + (y - 0.020 + (z - 1.49) * 0.35) ** 2)
    col = mix(col, k["trim"], cover(neck - 0.0885) * (z > np.where(y > 0.03, 1.478, 1.42))); col = mix(col, k["trim"], cover(0.198 - t) * sleeve)                 # collar, cuffs
    side = cover(np.abs(y - 0.012) - 0.013) * cover(z - 1.24) * (~sleeve) * cover(0.12 - ax); col = mix(col, k["trim"], side)            # side panel
    inside = (n @ np.array([0, 0, -1.0]) > 0.6) & (z < 0.90) | (n[:, 2] > 0.2) & (z < 0.86); col[inside] *= 0.55
    back, front = (y > 0.014) & ~sleeve, (y <= 0.014) & ~sleeve
    num = str(m["number"])
    # facing -Y: from the front the reader's right is +X; from behind it is -X
    dback = text(-x, z, num, 0, 1.235, 0.108, 0.205, 0.022, 0.0165); dfront = text(x, z, num, -0.072, 1.330, 0.034, 0.060, 0.008, 0.0050)
    col = mix(col, k["dark"] if k["number"] is WHITE else k["shirt"], cover(dback - 0.006) * back); col = mix(col, k["number"], cover(dback) * back)
    if k["look"] != "slash":
        col = mix(col, k["number"], cover(dfront) * front)
    # the neighbourhood's badge: a star in a ring, over the heart
    bx, bz = x - 0.074, z - 1.335; r = np.hypot(bx, bz); a5 = np.arctan2(bx, bz); st = r * np.cos((a5 + np.pi / 5) % (2 * np.pi / 5) - np.pi / 5)
    col = mix(col, k["trim"], cover(r - 0.026) * front); col = mix(col, k["shirt"], cover(r - 0.0225) * front); star = r - 0.0165 * (0.42 + 0.58 * np.abs(np.cos(a5 * 2.5)) ** 2.2); col = mix(col, k["trim"], cover(star) * front)
    weave = 1 + 0.030 * S.noise(f, 30, 31); col = col * weave[:, None]
    c = np.where(sh[:, None], col, c); s = np.where(sh, 0.24, s)
    # ---- shorts
    so = ids == S.SHORTS; col = np.tile(np.array(k["shorts"]), (len(p), 1)); light = sum(k["shorts"]) > 1.5; line = k["shirt"]
    col = mix(col, line, cover(np.abs(y - 0.006) - 0.011) * cover(0.13 - ax)); hem = np.array([0.094, 0.012, 0.90]); kx = np.array([0.116, 0.004, 0.555]); u = (kx - hem) / np.linalg.norm(kx - hem); th = (q - hem) @ u
    col = mix(col, line, cover(0.282 - th)); d2 = text(x, z, num, -0.112, 0.735, 0.026, 0.046, 0.006, 0.0040); col = mix(col, INK if light else k["shirt"], cover(d2) * (y < 0))
    col[(n[:, 2] < -0.6) & (z < 0.68)] *= 0.45
    c = np.where(so[:, None], col, c); s = np.where(so, 0.28, s)
    # ---- socks
    sk = ids == S.SOCK; col = np.tile(np.array(k["socks"]), (len(p), 1)); col = mix(col, k["trim"], cover(np.abs(z - 0.425) - 0.007)); col = mix(col, k["trim"], cover(np.abs(z - 0.402) - 0.007))
    col = col * (1 - 0.05 * (np.sin(np.arctan2(y, ax - 0.11) * 34) > 0.3) * (z < 0.39))[:, None]
    c = np.where(sk[:, None], col, c); s = np.where(sk, 0.15, s)
    # ---- boots
    bt = ids == S.BOOT; col = np.tile(m["boots"], (len(p), 1)); dark = m["boots"].sum() < 0.9; mark = np.array(WHITE if dark or m["boots"].sum() < 2.4 else INK)
    lace = (y > -0.11) & (y < 0.0) & (np.abs(ax - 0.121) < 0.018) & (z > 0.055) & (n[:, 2] > 0.35); col = mix(col, mark, lace * (np.abs((y + 0.10) % 0.016 - 0.008) < 0.0035) * 1.0)
    for off in (0.0, 0.020):
        col = mix(col, mark, cover(np.abs((y + 0.030 + off) + (z - 0.05) * 0.8) - 0.0045) * (np.abs(n[:, 0]) > 0.6) * cover(np.abs(z - 0.056) - 0.022))
    col = mix(col, np.array(m["boots"]) * 0.55, cover(0.122 - z)); c = np.where(bt[:, None], col, c); s = np.where(bt, 0.62, s)
    sl = ids == S.SOLE; c = np.where(sl[:, None], np.where((z < 0.010)[:, None], (0.62, 0.42, 0.24), (0.93, 0.92, 0.89)), c); s = np.where(sl, 0.35, s)
    return c, s


def head(D, m):
    p, n, ids = D["p"], D["n"], D["id"]
    x, y, z = p.T; ax = np.abs(x); f = p.astype(np.float32); mir = f.copy(); mir[:, 0] = np.abs(mir[:, 0])
    c = skin(p, n, m); s = np.full(len(p), 0.40)
    blob = lambda cx, cy, cz, r: np.exp(-((ax - cx) ** 2 + (y - cy) ** 2 + (z - cz) ** 2) / r ** 2)
    c = c * (1 - (0.55 * blob(0.046, -0.07, 1.665, 0.020) + 0.7 * blob(0.0, -0.105, 1.667, 0.012) + 0.5 * blob(0.084, 0.012, 1.70, 0.016))[:, None] * np.array([0.02, 0.17, 0.16]))
    c = c * (1 - 0.30 * blob(0.032, -0.088, 1.688, 0.012) - 0.25 * blob(0.020, -0.090, 1.700, 0.008))[:, None]                       # under the eyes, inner corners
    # lips
    lip = ((ax / 0.0245) ** 2 + ((z - 1.6345) / np.where(z > 1.635, 0.0078, 0.0090)) ** 2); a = np.clip((1.05 - lip) / 0.35, 0, 1) * (y < -0.074)
    c = mix(c, m["skin"] * np.array([0.86, 0.60, 0.58]), a * 0.85); c = mix(c, m["skin"] * 0.30, cover(np.abs(z - 1.6350) - 0.0009, 0.0007) * (ax < 0.0235) * (y < -0.074)); s = np.where(a > 0.5, 0.52, s)
    # stubble and beard: along the jaw, up to the ear, over the lip
    e = np.minimum.reduce([(1.646 + 0.75 * np.clip(ax - 0.038, 0, 1) - z) / 0.016, (z - 1.583 - 0.55 * np.clip(y + 0.065, 0, 0.07)) / 0.014, (0.020 - y) / 0.010]); lipoff = np.clip((lip - 1.25) / 0.6, 0, 1)
    must = np.clip((0.0062 - np.abs(z - 1.6485 + 0.22 * np.clip(ax - 0.010, 0, 1))) / 0.004, 0, 1) * np.clip((0.033 - ax) / 0.009, 0, 1) * np.clip((-0.070 - y) / 0.008, 0, 1); under = np.clip((ax - 0.018) / 0.010, 0, 1) * (z > 1.606) + (z <= 1.606)
    b = np.clip(np.clip(e, 0, 1) * np.clip(under, 0, 1) + must, 0, 1) * lipoff
    grain = 0.62 + 0.38 * grit(p, 0.0011); c = mix(c, m["colour"] * 1.15 + m["skin"] * 0.06, b * (0.14 + 0.72 * m["beard"]) * grain * (m["beard"] > 0)); s = s - 0.15 * b * m["beard"]
    # shaved sides: a shadow of hair where the hair begins
    ear = np.clip(((ax - 0.074) / 0.004), 0, 1) * (np.abs(y - 0.016) < 0.024) * (np.abs(z - 1.690) < 0.034)
    h = np.clip(S.hairline(mir) / 0.016 + 0.55, 0, 1) * (1 - ear); c = mix(c, m["colour"] * 1.1 + m["skin"] * 0.10, h * (0.55 + 0.35 * grit(p, 0.0012)))
    # brows
    bz = 1.7185 + 0.10 * (ax - 0.013) - 2.6 * np.clip(ax - 0.036, 0, 1) ** 1 * 0.22; w = np.interp(ax, [0.010, 0.016, 0.036, 0.055], [0.0028, 0.0042, 0.0036, 0.0008])
    c = mix(c, m["colour"] * 0.95, cover(np.abs(z - bz) - w, 0.0011) * (ax > 0.0095) * (ax < 0.055) * (y < -0.045) * 0.92)
    # eyes
    ey = ids == S.EYE; d = np.hypot(ax - (S.EYE_C[0] - 0.0004), z - (S.EYE_C[2] + 0.0013)); col = np.tile(np.array([0.84, 0.82, 0.80]), (len(p), 1))
    col = mix(col, m["eyes"] * 0.45, cover(d - 0.0071, 0.0005)); col = mix(col, m["eyes"] * 1.25, cover(d - 0.0061, 0.0006)); col = mix(col, (0.02, 0.02, 0.02), cover(d - 0.0028, 0.0004)); col = mix(col, (1, 1, 1), cover(np.hypot(x * np.sign(x) - S.EYE_C[0] - 0.0022 * np.sign(x), z - S.EYE_C[2] - 0.0026) - 0.0012, 0.0004))
    c = np.where(ey[:, None], col, c); s = np.where(ey, 0.80, s)
    # lash line
    q = mir - S.EYE_C.astype(np.float32); r = np.linalg.norm(q, axis=1); o = np.abs(q[:, 2] + 0.0008 - 0.05 * q[:, 0]) - 0.0066 * np.sqrt(np.clip(1 - (q[:, 0] / 0.0145) ** 2, 0, 1))
    c = mix(c, m["colour"] * 0.6, cover(np.abs(o) - 0.0012, 0.0008) * (r < 0.0185) * (~ey) * (q[:, 2] > -0.001) * (q[:, 1] < -0.004) * 0.9)
    return c, s


def hair(D, m):
    p = D["p"]; f = p.astype(np.float32)
    c = np.tile(m["colour"], (len(p), 1)) * (1 + 0.25 * S.noise(f, 160, 51) + 0.15 * S.noise(f, 400, 52))[:, None]
    tip = np.clip((p[:, 2] - 1.77) / 0.06, 0, 1); c = c * (1 + 0.35 * tip)[:, None]; s = np.full(len(p), 0.30)
    if m["hair"] in FADED:                                        # short sides, the skin showing more towards the edge
        mir = f.copy(); mir[:, 0] = np.abs(mir[:, 0]); e = S.hairline(mir)
        low = np.clip((1.772 - p[:, 2]) / 0.045, 0, 1) if m["hair"] != "buzz" else 0.45 + 0 * e
        thin = np.clip(FADED[m["hair"]] * low + 0.75 * np.clip(1 - e / 0.014, 0, 1), 0, 0.9)
        c = mix(c, m["skin"] * 0.92, thin * (0.55 + 0.45 * grit(p, 0.0014))); s = s - 0.12
    else:
        c = c * (0.86 + 0.28 * grit(p, 0.0016))[:, None]
    if m["hair"] == "band":
        b = S.headband(f) < S.hair(f, "band") + 0.0004; c = np.where(b[:, None], m["band"], c); s = np.where(b, 0.2, s)
    return c, s
