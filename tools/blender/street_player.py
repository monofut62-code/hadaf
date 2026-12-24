"""Builds the rooftop players: one body, one skeleton, a head and hair for each man, painted kit and skin.

  blender -b --factory-startup -P tools/blender/street_player.py -- <repo root> [draft]

Everything is made here from formulas (street_sdf.py): an original work of this project.
Writes game/Assets/Hadaf/Street/Player/Body.fbx (body, heads and hair on one skeleton), Look_<n>.png (colour, and smoothness
in the alpha, ten men), Normal_<n>.png and art/street-player/Street_Player_Work.blend.

Method: the solid is meshed finely, thinned to a game mesh, unwrapped; then every texel is sent back to the exact surface,
where its colour, its slope (normal map) and how shut in it is (shading) are worked out from the formulas."""
import bpy, os, sys, time, math
import numpy as np
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import street_sdf as S, street_mesh as M, street_paint as P

ARGS = sys.argv[sys.argv.index("--") + 1:]
ROOT, DRAFT = os.path.abspath(ARGS[0]), "draft" in ARGS
ONLY = [int(a) for a in ARGS[1:] if a.isdigit()]
OUT = os.path.join(ROOT, "game", "Assets", "Hadaf", "Street", "Player")
ART = os.path.join(ROOT, "art", "street-player")
for d in (OUT, ART):
    os.makedirs(d, exist_ok=True)
SIZE = 1024 if DRAFT else 2048          # the colour sheet; the normal map is written at 1024
T0 = time.time()


def log(*a):
    print("HADAF_PLAYER", f"{time.time() - T0:5.0f}s", *a, flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def obj(name, pos, faces):
    me = bpy.data.meshes.new(name)
    me.from_pydata(np.asarray(pos).tolist(), [], np.asarray(faces).tolist())
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    return o


def on(o):
    for x in bpy.data.objects:
        x.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def coords(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32)
    o.data.vertices.foreach_get("co", a)
    return a.reshape(-1, 3).astype(np.float64)


def set_coords(o, p):
    o.data.vertices.foreach_set("co", np.asarray(p, np.float32).ravel())
    o.data.update()


def thin(name, f, lo, hi, h, tris, keep=None, sym=False):
    """Fine mesh, then collapsed to `tris` triangles; `keep` (points -> 0..1) says where detail must stay."""
    p, q = M.surface(f, lo, hi, h)
    o = obj(name, p, q)
    on(o)
    m = o.modifiers.new("d", "DECIMATE")
    m.ratio = tris / (2.0 * len(q))
    if keep is not None:
        g = o.vertex_groups.new(name="keep")
        w = keep(p)
        for lv in range(1, 11):
            idx = np.nonzero(np.round(w * 10) == lv)[0]
            if len(idx):
                g.add(idx.tolist(), lv / 10.0, "REPLACE")
        m.vertex_group = "keep"
        m.invert_vertex_group = True
        m.vertex_group_factor = 1.0
    bpy.ops.object.modifier_apply(modifier="d")
    o.vertex_groups.clear()
    # loose crumbs away, corners back onto the exact surface
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges[:])
    seen, crumbs = set(), []
    for v in list(bm.verts):
        if v in seen:
            continue
        st, isl = [v], {v}
        while st:
            for e in st.pop().link_edges:
                for u in e.verts:
                    if u not in isl:
                        isl.add(u); st.append(u)
        seen |= isl
        if len(isl) < 40:
            crumbs += isl
    if crumbs:
        bmesh.ops.delete(bm, geom=crumbs, context="VERTS")
    bm.to_mesh(o.data); bm.free()
    p = coords(o)
    s = M.project(f, p, 3)
    ok = np.linalg.norm(s - p, axis=1) < h * 2.5
    p[ok] = s[ok]
    set_coords(o, p)
    o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons))
    log(name, "fine", len(q) * 2, "game", len(o.data.polygons))
    return o


# ------------------------------------------------------------------ shapes
def body_f(p):
    return S.union(S.body_parts(p))[0]


def body_keep(p):
    q = p.copy(); q[:, 0] = np.abs(q[:, 0])
    hand = np.clip(1 - (np.linalg.norm(q - (S.WRI + S.D * 0.08), axis=1) - 0.09) / 0.03, 0, 1)
    q -= S.SHO; cuff = np.abs(q @ S.D - 0.20); hem = np.abs(p[:, 2] - 0.875)
    edge = np.clip(1.6 - cuff / 0.012, 0, 1) * (np.linalg.norm(q, axis=1) < 0.30) + np.clip(1.6 - hem / 0.012, 0, 1) * (np.abs(p[:, 0]) < 0.24)
    shoe = np.clip((0.115 - p[:, 2]) / 0.02, 0, 1)
    return np.maximum(np.maximum(0.25 * hand, 0.12 * np.clip(edge, 0, 1)), 0.18 * shoe)


body = thin("Body", body_f, (-.72, -.27, -.012), (.72, .20, 1.53), .0055 if DRAFT else .0040, 11000, body_keep)
heads, hairs = [], []
for i, man in enumerate(P.MEN):
    face = man["face"]
    f = lambda p, face=face: S.union(S.head_parts(p, face))[0]
    face_keep = lambda p: 0.10 * (np.abs(p[:, 0]) > 0.072) * (np.abs(p[:, 2] - 1.69) < 0.04) + 0.30 * np.clip((-0.045 - p[:, 1]) / 0.02, 0, 1) * np.clip((p[:, 2] - 1.60) / 0.02, 0, 1) * np.clip((1.735 - p[:, 2]) / 0.02, 0, 1)
    if (DRAFT and not ONLY and i not in (1, 6)) or (ONLY and i not in ONLY):
        continue
    hd = thin(f"Head_{i}", f, (-.115, -.135, 1.470), (.115, .150, 1.845), .0019, 2600, face_keep)
    st = man["hair"]
    g = lambda p, st=st: np.minimum(S.hair(p, st), S.headband(p)) if st == "band" else S.hair(p, st)
    hr = thin(f"Hair_{i}", g, (-.15, -.15, 1.50), (.15, .19, 1.90), .0024, 2400 if st in ("curly", "afro") else 1400)
    heads.append((i, hd, f)); hairs.append((i, hr, g))

# ------------------------------------------------------------------ skeleton, in the A-pose the figure is modelled in
arm = bpy.data.armatures.new("Rig")
rig = bpy.data.objects.new("Rig", arm)
sc.collection.objects.link(rig)
on(rig)
bpy.ops.object.mode_set(mode="EDIT")
CHAIN = [("Hips", None, "Spine"), ("Spine", "Hips", "Spine1"), ("Spine1", "Spine", "Spine2"), ("Spine2", "Spine1", "Neck"), ("Neck", "Spine2", "Head"), ("Head", "Neck", "HeadTop_End")]
for s in ("Left", "Right"):
    CHAIN += [(s + "Shoulder", "Spine2", s + "Arm"), (s + "Arm", s + "Shoulder", s + "ForeArm"), (s + "ForeArm", s + "Arm", s + "Hand"), (s + "Hand", s + "ForeArm", s + "HandEnd"),
              (s + "UpLeg", "Hips", s + "Leg"), (s + "Leg", s + "UpLeg", s + "Foot"), (s + "Foot", s + "Leg", s + "ToeBase"), (s + "ToeBase", s + "Foot", s + "Toe_End")]
for n, par, tail in CHAIN:
    b = arm.edit_bones.new(n)
    b.head, b.tail = S.J[n], S.J[tail]
    if par:
        b.parent = arm.edit_bones[par]
bpy.ops.object.mode_set(mode="OBJECT")
NAMES = [c[0] for c in CHAIN]


# ------------------------------------------------------------------ weights: from the distance to each bone, by the part a point is on
def seg(p, a, b):
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * ab, axis=1)


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def body_weights(p):
    J = S.J
    W = {n: np.zeros(len(p)) for n in NAMES}
    left = p[:, 0] >= 0
    m = p.copy(); m[:, 0] = np.abs(m[:, 0])
    parts = S.body_parts(p.astype(np.float32))
    ids = np.stack([parts[k] for k in parts]).argmin(0); ids = np.array(list(parts))[ids]
    z = p[:, 2]
    # trunk, by height
    zs = [J["Hips"][2] + 0.03, J["Spine"][2] + 0.03, J["Spine1"][2] + 0.04, J["Spine2"][2] + 0.03]
    up = [smooth((z - (c - 0.055)) / 0.11) for c in zs[:3]]
    trunk = {"Hips": 1 - up[0], "Spine": up[0] * (1 - up[1]), "Spine1": up[0] * up[1] * (1 - up[2]), "Spine2": up[0] * up[1] * up[2]}
    # arm: how far down it, and how far out from the trunk
    t = (m - S.SHO) @ S.D
    off = np.linalg.norm(m - S.SHO - t[:, None] * S.D, axis=1)                    # the flank hangs beside the arm, not on it
    trunk_d, sleeve_d = S.armhole(p.astype(np.float32)); under = smooth((m - S.SHO) @ np.array([-np.sin(S.ARM), 0, -np.cos(S.ARM)]) / 0.05)
    out = smooth((t + 0.055) / 0.115) * smooth((m[:, 0] - 0.105) / 0.085) * smooth((0.150 - off) / 0.055)
    out = out * (1 - under) + under * smooth(0.5 + (trunk_d - sleeve_d) / 0.056) * smooth((t + 0.03) / 0.08)              # below the arm: nearest of the two
    is_arm = ((ids == S.SKIN) & (z > 0.80) & (m[:, 0] > 0.2)) | ((m[:, 0] > 0.30) & (z > 0.80))
    a = np.where(is_arm, 1.0, out * (ids == S.SHIRT))
    te = (m - S.ELB) @ S.D; tw = (m - S.WRI) @ S.D
    fore, hand = smooth((te + 0.032) / 0.064), smooth((tw + 0.022) / 0.040)
    sh = smooth((m[:, 0] - 0.03) / 0.09) * smooth((z - 1.36) / 0.08) * (1 - a) * 0.6
    # legs
    is_leg = ((ids == S.SKIN) & (z < 0.80)) | np.isin(ids, [S.SOCK, S.BOOT, S.SOLE])
    lg = np.where(is_leg, 1.0, np.where(ids == S.SHORTS, smooth((0.955 - z) / 0.16) * (0.5 + 0.5 * smooth(m[:, 0] / 0.045)), 0))
    lg = np.where(ids == S.SHIRT, 0.42 * smooth((0.945 - z) / 0.11) * smooth(m[:, 0] / 0.05), lg)            # the hem gives a little with the thigh
    knee, ank = smooth((J["LeftLeg"][2] + 0.035 - z) / 0.07), smooth((J["LeftFoot"][2] + 0.035 - z) / 0.050)
    toe = smooth((J["LeftToeBase"][1] + 0.022 - p[:, 1]) / 0.040) * (z < 0.09)
    rest = np.clip(1 - a - lg - sh, 0, 1)
    for n, w in trunk.items():
        W[n] += w * rest
    for s, side in (("Left", left), ("Right", ~left)):
        k = side.astype(float)
        W[s + "Shoulder"] += sh * k
        W[s + "Arm"] += a * (1 - fore) * k; W[s + "ForeArm"] += a * fore * (1 - hand) * k; W[s + "Hand"] += a * fore * hand * k
        ub = 1 - ank
        W[s + "UpLeg"] += lg * (1 - knee) * k; W[s + "Leg"] += lg * knee * ub * k; W[s + "Foot"] += lg * knee * ank * (1 - toe) * k; W[s + "ToeBase"] += lg * knee * ank * toe * k
    # a thigh's share crosses the middle softly under the shorts
    return W


def head_weights(p):
    W = {n: np.zeros(len(p)) for n in ("Spine2", "Neck", "Head")}
    y = p[:, 1]; z = p[:, 2] + 0.35 * np.clip(-y - 0.02, 0, 0.05)      # the jaw goes with the head
    hi, lo = smooth((z - 1.545) / 0.055), smooth((z - 1.465) / 0.045)
    W["Head"], W["Neck"], W["Spine2"] = hi, (1 - hi) * lo, (1 - hi) * (1 - lo)
    return W


def relax(o, W, times):
    """Weights blurred along the mesh."""
    e = np.empty(len(o.data.edges) * 2, np.int64); o.data.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
    n = len(o.data.vertices); deg = np.bincount(e.ravel(), minlength=n)
    for _ in range(times):
        for k in W:
            s = np.bincount(e[:, 0], W[k][e[:, 1]], n) + np.bincount(e[:, 1], W[k][e[:, 0]], n)
            W[k] = 0.5 * W[k] + 0.5 * s / np.maximum(deg, 1)
    return W


def bind(o, W):
    names = list(W); A = np.stack([W[k] for k in names], 1)
    cut = np.sort(A, 1)[:, -4][:, None] if A.shape[1] > 4 else 0
    A = np.where((A >= cut) & (A > 0.004), A, 0); A /= A.sum(1, keepdims=True)
    for j, k in enumerate(names):
        idx = np.nonzero(A[:, j])[0]
        if len(idx):
            g = o.vertex_groups.new(name=k)
            for i in idx:
                g.add([int(i)], float(A[i, j]), "REPLACE")
    return {k: A[:, j] for j, k in enumerate(names)}


bodyW = bind(body, relax(body, body_weights(coords(body)), 3))
headW = [bind(h, head_weights(coords(h))) for _, h, _ in heads]
for _, h, _ in hairs:
    bind(h, {"Head": np.ones(len(h.data.vertices))})
log("skinned")

# ------------------------------------------------------------------ unwrap. The sheet: body below, head and hair above
RECT = {"Body": (0, 0, 1, 0.66), "Head": (0, 0.665, 0.60, 1), "Hair": (0.605, 0.665, 1, 1)}


def merge(bm, lab, least=0.0022):
    """Pieces of cloth too small to sew (square metres) join the neighbour they share the longest edge with."""
    lab = lab.copy()
    for _ in range(12):
        piece = np.full(len(lab), -1); found = []
        for f in bm.faces:
            if piece[f.index] >= 0:
                continue
            k = len(found); piece[f.index] = k; st, isl = [f], [f]
            while st:
                for e in st.pop().edges:
                    for g in e.link_faces:
                        if piece[g.index] < 0 and lab[g.index] == lab[f.index]:
                            piece[g.index] = k; st.append(g); isl.append(g)
            found.append(isl)
        small = sorted((sum(f.calc_area() for f in isl), k) for k, isl in enumerate(found))
        done, any_ = set(), False
        for area, k in small:
            if area > least:
                break
            by = {}
            for f in found[k]:
                for e in f.edges:
                    for g in e.link_faces:
                        if piece[g.index] != k and piece[g.index] not in done:
                            by[lab[g.index]] = by.get(lab[g.index], 0) + e.calc_length()
            if by:
                to = max(by, key=by.get)
                for f in found[k]:
                    lab[f.index] = to
                done.add(k); any_ = True
        if not any_:
            break
    return lab


def even(me, weight=None):
    """Every flattened piece gets the sheet area its real area deserves (Blender's own tool skips slivers at the hems)."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me); L = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table()
    seen = np.zeros(len(bm.faces), bool)
    same = lambda a, b: (a[L].uv - b[L].uv).length < 1e-6
    for f in bm.faces:
        if seen[f.index]:
            continue
        seen[f.index] = True; st, isl = [f], [f]
        while st:
            for l in st.pop().loops:
                for r in l.edge.link_loops:
                    if seen[r.face.index]:
                        continue
                    n = l.link_loop_next; m = r.link_loop_next
                    if (r.vert is l.vert and same(l, r) and same(n, m)) or (r.vert is n.vert and same(n, r) and same(l, m)):
                        seen[r.face.index] = True; st.append(r.face); isl.append(r.face)
        real = sum(g.calc_area() for g in isl)
        flat = sum(abs((g.loops[1][L].uv - g.loops[0][L].uv).cross(g.loops[2][L].uv - g.loops[0][L].uv)) / 2 for g in isl)
        k = math.sqrt(real / flat) if flat > 1e-12 else 0.0
        if weight:
            k *= weight(sum(g.calc_center_median().z * g.calc_area() for g in isl) / max(real, 1e-12))
        for g in isl:
            for l in g.loops:
                l[L].uv = l[L].uv * k
    bm.to_mesh(me); bm.free()


def unwrap(o, rect, cut):
    """Cut along lines a tailor would use, flatten, pack into its part of the sheet."""
    import bmesh
    on(o)
    p = coords(o)
    me = o.data
    e = np.empty(len(me.edges) * 2, np.int64); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
    if not me.uv_layers:
        me.uv_layers.new(name="UV")
    lab = cut(np.array([np.mean(p[list(f.vertices)], 0) for f in me.polygons]), np.array([f.normal[:] for f in me.polygons]))
    bm = bmesh.new(); bm.from_mesh(me); bm.edges.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    lab = merge(bm, lab)
    for ed in bm.edges:
        l = {lab[f.index] for f in ed.link_faces}
        ed.seam = len(l) > 1
    bm.to_mesh(me); bm.free()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=0.0)
    x0, y0, x1, y1 = rect
    # pack for the rectangle's shape: squash, pack, stretch back
    asp = (x1 - x0) / (y1 - y0)
    bpy.ops.object.mode_set(mode="OBJECT")
    even(me, (lambda z: 1.0 if z > 1.56 else 0.45) if cut is cut_head else None)          # the face deserves more than the neck
    uv = me.uv_layers[0].data
    a = np.empty(len(uv) * 2, np.float32); uv.foreach_get("uv", a); a = a.reshape(-1, 2); a[:, 0] /= asp; uv.foreach_set("uv", a.ravel())
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=False, scale=True, margin_method="ADD", margin=0.006)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = me.uv_layers[0].data
    uv.foreach_get("uv", a.ravel()); b = np.empty(len(uv) * 2, np.float32); uv.foreach_get("uv", b); b = b.reshape(-1, 2)
    b[:, 0] = x0 + 0.003 + b[:, 0] * (x1 - x0 - 0.006); b[:, 1] = y0 + 0.003 + b[:, 1] * (y1 - y0 - 0.006)
    uv.foreach_set("uv", b.ravel())
    return b


def cut_body(c, n):
    parts = S.body_parts(c.astype(np.float32)); k = np.stack([parts[i] for i in parts]).argmin(0); ids = np.array(list(parts))[k]
    side = (c[:, 0] >= 0).astype(int)
    m = c.copy(); m[:, 0] = np.abs(m[:, 0])
    t = (m - S.SHO) @ S.D
    sleeve = (ids == S.SHIRT) & (t > 0.045) & (m[:, 0] > 0.19)
    lab = ids * 100
    front = (c[:, 1] < 0.014).astype(int)
    lab = np.where((ids == S.SHIRT) & ~sleeve, 100 + front, lab)
    lab = np.where(sleeve, 110 + side * 2 + (n @ np.cross(S.D, [0, 1, 0]) * 0 + (c[:, 1] < 0.012)), lab)
    lab = np.where(ids == S.SHORTS, 200 + side * 2 + (c[:, 1] < 0.006), lab)
    limb = np.isin(ids, [S.SKIN, S.SOCK])
    low = c[:, 2] < 0.80
    pal = np.cross(S.D, [0, -1, 0]); pal = pal * (-1 if pal[0] > 0 else 1)
    q = (m - S.WRI) @ pal
    tw = (m - S.WRI) @ S.D
    lab = np.where(limb & low & (m[:, 0] < 0.22), ids * 100 + 20 + side * 2 + (c[:, 1] < 0.004), lab)
    arm_ = limb & ~(low & (m[:, 0] < 0.22))
    lab = np.where(arm_ & (tw < 0.0), 40 + side * 2 + (c[:, 1] < np.interp(tw, [-0.5, -0.25, 0], [0.012, 0.024, -0.004])), lab)
    nn = n.copy(); nn[:, 0] *= np.sign(c[:, 0] + 1e-9)
    lab = np.where(arm_ & (tw >= 0.0), 50 + side * 2 + (nn @ pal > 0), lab)
    lab = np.where(ids == S.BOOT, 400 + side * 2 + (m[:, 0] > 0.122), lab)
    lab = np.where(ids == S.SOLE, 500 + side * 2 + (n[:, 2] < -0.6), lab)
    return lab


def cut_head(c, n):
    ear = (np.abs(c[:, 0]) > 0.078) & (np.abs(c[:, 1] - 0.016) < 0.03) & (np.abs(c[:, 2] - 1.69) < 0.035)
    lab = (c[:, 1] > 0.020 + 0 * c[:, 0]).astype(int)
    return np.where(ear, 4 + (c[:, 0] > 0), lab + 2 * (c[:, 2] < 1.560 + 0.55 * np.clip(c[:, 1] + 0.06, 0, 0.07)))


def cut_hair(c, n):
    a = np.abs(n)
    k = a.argmax(1)
    return k * 2 + (np.take_along_axis(n, k[:, None], 1)[:, 0] > 0)


def simple_unwrap(o, rect):
    on(o)
    o.data.uv_layers.new(name="UV") if not o.data.uv_layers else None
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.004, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    uv = o.data.uv_layers[0].data; b = np.empty(len(uv) * 2, np.float32); uv.foreach_get("uv", b); b = b.reshape(-1, 2)
    b = (b - b.min(0)) / np.maximum((b.max(0) - b.min(0)).max(), 1e-6)
    x0, y0, x1, y1 = rect
    b = np.array([x0, y0]) + 0.004 + b * (np.array([x1 - x0, y1 - y0]) - 0.008)
    uv.foreach_set("uv", b.astype(np.float32).ravel())


unwrap(body, RECT["Body"], cut_body)
for _, h, _ in heads:
    unwrap(h, RECT["Head"], cut_head)
for _, h, _ in hairs:
    simple_unwrap(h, RECT["Hair"])
log("unwrapped")


# ------------------------------------------------------------------ the sheet: which point of the surface each texel is
def rasterise(o):
    """(texel index, point, smooth normal, tangent, sign) for every texel the mesh covers, plus a rim of 3 texels."""
    me = o.data
    me.calc_tangents(uvmap=me.uv_layers[0].name)
    nl = len(me.loops)
    get = lambda name, k: (lambda a: (me.loops.foreach_get(name, a), a.reshape(-1, k))[1])(np.empty(nl * k, np.float32))
    nrm, tan, sg = get("normal", 3), get("tangent", 3), get("bitangent_sign", 1)[:, 0]
    vi = np.empty(nl, np.int32); me.loops.foreach_get("vertex_index", vi)
    pos = coords(o)[vi]
    uv = np.empty(nl * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2) * SIZE - 0.5
    best = {}
    owner = np.full(SIZE * SIZE, -1, np.int64); bar = np.zeros((SIZE * SIZE, 3), np.float32); score = np.full(SIZE * SIZE, -1e9, np.float32)
    for f in me.polygons:
        l = list(f.loop_indices); a, b, c = uv[l[0]], uv[l[1]], uv[l[2]]
        x0, x1 = int(max(0, math.floor(min(a[0], b[0], c[0]) - 3))), int(min(SIZE - 1, math.ceil(max(a[0], b[0], c[0]) + 3)))
        y0, y1 = int(max(0, math.floor(min(a[1], b[1], c[1]) - 3))), int(min(SIZE - 1, math.ceil(max(a[1], b[1], c[1]) + 3)))
        det = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(det) < 1e-9 or x1 < x0 or y1 < y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        u = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / det
        v = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / det
        w = 1 - u - v
        # distance outside, in texels (0 inside)
        q = np.stack([u, v, w], -1)
        cl = np.clip(q, 0, 1); cl /= cl.sum(-1, keepdims=True)
        px, py = cl @ np.array([a[0], b[0], c[0]]), cl @ np.array([a[1], b[1], c[1]])
        s = -np.hypot(px - X, py - Y)
        ok = s > -3.2
        idx = (Y * SIZE + X)[ok]; s = s[ok]
        win = s > score[idx]
        idx = idx[win]
        score[idx] = s[win]; bar[idx] = cl[ok][win]; owner[idx] = l[0]
    t = np.nonzero(owner >= 0)[0]
    L = owner[t]; B = bar[t]
    mix = lambda A: A[L] * B[:, :1] + A[L + 1] * B[:, 1:2] + A[L + 2] * B[:, 2:]
    n = mix(nrm); n /= np.linalg.norm(n, axis=1, keepdims=True)
    return t, mix(pos), n, mix(tan), sg[L]


def chunks(f, p, size=60000):
    from concurrent.futures import ThreadPoolExecutor
    parts = [p[i:i + size] for i in range(0, len(p), size)]
    with ThreadPoolExecutor(8) as ex:
        return np.concatenate(list(ex.map(f, parts)))


def detail(o, f, floor=True):
    """Texels of a mesh with the exact point, its normal in tangent space and its shading 0..1."""
    t, p, n, tan, sg = rasterise(o)

    def work(k):
        a, b = p[k], n[k]
        q = a.copy()
        for _ in range(2):
            q -= M.gradient(f, q) * f(q.astype(np.float32))[:, None]
        far = np.linalg.norm(q - a, axis=1) > 0.012
        q[far] = a[far]
        g = M.gradient(f, q, 0.0008)
        g[(g * b).sum(1) < 0.2] = b[(g * b).sum(1) < 0.2]
        occ = 0
        for h, w in ((0.006, 0.30), (0.014, 0.25), (0.030, 0.22), (0.060, 0.15), (0.110, 0.08)):
            occ = occ + w * np.clip((h - f((q + g * h).astype(np.float32))) / h, 0, 1)
        return np.concatenate([q, g, occ[:, None]], 1)
    r = chunks(work, np.arange(len(p)))
    q, g, occ = r[:, :3], r[:, 3:6], r[:, 6]
    T_ = tan - n * (tan * n).sum(1, keepdims=True); T_ /= np.maximum(np.linalg.norm(T_, axis=1, keepdims=True), 1e-9)
    B_ = np.cross(n, T_) * sg[:, None]
    ts = np.stack([(g * T_).sum(1), (g * B_).sum(1), np.maximum((g * n).sum(1), 0.15)], 1); ts /= np.linalg.norm(ts, axis=1, keepdims=True)
    return dict(t=t, p=q, n=g, ts=ts, shade=1 - 0.75 * np.clip(occ, 0, 1))


bodyD = detail(body, body_f)
bodyD["id"] = np.concatenate([S.union(S.body_parts(bodyD["p"][i:i + 60000].astype(np.float32)))[1] for i in range(0, len(bodyD["p"]), 60000)])
log("body sheet", len(bodyD["t"]))


def save(name, rgb, alpha=None):
    a = np.ones((SIZE * SIZE, 4), np.float32); a[:, :3] = np.clip(rgb, 0, 1)
    if alpha is not None:
        a[:, 3] = np.clip(alpha, 0, 1)
    size = SIZE
    if name.startswith("Normal") and SIZE > 1024:
        a = a.reshape(1024, SIZE // 1024, 1024, SIZE // 1024, 4).mean((1, 3)); size = 1024
    im = bpy.data.images.new(name, size, size, alpha=True, float_buffer=False)
    im.alpha_mode = "CHANNEL_PACKED"
    im.colorspace_settings.name = "Non-Color"          # the numbers are written as they are
    im.pixels.foreach_set(a.ravel()); im.filepath_raw = os.path.join(OUT, name + ".png"); im.file_format = "PNG"; im.save()
    return im


looks = {}
for (i, hd, f), (_, hr, g) in zip(heads, hairs):
    man = P.MEN[i]
    whole = lambda p, f=f, g=g: np.minimum(f(p), g(p))
    hD = detail(hd, f); rD = detail(hr, g)
    face = man["face"]
    hD["id"] = np.concatenate([S.union(S.head_parts(hD["p"][k:k + 60000].astype(np.float32), face))[1] for k in range(0, len(hD["p"]), 60000)])
    col = np.full((SIZE * SIZE, 3), 0.5, np.float32); nor = np.tile(np.array([0.5, 0.5, 1.0], np.float32), (SIZE * SIZE, 1)); gl = np.zeros(SIZE * SIZE, np.float32)
    for D_, paint in ((bodyD, P.body), (hD, P.head), (rD, P.hair)):
        c, s = paint(D_, man)
        col[D_["t"]] = c * (0.55 + 0.45 * D_["shade"])[:, None]; nor[D_["t"]] = D_["ts"] * 0.5 + 0.5; gl[D_["t"]] = s
    looks[i] = (save(f"Look_{i}", col, gl), save(f"Normal_{i}", nor))
    log("painted", i)

# ------------------------------------------------------------------ from the A-pose to the T-pose the skeleton rests in
def straighten():
    """Rotation of each bone from A to T, in the world."""
    R = {n: Matrix.Identity(4) for n in NAMES}
    for s, sg in (("Left", 1), ("Right", -1)):
        J = {k: Vector(v) for k, v in S.J.items()}
        x = Vector((sg, 0, 0))
        a, b, c, e = J[s + "Arm"], J[s + "ForeArm"], J[s + "Hand"], J[s + "HandEnd"]
        up = Matrix.Rotation(-sg * S.ARM, 4, "Y")
        def turn(o, d, to):                                  # shortest turn after the raising of the whole arm
            q = (up.to_3x3() @ (d - o)).rotation_difference(to)
            return q.to_matrix().to_4x4() @ up
        Ra, Rf, Rh = turn(a, b, x), turn(b, c, x), turn(c, e, x)
        na = a; nb = a + x * (b - a).length; nc = nb + x * (c - b).length
        R[s + "Arm"] = Matrix.Translation(na) @ Ra @ Matrix.Translation(-a)
        R[s + "ForeArm"] = Matrix.Translation(nb) @ Rf @ Matrix.Translation(-b)
        R[s + "Hand"] = Matrix.Translation(nc) @ Rh @ Matrix.Translation(-c)
    return R


R = straighten()
Rn = {k: np.array(v) for k, v in R.items()}


def to_t(o, W):
    """Each point by the blend that, played back in the game, puts it exactly where it was modelled."""
    p = coords(o); H = np.zeros((len(p), 4, 4))
    for k, w in W.items():
        H += w[:, None, None] * np.linalg.inv(Rn[k])[None]
    q = np.linalg.solve(H, np.c_[p, np.ones(len(p))][:, :, None])[:, :3, 0]
    set_coords(o, q)


to_t(body, bodyW)
on(rig)
bpy.ops.object.mode_set(mode="EDIT")
for n in NAMES:
    b = arm.edit_bones[n]
    h, t = R[n] @ Vector(b.head), R[n] @ Vector(b.tail)
    b.head, b.tail, b.roll = h, t, 0
bpy.ops.object.mode_set(mode="OBJECT")
for o in [body] + [h for _, h, _ in heads] + [h for _, h, _ in hairs]:
    o.parent = rig
    m = o.modifiers.new("Armature", "ARMATURE"); m.object = rig

mats = {}
for i, (c, n) in looks.items():
    mt = bpy.data.materials.new(f"Look_{i}"); mt.use_nodes = True; nt = mt.node_tree; bs = next(x for x in nt.nodes if x.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexImage"); tc.image = bpy.data.images.load(c.filepath_raw); tc.image.alpha_mode = "CHANNEL_PACKED"; nt.links.new(tc.outputs[0], bs.inputs["Base Color"])
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(n.filepath_raw); tn.image.colorspace_settings.name = "Non-Color"; nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tn.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bs.inputs["Normal"])
    bs.inputs["Roughness"].default_value = 0.65; nt.nodes.active = tc; mats[i] = mt
for (i, hd, _), (_, hr, _) in zip(heads, hairs):
    hd.data.materials.append(mats[i]); hr.data.materials.append(mats[i])
body.data.materials.append(mats[heads[0][0]])

for o in bpy.data.objects:
    o.select_set(o.type in ("MESH", "ARMATURE"))
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Body.fbx"), use_selection=True, object_types={"MESH", "ARMATURE"}, add_leaf_bones=False, bake_anim=False, mesh_smooth_type="OFF",
                         use_tspace=True, axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", path_mode="STRIP")
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ART, "Street_Player_Work.blend"), compress=True)
tri = lambda o: len(o.data.polygons)
log("done", "body", tri(body), "head", max(tri(h) for _, h, _ in heads), "hair", max(tri(h) for _, h, _ in hairs), "bones", len(NAMES))
