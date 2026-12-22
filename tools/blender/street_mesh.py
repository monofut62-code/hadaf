"""Turns a distance function into a mesh (surface nets on a grid, only the blocks the surface passes through)."""
import numpy as np
from concurrent.futures import ThreadPoolExecutor

EDGES = [((0, 0, 0), (1, 0, 0)), ((0, 0, 0), (0, 1, 0)), ((0, 0, 0), (0, 0, 1)), ((1, 0, 0), (1, 1, 0)), ((1, 0, 0), (1, 0, 1)), ((0, 1, 0), (1, 1, 0)),
         ((0, 1, 0), (0, 1, 1)), ((0, 0, 1), (1, 0, 1)), ((0, 0, 1), (0, 1, 1)), ((1, 1, 0), (1, 1, 1)), ((1, 0, 1), (1, 1, 1)), ((0, 1, 1), (1, 1, 1))]


def grid(f, lo, hi, h, block=24, workers=8):
    lo, hi = np.array(lo, np.float32), np.array(hi, np.float32)
    n = np.ceil((hi - lo) / h).astype(int) + 1
    d = np.empty(n, np.float32)
    jobs = [(i, j, k) for i in range(0, n[0], block) for j in range(0, n[1], block) for k in range(0, n[2], block)]
    mid = np.array([lo + (np.minimum(np.array(b) + block, n) + np.array(b) - 1) * 0.5 * h for b in jobs], np.float32)
    far = f(mid)
    reach = block * h * 0.5 * np.sqrt(3) * 1.25 + 0.02

    def run(t):
        b, dm = t
        s = tuple(slice(b[a], min(b[a] + block, n[a])) for a in range(3))
        if abs(dm) > reach:
            d[s] = dm
            return
        g = np.stack(np.meshgrid(*[lo[a] + np.arange(s[a].start, s[a].stop, dtype=np.float32) * h for a in range(3)], indexing="ij"), -1)
        d[s] = f(g.reshape(-1, 3)).reshape(g.shape[:3])
    with ThreadPoolExecutor(workers) as ex:
        list(ex.map(run, zip(jobs, far)))
    return d, lo


def surface(f, lo, hi, h):
    d, lo = grid(f, lo, hi, h)
    neg = d < 0
    c = [neg[i:neg.shape[0] - 1 + i, j:neg.shape[1] - 1 + j, k:neg.shape[2] - 1 + k] for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    cnt = sum(x.astype(np.int8) for x in c)
    cells = np.argwhere((cnt > 0) & (cnt < 8))
    index = np.full(cnt.shape, -1, np.int32)
    index[tuple(cells.T)] = np.arange(len(cells))
    pos = np.zeros((len(cells), 3), np.float64)
    num = np.zeros(len(cells))
    for a, b in EDGES:
        da, db = d[tuple((cells + a).T)], d[tuple((cells + b).T)]
        x = (da < 0) != (db < 0)
        t = np.where(x, da / np.where(x, da - db, 1), 0)
        pos += np.where(x[:, None], np.array(a) + t[:, None] * (np.array(b) - np.array(a)), 0)
        num += x
    pos = lo + (cells + pos / num[:, None]) * h
    quads = []
    for ax in range(3):
        u, v = (ax + 1) % 3, (ax + 2) % 3
        sl0, sl1 = [slice(None)] * 3, [slice(None)] * 3
        sl0[ax], sl1[ax] = slice(0, -1), slice(1, None)
        x = neg[tuple(sl0)] != neg[tuple(sl1)]
        e = np.argwhere(x)
        e = e[(e[:, u] > 0) & (e[:, v] > 0) & (e[:, u] < neg.shape[u] - 1) & (e[:, v] < neg.shape[v] - 1)]
        out = neg[tuple(e.T)]
        du, dv = np.eye(3, dtype=int)[u], np.eye(3, dtype=int)[v]
        q = np.stack([index[tuple((e - du - dv).T)], index[tuple((e - dv).T)], index[tuple(e.T)], index[tuple((e - du).T)]], -1)
        q[~out] = q[~out][:, ::-1]
        quads.append(q)
    return shells(pos, np.concatenate(quads))


def shells(p, q, least=400):
    """Keeps what can be seen from outside: drops hollows closed inside the solid (inside out) and crumbs."""
    lab = np.arange(len(p))
    while True:
        new = lab.copy()
        low = lab[q].min(1)
        for k in range(4):
            np.minimum.at(new, q[:, k], low)
        np.minimum.at(new, lab, new.copy())
        new = new[new]
        if (new == lab).all():
            break
        lab = new
    root = lab[q[:, 0]]
    c = p.mean(0)
    a, b, d, e = (p[q[:, k]] - c for k in range(4))
    vol = np.bincount(root, (np.cross(a, b) * d).sum(1) + (np.cross(a, d) * e).sum(1), len(p))
    n = np.bincount(root, minlength=len(p))
    keep = (n >= least) & (vol > 0)
    keep[n.argmax()] = True
    q = q[keep[root]]
    used = np.zeros(len(p), bool); used[q] = True
    return p[used], (np.cumsum(used) - 1)[q]


def project(f, p, steps=4):
    """Moves points onto the surface along the gradient."""
    p = p.copy()
    for _ in range(steps):
        d = f(p.astype(np.float32))
        n = gradient(f, p)
        p -= n * d[:, None]
    return p


def gradient(f, p, e=0.0006):
    p = p.astype(np.float32)
    k = np.array([[1, -1, -1], [-1, -1, 1], [-1, 1, -1], [1, 1, 1]], np.float32)
    g = sum(v * f(p + v * e)[:, None] for v in k)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)
