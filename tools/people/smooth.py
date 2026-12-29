"""Subdivision of the men's surfaces, only where they are round: an edge is cut in two when the curve through its ends (as their normals say) lies further from the straight
line than `off` metres; the new point goes on the curve. The old points stay where they are, so faces, pictures and hems fit as before. Used by export.py."""
import numpy as np

def normals(p, t):
    n = np.zeros_like(p); f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    for j in range(3): np.add.at(n, t[:, j], f)
    return n / (np.linalg.norm(n, axis=1)[:, None] + 1e-12)

def once(p, t, uv, w, off, sharp=.35):
    e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); key, at, count = np.unique(np.sort(e, 1), axis=0, return_inverse=True, return_counts=True); at = at.ravel(); n = normals(p, t); a, b = key.T; d = p[b] - p[a]
    # Halfway along the cubic whose ends leave at right angles to the normals (a curved PN triangle's edge).
    bend = (np.einsum("ij,ij->i", d, n[b])[:, None] * n[b] - np.einsum("ij,ij->i", d, n[a])[:, None] * n[a]) / 8
    # On a border the curve follows the border, not the normals; across a crease or where three sheets meet nothing is bent.
    rim = count == 1; near = {}
    for k in np.nonzero(rim)[0]: near.setdefault(int(a[k]), []).append(int(b[k])); near.setdefault(int(b[k]), []).append(int(a[k]))
    for k in np.nonzero(rim)[0]:
        i, j = int(a[k]), int(b[k]); before = [x for x in near[i] if x != j]; after = [x for x in near[j] if x != i]
        bend[k] = (p[i] + p[j]) / 16 - (p[before[0]] + p[after[0]]) / 16 if len(before) == 1 and len(after) == 1 else 0
    bend[(count > 2) | (~rim & (np.einsum("ij,ij->i", n[a], n[b]) < sharp))] = 0
    size = np.linalg.norm(bend, axis=1); long = np.linalg.norm(d, axis=1); bend *= np.minimum(1, .16 * long / np.maximum(size, 1e-9))[:, None]; cut = (size > off) & (long > .004)
    new = np.full(len(key), -1); new[cut] = len(p) + np.arange(cut.sum()); p2 = np.vstack([p, (p[a] + p[b])[cut] / 2 + bend[cut]]); w2 = np.vstack([w, (w[a] + w[b])[cut] / 2])
    m = new[at.reshape(3, -1).T]; T, U = [], []
    for k in range(len(t)):
        v = [int(x) for x in t[k]] + [int(x) for x in m[k]]; q = uv[k]; c = np.vstack([q, (q[[0, 1, 2]] + q[[1, 2, 0]]) / 2]); has = [v[3 + j] >= 0 for j in range(3)]; s = sum(has)
        if s == 0: pieces = [(0, 1, 2)]
        elif s == 3: pieces = [(0, 3, 5), (3, 1, 4), (5, 4, 2), (3, 4, 5)]
        elif s == 1: j = has.index(True); x, y, z = j, (j + 1) % 3, (j + 2) % 3; pieces = [(x, 3 + j, z), (3 + j, y, z)]
        else: j = has.index(False); x, y, z = j, (j + 1) % 3, (j + 2) % 3; pieces = [(3 + y, z, 3 + z), (x, y, 3 + y), (x, 3 + y, 3 + z)]
        for f in pieces: T.append([v[i] for i in f]); U.append(c[list(f)])
    return p2, np.array(T), np.array(U), w2

def smooth(p, t, uv, w, off, times=2):
    p, w = p.astype(float), w.astype(float); q, first, own = np.unique(p.round(6), axis=0, return_index=True, return_inverse=True); p, w, t = p[first], w[first], own.ravel()[t]
    ok = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0]); t, uv = t[ok], uv[ok]; was = len(t)
    for _ in range(times): p, t, uv, w = once(p, t, uv, w, off)
    print("smoothed", was, "to", len(t)); return p, t, uv, w
