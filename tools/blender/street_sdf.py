"""The rooftop player as a solid described by formulas: every part (cranium, jaw, shirt, shorts, boots ...) is a signed
distance function, blended into its neighbours. Original work: no scanned, bought or downloaded geometry goes in.

Metres. Z up, facing -Y, his left is +X. The figure stands in an A-pose (arms ARM degrees below the horizontal).
Used by street_player.py, which turns it into a mesh and paints it."""
import numpy as np

ARM = np.radians(52.0)
# ------------------------------------------------------------------ joints (left side; the right one is mirrored)
D = np.array([np.cos(ARM), 0.0, -np.sin(ARM)])                          # down the arm
SHO = np.array([0.178, 0.012, 1.432])
ELB = SHO + D * 0.272 + np.array([0, 0.012, 0])
WRI = ELB + D * 0.250 + np.array([0, -0.030, 0])
J = {
    "Hips": (0, 0.010, 0.955), "Spine": (0, 0.018, 1.045), "Spine1": (0, 0.022, 1.155), "Spine2": (0, 0.024, 1.285),
    "Neck": (0, 0.026, 1.478), "Head": (0, 0.008, 1.565), "HeadTop_End": (0, 0.008, 1.815),
    "LeftShoulder": (0.032, 0.018, 1.440), "LeftArm": tuple(SHO), "LeftForeArm": tuple(ELB), "LeftHand": tuple(WRI), "LeftHandEnd": tuple(WRI + D * 0.10),
    "LeftUpLeg": (0.096, 0.010, 0.925), "LeftLeg": (0.108, 0.000, 0.500), "LeftFoot": (0.114, 0.020, 0.085), "LeftToeBase": (0.128, -0.118, 0.028), "LeftToe_End": (0.134, -0.205, 0.022),
}
J = {k: np.array(v, float) for k, v in J.items()}
for k in [k for k in J if k.startswith("Left")]:
    J["Right" + k[4:]] = J[k] * np.array([-1, 1, 1])

# part ids
SKIN, SHIRT, SHORTS, SOCK, BOOT, SOLE, EYE, BAND = range(8)


# ------------------------------------------------------------------ building blocks: points are (N, 3) arrays
def ball(p, c, r):
    return np.linalg.norm(p - np.asarray(c, np.float32), axis=-1) - r


def egg(p, c, r, rot=None):
    """Ellipsoid (first-order distance)."""
    q = p - np.asarray(c, np.float32)
    if rot is not None:
        q = q @ np.asarray(rot, np.float32)
    r = np.asarray(r, np.float32)
    k0 = np.linalg.norm(q / r, axis=-1)
    k1 = np.linalg.norm(q / (r * r), axis=-1)
    return np.where(k1 > 1e-6, k0 * (k0 - 1.0) / np.maximum(k1, 1e-6), -r.min())


def cone(p, a, b, ra, rb, flat=1.0, axis=None):
    """Rounded limb from a to b with radius ra to rb. flat < 1 squeezes it along `axis`."""
    a = np.asarray(a, np.float32)
    b = np.asarray(b, np.float32)
    q = p - a
    ab = b - a
    t = np.clip((q @ ab) / float(ab @ ab), 0, 1)
    d = q - t[..., None] * ab
    if axis is not None:
        ax = np.asarray(axis, np.float32)
        ax = ax / np.linalg.norm(ax)
        s = d @ ax
        d = d + (s * (1.0 / flat - 1.0))[..., None] * ax
    return np.linalg.norm(d, axis=-1) - (ra + (rb - ra) * t)


def chain(p, pts, rad, k=0.02, **kw):
    out = None
    for i in range(len(pts) - 1):
        d = cone(p, pts[i], pts[i + 1], rad[i], rad[i + 1], **kw)
        out = d if out is None else smin(out, d, k)
    return out


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def lerp_table(z, table):
    t = np.asarray(table, np.float32)
    o = np.argsort(t[:, 0])
    t = t[o]
    # smooth (monotone enough) interpolation: linear on a finely resampled, box-filtered table
    zz = np.linspace(t[0, 0], t[-1, 0], 200)
    out = []
    for c in range(1, t.shape[1]):
        v = np.interp(zz, t[:, 0], t[:, c])
        n = 9
        v = np.convolve(np.pad(v, n, mode="edge"), np.ones(2 * n + 1) / (2 * n + 1), mode="valid")
        out.append(np.interp(z, zz, v))
    return out


def loft(p, table, n=2.3):
    """Upright tube of superellipse sections. table rows: z, centre y, half width x, half depth y."""
    z = p[..., 2]
    cy, rx, ry = lerp_table(z, table)
    x = np.abs(p[..., 0]) / rx
    y = np.abs(p[..., 1] - cy) / ry
    k = (x ** n + y ** n) ** (1.0 / n)
    r = np.sqrt(p[..., 0] ** 2 + (p[..., 1] - cy) ** 2)
    side = np.where(k > 1e-4, r * (1 - 1 / np.maximum(k, 1e-4)), -np.minimum(rx, ry))
    side = np.where(k < 1, np.maximum(side, (k - 1) * np.minimum(rx, ry)), side)
    z0, z1 = min(r_[0] for r_ in table), max(r_[0] for r_ in table)
    return side, np.maximum(z0 - z, z - z1)


def noise(p, f, seed=0):
    """Cheap smooth noise, about -1 to 1."""
    r = np.random.RandomState(seed)
    out = np.zeros(p.shape[:-1], np.float32)
    for _ in range(5):
        d = r.normal(size=3)
        d = d / np.linalg.norm(d) * f * r.uniform(0.7, 1.4)
        out += np.sin(p @ d.astype(np.float32) + r.uniform(0, 6.28))
    return out / 2.6


def cells(p, size):
    """Distance to the nearest of a cloud of jittered points, in cells: curls."""
    q = p / size
    i = np.floor(q)
    best = np.full(p.shape[:-1], 9.0, np.float32)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for c in (-1, 0, 1):
                n = i + np.array([a, b, c], np.float32)
                h = np.sin(n @ np.array([[127.1, 269.5, 113.5], [311.7, 183.3, 271.9], [74.7, 246.1, 124.6]], np.float64)) * 43758.5453
                best = np.minimum(best, np.linalg.norm(q - n - (h - np.floor(h)).astype(np.float32), axis=-1))
    return best


def mirror(p):
    q = p.copy()
    q[..., 0] = np.abs(q[..., 0])
    return q


# ------------------------------------------------------------------ the parts
def legs(m):
    """Bare leg with its muscles, on mirrored points."""
    hip, knee, ank = J["LeftUpLeg"], J["LeftLeg"], J["LeftFoot"]
    d = chain(m, [hip, hip * 0.55 + knee * 0.45, knee + [0, 0, 0.05], knee], [0.088, 0.078, 0.057, 0.053], 0.03)
    d = smin(d, egg(m, [0.106, -0.022, 0.66], [0.050, 0.055, 0.135]), 0.04)             # front of the thigh
    d = smin(d, egg(m, [0.092, -0.030, 0.565], [0.024, 0.026, 0.045]), 0.025)          # the drop above the knee, inside
    d = smin(d, egg(m, [0.104, 0.040, 0.66], [0.046, 0.045, 0.15]), 0.04)              # hamstring
    d = smin(d, egg(m, [0.108, -0.034, 0.505], [0.026, 0.024, 0.032]), 0.02)           # kneecap
    d = smin(d, chain(m, [knee, knee * 0.62 + ank * 0.38, ank + [0, 0, 0.05], ank], [0.051, 0.050, 0.036, 0.037], 0.03), 0.03)
    d = smin(d, egg(m, [0.098, 0.036, 0.375], [0.035, 0.040, 0.092]), 0.03)            # calf, inside
    d = smin(d, egg(m, [0.124, 0.032, 0.390], [0.032, 0.036, 0.085]), 0.03)            # calf, outside
    return d


def socks(m, leg):
    d = leg - 0.0055
    fold = np.abs(m[..., 2] - 0.448)
    d = d - 0.004 * np.clip(1 - fold / 0.016, 0, 1)                                    # the turned-over top
    d = d - 0.0012 * np.sin(m[..., 2] * 520) * np.clip((0.20 - m[..., 2]) / 0.05, 0, 1)  # gathers at the ankle
    guard = egg(m, [0.110, -0.040, 0.315], [0.034, 0.020, 0.095])                      # shin guard under it
    d = smin(d, guard, 0.02)
    return smax(d, m[..., 2] - 0.462, 0.006)


def boots(m):
    ank, toe, end = J["LeftFoot"], J["LeftToeBase"], J["LeftToe_End"]
    d = cone(m, [0.116, 0.052, 0.046], [0.130, -0.115, 0.040], 0.041, 0.042, 0.80, [0, 0, 1])
    d = smin(d, egg(m, [0.133, -0.160, 0.036], [0.044, 0.058, 0.030]), 0.03)           # toe box
    d = smin(d, cone(m, [0.114, 0.030, 0.095], [0.124, -0.070, 0.060], 0.043, 0.036), 0.03)   # instep
    d = smin(d, egg(m, [0.115, 0.062, 0.055], [0.034, 0.030, 0.045]), 0.02)            # heel
    d = smin(d, cone(m, [0.114, 0.022, 0.100], [0.114, 0.022, 0.128], 0.0475, 0.0465), 0.02)  # collar
    lace = np.abs(((m[..., 1] + 0.10) % 0.016) - 0.008)
    on = (m[..., 1] > -0.11) & (m[..., 1] < 0.0) & (np.abs(m[..., 0] - 0.121) < 0.020) & (m[..., 2] > 0.05)
    d = d - np.where(on, 0.0022 * np.clip(1 - lace / 0.004, 0, 1), 0)
    return smax(d, 0.018 - m[..., 2], 0.008)


def soles(m):
    body = np.minimum(egg(m, [0.133, -0.125, 0.012], [0.049, 0.094, 0.030]), egg(m, [0.117, 0.045, 0.012], [0.040, 0.052, 0.030]))
    body = smin(body, cone(m, [0.118, 0.04, 0.012], [0.131, -0.10, 0.012], 0.036, 0.042), 0.03)
    return smax(smax(body, m[..., 2] - 0.021, 0.004), -m[..., 2], 0.003)


def arms(m):
    fw = np.cross(D, [0, 1, 0])
    d = chain(m, [SHO, SHO * 0.5 + ELB * 0.5, ELB], [0.058, 0.050, 0.041], 0.03)
    d = smin(d, egg(m, SHO + D * 0.045 + np.array([0.012, 0, 0.004]), [0.056, 0.060, 0.070]), 0.04)     # shoulder cap
    d = smin(d, cone(m, SHO + D * 0.11 + [0, -0.018, 0], SHO + D * 0.22 + [0, -0.018, 0], 0.030, 0.026), 0.03)  # biceps
    d = smin(d, cone(m, SHO + D * 0.09 + [0, 0.022, 0], SHO + D * 0.21 + [0, 0.024, 0], 0.031, 0.024), 0.03)   # triceps
    d = smin(d, chain(m, [ELB, ELB * 0.68 + WRI * 0.32, ELB * 0.25 + WRI * 0.75, WRI], [0.040, 0.044, 0.032, 0.0275], 0.02, flat=0.88, axis=[0, 1, 0]), 0.02)
    return d


def hands(m):
    """A loose hand, thumb forward, fingers a little curled. fr: its frame (down the hand, forward, to the palm)."""
    f = np.array([0, -1.0, 0])
    pal = np.cross(D, f)                                                                # to the body
    pal = pal / np.linalg.norm(pal)
    if pal[0] > 0:
        pal = -pal
    W = WRI

    def P(a, b, c):
        return W + D * a + f * b + pal * c
    d = cone(m, P(0.0, 0, 0), P(0.030, 0.002, 0), 0.0255, 0.029, 0.68, pal)
    d = smin(d, cone(m, P(0.035, 0.020, 0.001), P(0.082, 0.024, 0.002), 0.020, 0.0165, 0.80, pal), 0.02)
    d = smin(d, cone(m, P(0.035, -0.016, 0.001), P(0.078, -0.022, 0.002), 0.021, 0.0155, 0.80, pal), 0.02)
    d = smin(d, egg(m, P(0.040, 0.026, 0.012), [0.020, 0.020, 0.026]), 0.015)          # ball of the thumb
    for b, ln, k in ((0.028, 0.072, 0.0), (0.0095, 0.080, 0.002), (-0.0095, 0.074, 0.004), (-0.0275, 0.058, 0.007)):
        a0, a1, a2, a3 = P(0.080, b, 0.0), P(0.080 + ln * 0.46, b * 1.06, 0.006 + k), P(0.080 + ln * 0.78, b * 1.05, 0.018 + k * 1.6), P(0.080 + ln * 0.97, b * 1.02, 0.032 + k * 2)
        fin = chain(m, [a0, a1, a2, a3], [0.0102, 0.0096, 0.0088, 0.0076], 0.004)
        d = smin(d, fin, 0.006)
    th = chain(m, [P(0.022, 0.026, 0.010), P(0.052, 0.050, 0.020), P(0.080, 0.056, 0.027), P(0.102, 0.053, 0.033)], [0.0145, 0.0125, 0.0108, 0.0088], 0.006)
    return smin(d, th, 0.010)


SHIRT_T = [  # z, centre y, half width, half depth
    (0.835, 0.012, 0.194, 0.136), (0.880, 0.012, 0.192, 0.135), (0.960, 0.012, 0.183, 0.127), (1.060, 0.014, 0.173, 0.117), (1.160, 0.016, 0.175, 0.117),
    (1.260, 0.014, 0.186, 0.122), (1.340, 0.012, 0.188, 0.124), (1.400, 0.018, 0.172, 0.108), (1.440, 0.022, 0.138, 0.088), (1.475, 0.026, 0.098, 0.072), (1.500, 0.028, 0.076, 0.066)]


def folds(p, m):
    """Cloth: pulls from the armpit to the waist, slack above the hem, creases round the sleeve."""
    z = p[..., 2]
    x = p[..., 0]
    y = p[..., 1]
    w = noise(p, 9.0, 3)
    low = np.clip((1.20 - z) / 0.25, 0, 1)
    slack = np.sin(z * 74 + 2.2 * w + 7 * x + 5 * y) * 0.0042 * low
    wave = np.sin(np.arctan2(y, x) * 7 + 3 * w) * 0.0040 * np.clip((1.02 - z) / 0.2, 0, 1)
    pull = np.sin((m[..., 0] * 0.9 + (1.36 - z) * 0.75) * 120 + 1.5 * w) * 0.0032 * np.exp(-((z - 1.24) / 0.09) ** 2) * np.clip((m[..., 0] - 0.05) / 0.10, 0, 1)
    return slack + wave + pull


def shirt(p, m):
    side, cap = loft(p, SHIRT_T, 2.35)
    d = smax(side, cap, 0.006)
    d = smin(d, egg(m, [0.062, -0.060, 1.335], [0.100, 0.050, 0.085]), 0.07)            # chest
    d = smin(d, egg(m, [0.080, 0.082, 1.330], [0.095, 0.050, 0.110]), 0.07)             # shoulder blades
    d = smin(d, cone(m, [0.045, 0.026, 1.478], [0.165, 0.014, 1.440], 0.050, 0.052), 0.045)   # slope of the shoulder
    a, b = SHO - D * 0.02, SHO + D * 0.205
    q = m - a.astype(np.float32)
    t = (q @ D.astype(np.float32))
    w = noise(p, 14.0, 5)
    sl = cone(m, a, b + D * 0.10, 0.072, 0.090, 0.95, [0, 1, 0]) + np.sin(t * 88 + 2.4 * w) * 0.0036 * np.clip(t / 0.08, 0, 1)
    sl = smax(sl, t - 0.225, 0.006)
    d = smin(d, sl, 0.055)
    d = d + folds(p, m)
    solid = d
    # hollow under the hem and in the sleeve, so the cloth has an edge
    inner_side, _ = loft(p, [(r[0], r[1], r[2] - 0.013, r[3] - 0.013) for r in SHIRT_T], 2.35)
    d = smax(d, -np.maximum(inner_side, p[..., 2] - 0.875), 0.004)
    d = smax(d, -np.maximum(cone(m, a, b + D * 0.10, 0.060, 0.078, 0.95, [0, 1, 0]), 0.190 - t), 0.004)
    # crew neck
    neck = np.sqrt(p[..., 0] ** 2 + (p[..., 1] - 0.020 + (p[..., 2] - 1.49) * 0.35) ** 2)
    d = smax(d, -np.maximum(neck - 0.0675, 1.446 - p[..., 2]), 0.004)
    rib = np.abs(p[..., 2] - 0.55 * p[..., 1] - 1.4705)                                   # collar rib, higher at the back
    return np.where((neck < 0.088) & (rib < 0.010), d - 0.0022, d), solid


def shorts(p, m):
    side, cap = loft(p, [(0.80, 0.014, 0.180, 0.120), (0.90, 0.014, 0.170, 0.114), (1.00, 0.014, 0.156, 0.104), (1.03, 0.014, 0.150, 0.100)], 2.4)
    d = smax(side, cap, 0.01)
    hip, knee = np.array([0.094, 0.012, 0.90]), np.array([0.116, 0.004, 0.555])
    ax = (knee - hip) / np.linalg.norm(knee - hip)
    t = (m - hip.astype(np.float32)) @ ax.astype(np.float32)
    leg = cone(m, hip, knee, 0.093, 0.102)
    w = noise(p, 11.0, 8)
    leg = leg + np.sin(np.arctan2(m[..., 1], m[..., 0] - 0.105) * 5 + 2.5 * w + t * 9) * 0.0050 * np.clip((t - 0.05) / 0.2, 0, 1) + np.sin(t * 64 + 3 * w) * 0.0026
    leg = smax(leg, t - 0.292, 0.005)
    d = smin(d, leg, 0.035)
    d = smax(d, -np.maximum(cone(m, hip, knee, 0.080, 0.089), 0.235 - t), 0.004)          # open at the bottom
    gap = 0.0025 - np.abs(p[..., 0])                                                      # the two legs stay two legs
    return np.where(p[..., 2] < 0.80, smax(d, gap, 0.006), d)


def eyes(m):
    return ball(m, EYE_C, 0.0148)


EYE_C = np.array([0.0318, -0.0700, 1.6985])


def head(p, m, face=None):
    """face: small changes per person (jaw, nose, brow, cheeks, lips), all 1 for the plain one."""
    f = dict(jaw=1.0, nose=1.0, brow=1.0, cheek=1.0, lips=1.0, chin=1.0)
    f.update(face or {})
    d = egg(p, [0, 0.018, 1.7300], [0.0790, 0.0985, 0.0860])
    d = smin(d, egg(p, [0, -0.030, 1.7150], [0.0690, 0.0620, 0.0640]), 0.03)              # forehead
    d = smin(d, egg(p, [0, -0.0270, 1.6500], [0.0590 * f["jaw"], 0.0600, 0.0720]), 0.03)  # face
    d = smin(d, cone(m, [0.0500 * f["jaw"], 0.000, 1.6330], [0.0220 * f["jaw"], -0.0640, 1.5960], 0.0145, 0.0155), 0.026)   # jaw line
    d = smin(d, egg(p, [0, -0.0730, 1.5930], [0.0215 * f["chin"], 0.0165, 0.0165]), 0.018)
    d = smin(d, egg(m, [0.0440, -0.0570, 1.6720], [0.0230 * f["cheek"], 0.0210, 0.0170]), 0.024)     # cheekbones
    d = smin(d, egg(m, [0.0330, -0.0400, 1.6430], [0.0270 * f["cheek"], 0.0330, 0.0330]), 0.026)     # cheeks
    d = smax(d, -egg(m, [0.0340, -0.0980, 1.7000], [0.0225, 0.0225, 0.0140]), 0.012)      # eye sockets
    d = smin(d, cone(m, [0.0140, -0.0810, 1.7165], [0.0500, -0.0660, 1.7185], 0.0085 * f["brow"], 0.0070), 0.013)
    # nose
    n = f["nose"]
    d = smin(d, cone(p, [0, -0.0800, 1.7120], [0, -0.1030, 1.6720], 0.0075, 0.0100 * n), 0.011)
    d = smin(d, egg(p, [0, -0.1040, 1.6690], [0.0105 * n, 0.0100, 0.0088]), 0.006)
    d = smin(d, egg(m, [0.0118 * n, -0.0925, 1.6660], [0.0082 * n, 0.0100, 0.0072]), 0.005)
    d = smax(d, -egg(m, [0.0068 * n, -0.0970, 1.6585], [0.0036, 0.0048, 0.0040]), 0.003)
    # mouth
    d = smin(d, egg(p, [0, -0.0760, 1.6330], [0.0290, 0.0165, 0.0200]), 0.015)
    lip = f["lips"]
    d = smin(d, egg(m, [0.0075, -0.0890, 1.6400], [0.0165, 0.0080, 0.0056 * lip]), 0.006)
    d = smin(d, egg(p, [0, -0.0880, 1.6290], [0.0195, 0.0085, 0.0072 * lip]), 0.006)
    d = smax(d, -cone(m, [0, -0.0985, 1.6350], [0.0240, -0.0860, 1.6345], 0.0014, 0.0010), 0.003)
    # lids: a slightly bigger ball round the eye, open in front
    lid = ball(m, EYE_C, 0.0170)
    q = m - EYE_C.astype(np.float32)
    opening = np.maximum(np.abs(q[..., 2] + 0.0008 - 0.05 * q[..., 0]) * 1.0 - 0.0066 * np.sqrt(np.clip(1 - (q[..., 0] / 0.0145) ** 2, 0, 1)), q[..., 1] + 0.004)
    lid = smax(lid, -opening, 0.0015)
    d = smin(d, lid, 0.005)
    # ears
    ear = egg(m, [0.0765, 0.0160, 1.6900], [0.0080, 0.0180, 0.0285], rot=np.array([[0.93, 0.36, 0], [-0.36, 0.93, 0], [0, 0, 1]]))
    ear = smax(ear, -egg(m, [0.0845, 0.0120, 1.6950], [0.0055, 0.0100, 0.0175]), 0.004)
    d = smin(d, ear, 0.006)
    return d


def neck(p, m):
    d = chain(p, [[0, 0.030, 1.43], [0, 0.026, 1.50], [0, 0.012, 1.61]], [0.060, 0.0515, 0.0490], 0.02)
    d = smin(d, cone(m, [0.018, -0.024, 1.462], [0.050, 0.022, 1.610], 0.0085, 0.0095), 0.020)   # neck muscle
    d = smin(d, egg(p, [0, -0.027, 1.540], [0.009, 0.009, 0.016]), 0.022)                       # throat
    return smin(d, cone(m, [0.03, 0.040, 1.52], [0.13, 0.022, 1.445], 0.036, 0.030), 0.04)


def body_parts(p, parts=None):
    """Distances of all body parts below the head as a dict id -> d."""
    m = mirror(p)
    leg = legs(m)
    cloth, solid = shirt(p, m)
    skin = np.minimum(leg, smin(np.where((m - SHO.astype(np.float32)) @ D.astype(np.float32) < 0.195, np.maximum(arms(m), solid + 0.011), arms(m)), hands(m), 0.012))        # nothing comes through the cloth
    pants = np.maximum(shorts(p, m), np.where(p[..., 2] > 0.842, solid + 0.009, -1.0))
    return {SKIN: skin, SHIRT: cloth, SHORTS: pants, SOCK: socks(m, leg), BOOT: boots(m), SOLE: soles(m)}


def head_parts(p, face=None):
    m = mirror(p)
    return {SKIN: smin(head(p, m, face), neck(p, m), 0.014), EYE: eyes(m)}


def union(parts):
    ids = list(parts)
    d = np.stack([parts[i] for i in ids])
    k = d.argmin(0)
    return d.min(0), np.asarray(ids)[k]


# ------------------------------------------------------------------ hair
def hairline(m):
    """> 0 where hair grows (metres from the edge of it)."""
    x, y, z = m[..., 0], m[..., 1], m[..., 2]
    front = z - (1.7560 - 0.35 * np.clip(x - 0.035, 0, 1))                                 # forehead
    side = z - 1.7050 + 0.0                                                                # beside the eyes
    back = z - (1.6250 + 0.25 * np.clip(0.04 - y, 0, 1))
    t = np.clip((y + 0.045) / 0.035, 0, 1)                                                 # front to temple
    u = np.clip((y - 0.000) / 0.035, 0, 1)                                                 # temple to back
    e = front * (1 - t) + side * t
    return e * (1 - u) + back * u


def skull(p):
    d = egg(p, [0, 0.018, 1.7300], [0.0790, 0.0985, 0.0860])
    d = smin(d, egg(p, [0, -0.030, 1.7150], [0.0690, 0.0620, 0.0640]), 0.03)
    return smin(d, egg(p, [0, 0.030, 1.665], [0.062, 0.070, 0.060]), 0.03)


def hair(p, style):
    m = mirror(p)
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    edge = hairline(m)
    top = np.clip((z - 1.728) / 0.075, 0, 1)
    top = top * top * (3 - 2 * top)
    if style == "crop":              # short, brushed forward
        th = 0.004 + 0.015 * top
        d = skull(p) - th * np.clip(edge / 0.010, 0, 1) ** 0.5
        d += (np.sin(x * 330 + 3 * noise(p, 40, 1) + y * 60)) * 0.0016 * top
    elif style == "curly":           # tight curls on top, faded sides
        th = 0.003 + 0.026 * top
        d = skull(p) - th * np.clip(edge / 0.012, 0, 1) ** 0.5
        d += (cells(p, 0.0150) - 0.42) * 0.0125 * np.clip(top + 0.12, 0, 1)
    elif style == "afro":
        d = smin(egg(p, [0, 0.026, 1.752], [0.1120, 0.1210, 0.1020]), skull(p) - 0.006, 0.02)
        d += (cells(p, 0.0170) - 0.42) * 0.0100 + noise(p, 60, 7) * 0.0022
        d = smax(d, -(edge + 0.012 * np.clip((y + 0.06) / 0.05, 0, 1)), 0.012)
    elif style == "quiff":           # longer on top, swept up and back
        th = 0.003 + 0.022 * top
        d = skull(p) - th * np.clip(edge / 0.008, 0, 1) ** 0.5
        d = smin(d, egg(p, [0, -0.052, 1.806], [0.052, 0.040, 0.026]), 0.022)
        d = smin(d, egg(p, [0, 0.000, 1.822], [0.054, 0.060, 0.020]), 0.022)
        d += np.sin(x * 420 + 4 * noise(p, 30, 9)) * 0.0020 * top
    elif style == "bun":             # tied back
        d = skull(p) - 0.009 * np.clip(edge / 0.006, 0, 1) ** 0.5
        d += np.sin(np.arctan2(x, z - 1.70) * 34 + 2 * noise(p, 25, 4)) * 0.0011
        d = smin(d, ball(p, [0, 0.122, 1.772], 0.031) + noise(p, 120, 5) * 0.0018, 0.010)
    elif style == "band":            # shoulder-length hair under a headband
        d = skull(p) - (0.007 + 0.010 * top) * np.clip(edge / 0.006, 0, 1) ** 0.5
        back = egg(p, [0, 0.070, 1.665], [0.074, 0.044, 0.085])
        d = smin(d, back, 0.03)
        d += np.sin(np.arctan2(x, y - 0.02) * 30 + 2.5 * noise(p, 28, 8)) * 0.0018
    else:                            # "buzz": a shadow of hair
        d = skull(p) - 0.0022 * np.clip(edge / 0.020, 0, 1)
    if style != "afro":
        d = smax(d, -(edge + 0.001), 0.003)
    ear = egg(m, [0.0800, 0.0140, 1.6900], [0.0150, 0.0190, 0.0270])
    d = smax(d, -ear, 0.006)
    return d


def headband(p):
    """Only for "band"."""
    zc = 1.768 + 0.10 * p[..., 1]
    return smax(skull(p) - 0.0165, np.abs(p[..., 2] - zc) - 0.0105, 0.004)
