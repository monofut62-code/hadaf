"""M4: build the first Hadaf player from the third-party originals (never modifies them).

Usage (from the repository root):
  blender.exe -b --factory-startup -P tools/blender/m4_build_player.py -- <repo root>

Reads  third_party/m4/*/original/...   (read-only originals)
Writes art/m4-player/Hadaf_Player_Work.blend, art/m4-player/export/Hadaf_Player_Ref.fbx,
       art/m4-player/build_report.json, captures/m4/build/*.png

Stages
  A  body: x0.1 scale and upright rotation from the file, feet on the ground, uniform scale to 1.79 m,
     bundled action / camera / light dropped, delivered skin texture linked
  B  weights: CMU vertex groups renamed and merged to Mixamo names, max 4 influences, normalized
  C  rig: a 65-bone skeleton with Y Bot's names and hierarchy, placed on the body's own joints
     (mapped bones keep the CMU pivots, so the original skinning is unchanged)
  D  kit: seller's mannequin used as a cage: kit bound to it (Surface Deform), mannequin projected onto
     the body posed into the kit's A-pose, inside points pushed out, weights transferred from the body,
     then un-posed to the T-pose rest by inverse skinning; UDIM tile 1002 shifted to 0-1
  E  hidden body faces removed (conservative), original boots and short hair made from the body surface
  F  one skinned mesh, export, re-import check, pose tests (clothing penetration) and renders
"""
import bpy, bmesh, sys, os, json, math
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
TP = os.path.join(ROOT, "third_party", "m4")
BODY_FBX = os.path.join(TP, "braingapps-male-base/original/source/Hombre_Base.fbx")
SKIN_TEX = os.path.join(TP, "braingapps-male-base/original/textures/young_lightskinned_male_diffuse.png")
EYE_TEX = os.path.join(TP, "braingapps-male-base/original/textures/brown_eye.png")
KIT = os.path.join(TP, "paradoox-soccer-outfit-kit-01/original")
YBOT = os.path.join(TP, "mixamo/original/Characters/Y Bot.fbx")
OUT = os.path.join(ROOT, "art", "m4-player")
CAP = os.path.join(ROOT, "captures", "m4", "build")
os.makedirs(os.path.join(OUT, "export"), exist_ok=True)
os.makedirs(CAP, exist_ok=True)

TARGET_HEIGHT = 1.79       # m; kit mannequin 1.791 m, Y Bot 1.805 m
P = "mixamorig:"
R = {}                     # build report


def log(*a):
    print("HADAF_BUILD", *a, flush=True)


# ---------------------------------------------------------------- helpers
def imp(path):
    before = set(bpy.data.objects)
    bpy.ops.wm.fbx_import(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def update():
    bpy.context.view_layer.update()


def tri_count(o):
    me = o.data
    me.calc_loop_triangles()
    return len(me.loop_triangles)


def remove(objs):
    alive = set(bpy.data.objects)
    for o in list(objs):
        if o in alive:
            bpy.data.objects.remove(o, do_unlink=True)


def link(o):
    bpy.context.scene.collection.objects.link(o)


def apply_mod(o, name):
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
        bpy.ops.object.modifier_apply(modifier=name)


def bake_transform(o):
    """Move the object's transform into its mesh; object ends at identity with no parent."""
    m = o.matrix_world.copy()
    o.parent = None
    o.data.transform(m)
    if m.determinant() < 0:
        o.data.flip_normals()
    o.matrix_world = Matrix.Identity(4)


def get_weights(o):
    names = [g.name for g in o.vertex_groups]
    W = [dict() for _ in o.data.vertices]
    for v in o.data.vertices:
        for ge in v.groups:
            if ge.weight > 0:
                n = names[ge.group]
                W[v.index][n] = W[v.index].get(n, 0.0) + ge.weight
    return W


def set_weights(o, W, limit=4):
    """Replace all groups. Keeps the `limit` largest influences per vertex and normalizes."""
    o.vertex_groups.clear()
    names = sorted({n for w in W for n in w})
    g = {n: o.vertex_groups.new(name=n) for n in names}
    over = unweighted = 0
    for i, w in enumerate(W):
        items = sorted(w.items(), key=lambda t: -t[1])
        if len(items) > limit:
            over += 1
            items = items[:limit]
        s = sum(x for _, x in items)
        if s <= 0:
            unweighted += 1
            continue
        for n, x in items:
            g[n].add([i], x / s, 'REPLACE')
    return over, unweighted


def weight_stats(o):
    W = get_weights(o)
    counts = [len(w) for w in W]
    sums = [sum(w.values()) for w in W]
    return {"max_influences": max(counts), "unweighted": counts.count(0),
            "not_normalized": sum(1 for s in sums if s and abs(s - 1) > 1e-3)}


def static_copy(o, name):
    """Evaluated (deformed) copy of a mesh object, with its vertex groups."""
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    c = bpy.data.objects.new(name, me)
    link(c)
    c.matrix_world = o.matrix_world.copy()
    if len(c.vertex_groups) == 0:
        for gname in [g.name for g in o.vertex_groups]:
            c.vertex_groups.new(name=gname)
    return c


def bvh_of(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    verts, polys = [], []
    for o in objs:
        e = o.evaluated_get(dg)
        me = e.to_mesh()
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in me.vertices]
        polys += [[base + i for i in p.vertices] for p in me.polygons]
        e.to_mesh_clear()
    return BVHTree.FromPolygons(verts, polys)


def eval_coords(o):
    dg = bpy.context.evaluated_depsgraph_get()
    e = o.evaluated_get(dg)
    me = e.to_mesh()
    co = [o.matrix_world @ v.co for v in me.vertices]
    e.to_mesh_clear()
    return co


def inside_count(coords, bvh, tol=0.002):
    """Points more than `tol` behind the nearest surface of `bvh` (signed by the face normal)."""
    n = 0
    deepest = 0.0
    for p in coords:
        loc, nor, idx, dist = bvh.find_nearest(p)
        if loc is None:
            continue
        d = (p - loc).dot(nor)
        if d < -tol:
            n += 1
            deepest = max(deepest, -d)
    return n, round(deepest, 4)


def islands(me):
    """Face islands of a mesh: list of vertex-index sets."""
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    seen, out = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, verts = [f], set()
        seen.add(f.index)
        while stack:
            g = stack.pop()
            verts.update(v.index for v in g.verts)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index); stack.append(h)
        out.append(verts)
    bm.free()
    return out


def mark_layers(o, bvh):
    """The kit is made of double panels: an outer island and an inner island with reversed winding.
    Stores int attribute 'kit_outer' (1 outer, 0 inner) by comparing each island's normals with the body's."""
    me = o.data
    a = me.attributes.get("kit_outer") or me.attributes.new("kit_outer", 'INT', 'POINT')
    n_out = 0
    for isl in islands(me):
        score = 0.0
        for i in list(isl)[::7] or list(isl):
            v = me.vertices[i]
            loc, nor, idx, d = bvh.find_nearest(v.co)
            if loc is not None:
                score += v.normal.dot(nor)
        flag = 1 if score >= 0 else 0
        n_out += flag
        for i in isl:
            a.data[i].value = flag
    return n_out


def clearance_push(o, bvh, c_out=0.005, c_in=0.003):
    """Moves every kit vertex to at least c_out (outer layer) / c_in (inner layer) outside the body surface."""
    me = o.data
    lay = me.attributes["kit_outer"].data
    moved = 0
    for v in me.vertices:
        loc, nor, idx, d = bvh.find_nearest(v.co)
        if loc is None:
            continue
        c = c_out if lay[v.index].value else c_in
        sd = (v.co - loc).dot(nor)
        if sd < c:
            v.co = v.co + nor * (c - sd)
            moved += 1
    me.update()
    return moved


def outer_clearance(coords, flags, bvh, tol=0.0005, reach=0.02):
    """Outer-layer kit points closer than tol to the body surface or behind it (skin may show through).
    Points with no body surface within `reach` are skipped (over removed body faces nothing can show)."""
    n = 0
    deepest = 0.0
    for p, f in zip(coords, flags):
        if not f:
            continue
        loc, nor, idx, d = bvh.find_nearest(p, reach)
        if loc is None:
            continue
        sd = (p - loc).dot(nor)
        if sd < tol:
            n += 1
            deepest = max(deepest, -sd)
    return n, round(deepest, 4)


def outer_bvh(objs_or_coords, faces=None):
    """BVH of the outer-layer kit faces only (their normals point away from the body)."""
    if faces is not None:
        return BVHTree.FromPolygons(objs_or_coords, faces)
    verts, polys = [], []
    for o in objs_or_coords:
        me = o.data
        fl = me.attributes["kit_outer"].data
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in me.vertices]
        polys += [[base + i for i in f.vertices] for f in me.polygons if all(fl[i].value for i in f.vertices)]
    return BVHTree.FromPolygons(verts, polys)


def skin_outside(skin_coords, kit_outer, reach=0.02, tol=0.0):
    """Skin points in front of the clothes' outer surface (within `reach` of it): skin showing through."""
    n = 0
    worst = 0.0
    for p in skin_coords:
        loc, nor, idx, d = kit_outer.find_nearest(p, reach)
        if loc is None:
            continue
        sd = (p - loc).dot(nor)
        if sd > tol:
            n += 1
            worst = max(worst, sd)
    return n, round(worst, 4)


def flat_texture(name, rgb):
    """Small solid-colour PNG so engines and the texture view show the colour (team tint comes later)."""
    path = os.path.join(OUT, "textures", name + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new(name, 8, 8)
    img.pixels = [*rgb, 1.0] * 64
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    return path


def principled(mat):
    mat.use_nodes = True
    return next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')


def tex_node(mat, path, colorspace="sRGB"):
    nt = mat.node_tree
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(path, check_existing=True)
    t.image.colorspace_settings.name = colorspace
    return t


def setup_material(mat, name, base=None, normal=None, rough=None, metal=None, color=None, roughness=0.6):
    """Clean principled material. Image nodes for the maps given, flat values otherwise."""
    mat.name = name
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    b = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(b.outputs["BSDF"], out.inputs["Surface"])
    b.inputs["Roughness"].default_value = roughness
    if color:
        b.inputs["Base Color"].default_value = (*color, 1)
    if base:
        nt.links.new(tex_node(mat, base).outputs["Color"], b.inputs["Base Color"])
    if rough:
        nt.links.new(tex_node(mat, rough, "Non-Color").outputs["Color"], b.inputs["Roughness"])
    if metal:
        nt.links.new(tex_node(mat, metal, "Non-Color").outputs["Color"], b.inputs["Metallic"])
    if normal:
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tex_node(mat, normal, "Non-Color").outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    if hasattr(mat, "surface_render_method"):
        mat.surface_render_method = 'DITHERED'
    return mat


# ---------------------------------------------------------------- render
sc = None
cam = None


def setup_render():
    global sc, cam
    sc = bpy.context.scene
    cd = bpy.data.cameras.new("HadafCam")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("HadafCam", cd)
    link(cam)
    sc.camera = cam
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.resolution_x = sc.render.resolution_y = 1000
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'


def shot(name, visible, view="front", center=(0, 0, 0.92), scale=2.2, xray=False):
    for o in bpy.data.objects:
        if o.type in ('MESH',):
            o.hide_render = o not in visible
    cam.data.ortho_scale = scale
    cx, cy, cz = center
    if view == "front":
        cam.location = (cx, cy - 6, cz); cam.rotation_euler = (math.radians(90), 0, 0)
    elif view == "side":
        cam.location = (cx + 6, cy, cz); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    elif view == "back":
        cam.location = (cx, cy + 6, cz); cam.rotation_euler = (math.radians(90), 0, math.radians(180))
    elif view == "three_quarter":
        cam.location = (cx + 4.2, cy - 4.2, cz + 0.6)
        cam.rotation_euler = (math.radians(84), 0, math.radians(45))
    sc.display.shading.show_xray = xray
    sc.render.filepath = os.path.join(CAP, name)
    bpy.ops.render.render(write_still=True)


# ================================================================ A: body
bpy.ops.wm.read_factory_settings(use_empty=True)
setup_render()
src = imp(BODY_FBX)
src_arm = next(o for o in src if o.type == 'ARMATURE')
_extra = [o for o in src if o.type in ('CAMERA', 'LIGHT')]
src = [o for o in src if o not in _extra]
remove(_extra)
if src_arm.animation_data:
    src_arm.animation_data.action = None          # bundled 221-frame action also moves the armature object
src_arm.data.pose_position = 'REST'
C = Matrix.Scale(0.1, 4) @ Matrix.Rotation(math.radians(-90), 4, 'X')   # from the inspection (P2)
for o in src:
    if o.parent is None:
        o.matrix_world = C @ o.matrix_world
update()
src_body = next(o for o in src if o.type == 'MESH' and o.name.startswith("male_muscle"))
src_eyes = next(o for o in src if o.type == 'MESH' and o.name.startswith("low-poly"))
zs = [(src_body.matrix_world @ v.co).z for v in src_body.data.vertices]
k = TARGET_HEIGHT / (max(zs) - min(zs))
G = Matrix.Scale(k, 4) @ Matrix.Translation((0, 0, -min(zs)))
R["body_height_as_imported_after_upright_m"] = round(max(zs) - min(zs), 4)
R["body_uniform_scale"] = round(k, 5)

parts = {}
for key, o in (("Body", src_body), ("Eyes", src_eyes)):
    me = o.data.copy()
    me.transform(G @ o.matrix_world)
    if (G @ o.matrix_world).determinant() < 0:
        me.flip_normals()
    n = bpy.data.objects.new(key, me)
    link(n)
    if len(n.vertex_groups) == 0:
        for gname in [g.name for g in o.vertex_groups]:
            n.vertex_groups.new(name=gname)
    parts[key] = n
J = {b.name: G @ src_arm.matrix_world @ b.head_local for b in src_arm.data.bones}
JT = {b.name: G @ src_arm.matrix_world @ b.tail_local for b in src_arm.data.bones}
bz = [v.co.z for v in parts["Body"].data.vertices]
R["body_height_m"] = round(max(bz) - min(bz), 4)
R["body_min_z_m"] = round(min(bz), 4)
R["body_tris"] = tri_count(parts["Body"])
R["eyes_tris"] = tri_count(parts["Eyes"])
R["cmu_joints"] = {n: [round(c, 4) for c in v] for n, v in J.items()}
remove(src)
setup_material(parts["Body"].data.materials[0], "Skin", base=SKIN_TEX, roughness=0.55)
setup_material(parts["Eyes"].data.materials[0], "Eyes", base=EYE_TEX, roughness=0.2)
log("A body", R["body_height_m"], "scale", R["body_uniform_scale"])

# ================================================================ B: weights
MAP = {"Hips": "Hips", "LHipJoint": "Hips", "RHipJoint": "Hips", "LowerBack": "Spine", "Spine": "Spine1",
       "Spine1": "Spine2", "Neck": "Neck", "Neck1": "Neck", "Head": "Head", "Head_end": "Head"}
for S, s in (("Left", "L"), ("Right", "R")):
    MAP.update({S + "Shoulder": S + "Shoulder", S + "Arm": S + "Arm", S + "ForeArm": S + "ForeArm",
                S + "Hand": S + "Hand", S + "FingerBase": S + "HandMiddle1",
                S + "HandFinger1": S + "HandMiddle2", S + "HandFinger1_end": S + "HandMiddle2",
                s + "Thumb": S + "HandThumb1", s + "Thumb_end": S + "HandThumb1",
                S + "UpLeg": S + "UpLeg", S + "Leg": S + "Leg", S + "Foot": S + "Foot",
                S + "ToeBase": S + "ToeBase", S + "ToeBase_end": S + "ToeBase"})
R["weights_before"] = {k2: weight_stats(parts[k2]) for k2 in parts}
for key in ("Body", "Eyes"):
    W = get_weights(parts[key])
    unknown = sorted({n for w in W for n in w if n not in MAP})
    assert not unknown, unknown
    W2 = []
    for w in W:
        d = {}
        for n, x in w.items():
            d[P + MAP[n]] = d.get(P + MAP[n], 0.0) + x
        W2.append(d)
    over, unw = set_weights(parts[key], W2)
    R.setdefault("weights_limited_to_4", {})[key] = over
R["weights_after"] = {k2: weight_stats(parts[k2]) for k2 in parts}
log("B weights", R["weights_limited_to_4"], R["weights_after"])

# ================================================================ C: rig
yb = imp(YBOT)
ya = next(o for o in yb if o.type == 'ARMATURE')
ya.data.pose_position = 'REST'
update()
Y = {b.name[len(P):]: ya.matrix_world @ b.head_local for b in ya.data.bones}
YT = {b.name[len(P):]: ya.matrix_world @ b.tail_local for b in ya.data.bones}
YPAR = {b.name[len(P):]: (b.parent.name[len(P):] if b.parent else None) for b in ya.data.bones}
ORDER = [b.name[len(P):] for b in ya.data.bones]          # parents before children
R["ybot_bones"] = len(ORDER)
remove(yb)

B = {"Hips": J["Hips"], "Spine": J["LowerBack"], "Spine1": J["Spine"], "Spine2": J["Spine1"],
     "Neck": J["Neck"], "Head": J["Head"]}
top = max(v.co.z for v in parts["Body"].data.vertices)
B["HeadTop_End"] = Vector((J["Head"].x, J["Head"].y, top))


def frame(o, xp):
    x = (xp - o).normalized()
    y = Vector((0, 0, 1)).cross(x).normalized()
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


for S, s in (("Left", "L"), ("Right", "R")):
    for n in ("Shoulder", "Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase"):
        B[S + n] = J[S + n]
    B[S + "Toe_End"] = JT[S + "ToeBase"] if (S + "ToeBase_end") not in J else J[S + "ToeBase_end"]
    O, m1 = J[S + "Hand"], J[S + "FingerBase"]
    Oy, ym1 = Y[S + "Hand"], Y[S + "HandMiddle1"]
    Rb, Ry = frame(O, m1), frame(Oy, ym1)
    sc_f = (m1 - O).length / (ym1 - Oy).length
    for n in ORDER:
        if n.startswith(S + "Hand") and n != S + "Hand":
            B[n] = O + Rb @ (sc_f * (Ry.transposed() @ (Y[n] - Oy)))
    B[S + "HandMiddle1"] = J[S + "FingerBase"]
    B[S + "HandMiddle2"] = J[S + "HandFinger1"]
    B[S + "HandThumb1"] = J[s + "Thumb"]
missing = [n for n in ORDER if n not in B]
assert not missing, missing

MAIN_CHILD = {"Hips": "Spine", "Spine2": "Neck", "LeftHand": "LeftHandMiddle1", "RightHand": "RightHandMiddle1"}
children = {}
for n in ORDER:
    if YPAR[n]:
        children.setdefault(YPAR[n], []).append(n)

rig_data = bpy.data.armatures.new("Hadaf_Rig")
rig = bpy.data.objects.new("Hadaf_Player_Rig", rig_data)
link(rig)
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = {}
for n in ORDER:
    e = rig_data.edit_bones.new(P + n)
    e.head = B[n]
    ch = MAIN_CHILD.get(n) or (children[n][0] if len(children.get(n, [])) == 1 else None)
    if ch:
        tail = B[ch]
    else:   # leaf: keep Y Bot's leaf direction and length, scaled to the body
        d = (YT[n] - Y[n])
        tail = B[n] + d * k * (1 if d.length > 1e-4 else 0) if d.length > 1e-4 else B[n] + Vector((0, 0, 0.03))
    if (tail - e.head).length < 1e-3:
        tail = e.head + Vector((0, 0, 0.02))
    e.tail = tail
    e.roll = 0.0
    if YPAR[n]:
        e.parent = eb[YPAR[n]]
    e.use_connect = False
    eb[n] = e
bpy.ops.object.mode_set(mode='OBJECT')
R["rig_bones"] = len(rig_data.bones)
for key in ("Body", "Eyes"):
    o = parts[key]
    o.parent = rig
    m = o.modifiers.new("Armature", 'ARMATURE')
    m.object = rig
    m.use_deform_preserve_volume = False
    missing_g = [g.name for g in o.vertex_groups if g.name not in rig_data.bones]
    assert not missing_g, missing_g
update()
log("C rig", R["rig_bones"])


def pb(n):
    return rig.pose.bones[P + n]


def rot_world(n, axis, deg):
    p = pb(n)
    h = rig.matrix_world @ p.head
    p.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h) @ p.matrix
    update()


def aim(n, d):
    p = pb(n)
    cur = (p.tail - p.head).normalized()
    q = cur.rotation_difference(d.normalized()).to_matrix().to_4x4()
    h = p.head.copy()
    p.matrix = Matrix.Translation(h) @ q @ Matrix.Translation(-h) @ p.matrix
    update()


def rest_pose():
    for p in rig.pose.bones:
        p.matrix_basis = Matrix.Identity(4)
    update()


# rig check: a pose must deform the body exactly as before only through mapped pivots; quick render
shot("C_body_rest_front.png", [parts["Body"], parts["Eyes"]])

# ================================================================ D: kit
kit = imp(os.path.join(KIT, "Soccer_Outfit_Kit_01.fbx"))
for o in kit:
    if o.type == 'MESH':
        bake_transform(o)
shirt = next(o for o in kit if o.type == 'MESH' and o.name.startswith("Soccer_Outfit_Kit_01"))
shorts = next(o for o in kit if o.type == 'MESH' and o.name == "Mesh")
manq = next(o for o in kit if o.type == 'MESH' and o.name.startswith("G2M"))
_extra = [o for o in kit if o not in (shirt, shorts, manq)]
remove(_extra)
shirt.name, shorts.name, manq.name = "Shirt", "ShortsSocks", "FitMannequin"
R["kit_tris"] = {"shirt": tri_count(shirt), "shorts_socks": tri_count(shorts), "mannequin_not_shipped": tri_count(manq)}


def band_centroid(coords, z0, z1):
    pts = [c for c in coords if z0 <= c.z <= z1 and abs(c.x) < 0.2]
    return sum(pts, Vector()) / len(pts)


mc = band_centroid([v.co for v in manq.data.vertices], 1.0, 1.3)
bc = band_centroid([v.co for v in parts["Body"].data.vertices], 1.0, 1.3)
shift = Vector((bc.x - mc.x, bc.y - mc.y, 0))
for o in (shirt, shorts, manq):
    o.data.transform(Matrix.Translation(shift))
R["kit_xy_shift_m"] = [round(shift.x, 4), round(shift.y, 4)]

# A-pose of the mannequin: arm directions by principal axes
M = np.array([v.co[:] for v in manq.data.vertices])


def principal(pts):
    c = pts.mean(axis=0)
    u, s_, vt = np.linalg.svd(pts - c, full_matrices=False)
    return c, vt[0]


armpts = M[(M[:, 0] > 0.25) & (M[:, 2] > 0.6)]
c0, ax = principal(armpts)
if ax[0] < 0:
    ax = -ax
t = (armpts - c0) @ ax
L = t.max() - t.min()
up_pts = armpts[(t > t.min() + 0.05 * L) & (t < t.min() + 0.40 * L)]
fo_pts = armpts[(t > t.min() + 0.50 * L) & (t < t.min() + 0.78 * L)]
d_up = principal(up_pts)[1]
d_fo = principal(fo_pts)[1]
d_up = d_up if d_up[0] > 0 else -d_up
d_fo = d_fo if d_fo[0] > 0 else -d_fo
R["mannequin_upper_arm_deg_below_horizontal"] = round(math.degrees(math.atan2(-d_up[2], math.hypot(d_up[0], d_up[1]))), 2)
R["mannequin_forearm_deg_below_horizontal"] = round(math.degrees(math.atan2(-d_fo[2], math.hypot(d_fo[0], d_fo[1]))), 2)
ank = M[(M[:, 2] > 0.08) & (M[:, 2] < 0.14) & (M[:, 0] > 0)]
body_np = np.array([v.co[:] for v in parts["Body"].data.vertices])
bank = body_np[(body_np[:, 2] > 0.08) & (body_np[:, 2] < 0.14) & (body_np[:, 0] > 0)]
R["ankle_x_mannequin_vs_body_m"] = [round(float(ank[:, 0].mean()), 4), round(float(bank[:, 0].mean()), 4)]


def apose():
    for S, sg in (("Left", 1), ("Right", -1)):
        aim(S + "Arm", Vector((sg * d_up[0], d_up[1], d_up[2])))
        aim(S + "ForeArm", Vector((sg * d_fo[0], d_fo[1], d_fo[2])))
    dx = float(ank[:, 0].mean() - bank[:, 0].mean())
    hip = pb("LeftUpLeg").head
    ang = math.degrees(math.atan2(dx, hip.z - float(ank[:, 2].mean())))
    rot_world("LeftUpLeg", 'Y', -ang)
    rot_world("RightUpLeg", 'Y', ang)
    return ang


R["leg_spread_adjust_deg"] = round(apose(), 2)
body_posed = static_copy(parts["Body"], "BodyPosed")
shot("D_apose_vs_mannequin.png", [body_posed, manq], xray=True)

# cage fit
for o in (shirt, shorts):
    m = o.modifiers.new("SD", 'SURFACE_DEFORM')
    m.target = manq
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]):
        bpy.ops.object.surfacedeform_bind(modifier="SD")
    bpy.context.evaluated_depsgraph_get().update()
    o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    R.setdefault("surface_deform_bound", {})[o.name] = bool(m.is_bound)
# project each mannequin point along its own normal (both ways, max 5 cm): near the armpit the nearest
# point would often be on the torso instead of the arm and tear the sleeves
sw = manq.modifiers.new("SW", 'SHRINKWRAP')
sw.target = body_posed
sw.wrap_method = 'PROJECT'
sw.use_negative_direction = True
sw.use_positive_direction = True
sw.project_limit = 0.05
apply_mod(manq, "SW")
for o in (shirt, shorts):
    apply_mod(o, "SD")
bvh_posed = bvh_of([body_posed])
R["kit_inside_body_after_cage_fit"] = {o.name: inside_count([v.co for v in o.data.vertices], bvh_posed) for o in (shirt, shorts)}
R["kit_outer_islands"] = {o.name: mark_layers(o, bvh_posed) for o in (shirt, shorts)}
R["kit_outer_within_0_5mm_before_clearance"] = {o.name: outer_clearance([v.co for v in o.data.vertices], [a.value for a in o.data.attributes["kit_outer"].data], bvh_posed) for o in (shirt, shorts)}
for _ in range(2):
    R.setdefault("kit_clearance_moved", []).append({o.name: clearance_push(o, bvh_posed) for o in (shirt, shorts)})
R["kit_outer_within_0_5mm_after_clearance"] = {o.name: outer_clearance([v.co for v in o.data.vertices], [a.value for a in o.data.attributes["kit_outer"].data], bvh_posed) for o in (shirt, shorts)}
R["skin_outside_kit_apose"] = skin_outside([v.co for v in body_posed.data.vertices], outer_bvh([shirt, shorts]))
R["kit_inside_body_after_push_out"] = {o.name: inside_count([v.co for v in o.data.vertices], bvh_posed) for o in (shirt, shorts)}
shot("D_kit_on_apose_front.png", [body_posed, shirt, shorts, parts["Eyes"]])
shot("D_kit_on_apose_side.png", [body_posed, shirt, shorts, parts["Eyes"]], view="side")

# weights from the posed body
for o in (shirt, shorts):
    for gname in [g.name for g in body_posed.vertex_groups]:
        o.vertex_groups.new(name=gname)
    m = o.modifiers.new("DT", 'DATA_TRANSFER')
    m.object = body_posed
    m.use_vert_data = True
    m.data_types_verts = {'VGROUP_WEIGHTS'}
    m.vert_mapping = 'POLYINTERP_NEAREST'
    m.layers_vgroup_select_src = 'ALL'
    m.layers_vgroup_select_dst = 'NAME'
    apply_mod(o, "DT")
    set_weights(o, [w for w in get_weights(o)])

# inverse skinning: A-pose -> rest (T-pose)
D = {p.name: (rig.matrix_world @ p.matrix @ p.bone.matrix_local.inverted() @ rig.matrix_world.inverted()) for p in rig.pose.bones}
err = 0.0
for o in (shirt, shorts):
    W = get_weights(o)
    posed = [v.co.copy() for v in o.data.vertices]
    for v, w in zip(o.data.vertices, W):
        Mx = Matrix(((0, 0, 0, 0),) * 4)
        for n, x in w.items():
            Mx = Mx + D[n] * x
        v.co = Mx.inverted() @ v.co
    o.data.update()
    o.parent = rig
    a = o.modifiers.new("Armature", 'ARMATURE')
    a.object = rig
    a.use_deform_preserve_volume = False
    update()
    back = eval_coords(o)
    err = max(err, max((p - q).length for p, q in zip(posed, back)))
R["unpose_roundtrip_max_error_m"] = err
rest_pose()
# weights of skin and cloth differ slightly, so check the clearance again in the rest pose
bvh_rest = bvh_of([parts["Body"]])
R["kit_clearance_moved_rest"] = {o.name: clearance_push(o, bvh_rest) for o in (shirt, shorts)}
R["skin_outside_kit_rest"] = skin_outside([v.co for v in parts["Body"].data.vertices], outer_bvh([shirt, shorts]))
remove([body_posed, manq])

# UDIM tile 1002 -> 0-1
uv = shorts.data.uv_layers.active.data
us = [l.uv.x for l in uv]
R["shorts_uv_u_range_before"] = [round(min(us), 4), round(max(us), 4)]
for l in uv:
    l.uv.x -= 1.0
setup_material(shirt.data.materials[0], "Shirt", base=f"{KIT}/Soccer_Outfit_Kit_01_1001_bcolor.png",
               normal=f"{KIT}/Soccer_Outfit_Kit_01_1001_norm.png", rough=f"{KIT}/Soccer_Outfit_Kit_01_1001_rough.png",
               metal=f"{KIT}/Soccer_Outfit_Kit_01_1001_matal.png")
setup_material(shorts.data.materials[0], "ShortsSocks", base=f"{KIT}/Soccer_Outfit_Kit_01_1002_bcolor.png",
               normal=f"{KIT}/Soccer_Outfit_Kit_01_1002_norm.png", rough=f"{KIT}/Soccer_Outfit_Kit_01_1002_rough.png",
               metal=f"{KIT}/Soccer_Outfit_Kit_01_1002_matal.png")
log("D kit", R["kit_inside_body_after_cage_fit"], R["kit_outer_within_0_5mm_before_clearance"], R["kit_outer_within_0_5mm_after_clearance"], "unpose err", err)
log("D skin outside kit (A-pose, rest)", R["skin_outside_kit_apose"], R["skin_outside_kit_rest"], R["kit_clearance_moved_rest"])
if os.environ.get("HADAF_STOP") == "D":
    raise SystemExit(0)

# ================================================================ E: hidden faces, boots, hair
body = parts["Body"]
body_full = static_copy(body, "Body_Full_Ref")      # kept for tests, never exported
body_full.parent = rig
bf_arm = body_full.modifiers.new("Armature", 'ARMATURE'); bf_arm.object = rig
bf_arm.use_deform_preserve_volume = False

# boots and hair start as copies of body regions (same UVs, same weights)
def region_copy(name, keep_vertex):
    o = static_copy(body, name)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    kill = [f for f in bm.faces if not all(keep_vertex(v.co) for v in f.verts)]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bm.to_mesh(o.data)
    bm.free()
    o.parent = rig
    a = o.modifiers.new("Armature", 'ARMATURE'); a.object = rig
    a.use_deform_preserve_volume = False
    return o


ankle_z = (J["LeftFoot"].z + J["RightFoot"].z) / 2
COLLAR = ankle_z + 0.035
def loft_boot(pts, name):
    """Original boot: lofted rounded-box sections along the foot (heel to toe) that wrap every point
    of the foot and sock below the collar, flat sole on the ground. No toes, ~1k tris."""
    P_ = np.array(pts)
    y0, y1 = P_[:, 1].min(), P_[:, 1].max()          # toe tip (-Y) .. heel (+Y)
    steps = 22
    ys = np.linspace(y0, y1, steps)
    half = (y1 - y0) / (steps - 1) * 1.5
    prof = []
    for y in ys:
        sl = P_[np.abs(P_[:, 1] - y) <= half]
        prof.append((sl[:, 0].min(), sl[:, 0].max(), sl[:, 2].max()))
    prof = np.array(prof)
    sm = prof.copy()                                   # light smoothing of the profile
    for i in range(1, steps - 1):
        sm[i] = 0.25 * prof[i - 1] + 0.5 * prof[i] + 0.25 * prof[i + 1]
    sm[:, 2] = np.maximum(sm[:, 2], prof[:, 2])        # never lower than the foot
    m = 0.007                                          # shell thickness over foot and sock
    N = 24
    verts, faces, rings = [], [], []
    def ring(cx, a, h, y):
        r = []
        for j in range(N):
            t = 2 * math.pi * j / N
            c, s_ = math.cos(t), math.sin(t)
            x = cx + a * math.copysign(abs(c) ** (2 / 3.0), c)
            z = h / 2 + h / 2 * math.copysign(abs(s_) ** (2 / 3.0), s_)
            r.append(len(verts)); verts.append((x, y, max(z, 0.0)))
        rings.append(r)
    tip = [(0.55, 0.004 - m), (0.85, 0.0015 - m * 0.4)]   # rounded toe cap (scale, y offset)
    cx0, a0, h0 = (sm[0][0] + sm[0][1]) / 2, (sm[0][1] - sm[0][0]) / 2 + m, sm[0][2] + m
    for sc_, dy in tip:
        ring(cx0, a0 * sc_, h0 * (0.5 + 0.5 * sc_), ys[0] - dy - m * 0.6)
    for i, y in enumerate(ys):
        xmin, xmax, zmax = sm[i]
        ring((xmin + xmax) / 2, (xmax - xmin) / 2 + m, zmax + m, y)
    cxe, ae, he = (sm[-1][0] + sm[-1][1]) / 2, (sm[-1][1] - sm[-1][0]) / 2 + m, sm[-1][2] + m
    ring(cxe, ae * 0.8, he, ys[-1] + m * 1.2)
    for r0, r1 in zip(rings, rings[1:]):
        for j in range(N):
            faces.append((r0[j], r0[(j + 1) % N], r1[(j + 1) % N], r1[j]))
    for r, flip in ((rings[0], True), (rings[-1], False)):   # caps
        cidx = len(verts)
        verts.append(tuple(sum(verts[i][k] for i in r) / N for k in range(3)))
        for j in range(N):
            f = (r[j], r[(j + 1) % N], cidx)
            faces.append(f[::-1] if flip else f)
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    bm_ = bmesh.new(); bm_.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm_, faces=bm_.faces)
    bm_.to_mesh(me); bm_.free()
    o = bpy.data.objects.new(name, me)
    link(o)
    uvl = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            co_ = me.vertices[me.loops[li].vertex_index].co
            uvl.data[li].uv = (0.5 + math.atan2(co_.x - cx0, co_.z - h0 / 2) / (2 * math.pi), (co_.y - y0) / (y1 - y0))
    return o


foot_pts = [v.co.copy() for v in body.data.vertices if v.co.z < COLLAR] + \
           [v.co.copy() for v in shorts.data.vertices if v.co.z < COLLAR]
boot_parts = [loft_boot([p_[:] for p_ in foot_pts if (p_.x > 0) == side], "Boot" + ("L" if side else "R"))
              for side in (True, False)]
bpy.ops.object.select_all(action='DESELECT')
for o in boot_parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = boot_parts[0]
bpy.ops.object.join()
boots = boot_parts[0]
boots.name = "Boots"
for gname in [g.name for g in body_full.vertex_groups]:
    boots.vertex_groups.new(name=gname)
m = boots.modifiers.new("DT", 'DATA_TRANSFER')
m.object = body_full
m.use_vert_data = True
m.data_types_verts = {'VGROUP_WEIGHTS'}
m.vert_mapping = 'POLYINTERP_NEAREST'
m.layers_vgroup_select_src = 'ALL'
m.layers_vgroup_select_dst = 'NAME'
apply_mod(boots, "DT")
set_weights(boots, get_weights(boots))
boots.parent = rig
a_ = boots.modifiers.new("Armature", 'ARMATURE'); a_.object = rig
a_.use_deform_preserve_volume = False
boots.data.materials.clear()
boots.data.materials.append(setup_material(bpy.data.materials.new("Boots"), "Boots", base=flat_texture("boots_basecolor", (0.05, 0.05, 0.06)), roughness=0.4))

eye_z = sum((v.co.z for v in parts["Eyes"].data.vertices), 0.0) / len(parts["Eyes"].data.vertices)
hc = J["Head"]
R["eye_z_m"] = round(eye_z, 4)


def hair_ok(c):
    dx, dy = c.x - hc.x, c.y - hc.y
    th = math.atan2(abs(dx), -dy)                    # 0 = face side (-Y), pi = back
    line = eye_z + 0.02125 + 0.0625 * math.cos(th) - 0.00875 * math.cos(2 * th)
    return c.z > line


hair = region_copy("Hair", hair_ok)
bm = bmesh.new(); bm.from_mesh(hair.data); bm.normal_update()
head_bvh = bvh_of([body_full])
bnd = [v for v in bm.verts if v.is_boundary]
for v in bm.verts:
    if not v.is_boundary:
        v.co += v.normal * 0.0035
nb = {v: [e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in bnd}
for _ in range(10):                                         # straighten the hairline along the scalp
    new = {v: v.co * 0.5 + sum((u.co for u in nb[v]), Vector()) * (0.5 / max(1, len(nb[v]))) for v in bnd}
    for v, c in new.items():
        loc, nor, idx, d = head_bvh.find_nearest(c)
        v.co = loc + nor * 0.0015
bm.to_mesh(hair.data); bm.free()
hair.data.materials.clear()
hair.data.materials.append(setup_material(bpy.data.materials.new("Hair"), "Hair", base=flat_texture("hair_basecolor", (0.035, 0.025, 0.018)), roughness=0.7))

# hidden body faces: vertex covered if a ray along its normal hits the clothes or boots within 8 cm,
# skipped near shoulders/arms/neck (sleeve and collar move apart from the skin), then 3 rings kept
cover = bvh_of([shirt, shorts, boots])
W = get_weights(body)
KEEP_BONES = ("Arm", "Shoulder", "Neck", "Head")
covered = set()
for v, w in zip(body.data.vertices, W):
    if sum(x for n, x in w.items() if any(b in n for b in KEEP_BONES)) > 0.15:
        continue
    hit = cover.ray_cast(v.co + v.normal * 0.0005, v.normal, 0.08)
    if hit[0] is not None:
        covered.add(v.index)
adj = {i: set() for i in range(len(body.data.vertices))}
for e in body.data.edges:
    a, b = e.vertices
    adj[a].add(b); adj[b].add(a)
for _ in range(3):
    covered = {i for i in covered if adj[i] <= covered}
bm = bmesh.new(); bm.from_mesh(body.data); bm.verts.ensure_lookup_table()
kill = [f for f in bm.faces if all(v.index in covered for v in f.verts)]
kill_ids = {f.index for f in kill}
kill += [f for f in bm.faces if f.index not in kill_ids and all(v.co.z < COLLAR - 0.01 for v in f.verts)]   # foot inside the boot
R["body_faces_removed"] = len(kill)
bmesh.ops.delete(bm, geom=kill, context='FACES')
bm.to_mesh(body.data); bm.free()
R["body_tris_after_hidden_removal"] = tri_count(body)
bm = bmesh.new(); bm.from_mesh(shorts.data)                 # sock feet inside the boots
kill = [f for f in bm.faces if all(v.co.z < COLLAR - 0.015 for v in f.verts)]
R["sock_faces_removed_inside_boots"] = len(kill)
bmesh.ops.delete(bm, geom=kill, context='FACES')
bm.to_mesh(shorts.data); bm.free()
R["boots_tris"] = tri_count(boots)
R["hair_tris"] = tri_count(hair)
log("E", R["body_faces_removed"], R["boots_tris"], R["hair_tris"])

# ================================================================ F: join, export, tests
for o in (body, parts["Eyes"], shirt, shorts, boots, hair):
    if o.data.uv_layers:
        o.data.uv_layers.active.name = "UVMap"
    while len(o.data.uv_layers) > 1:
        o.data.uv_layers.remove(o.data.uv_layers[1])
    for m in list(o.modifiers):
        if m.type != 'ARMATURE':
            o.modifiers.remove(m)
bpy.ops.object.select_all(action='DESELECT')
for o in (body, parts["Eyes"], shirt, shorts, boots, hair):
    o.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
player = body
player.name = player.data.name = "Hadaf_Player"
over, unw = set_weights(player, get_weights(player))
R["final"] = {"tris": tri_count(player), "verts": len(player.data.vertices),
              "materials": [m.name for m in player.data.materials], "bones": len(rig.data.bones),
              "weights": weight_stats(player), "weights_trimmed_at_join": over}
for p in player.data.polygons:
    p.use_smooth = True
# vertex colour tag for engine-side tests (no shader reads it):
#   R = 1 on the clothes' outer layer, G = part id / 8 (0 skin, 1 eyes, 2 shirt, 3 shorts+socks, 4 boots, 5 hair)
part_of = [0] * len(player.data.vertices)
for poly in player.data.polygons:
    for vi in poly.vertices:
        part_of[vi] = poly.material_index
kit_outer_attr = player.data.attributes["kit_outer"].data
tag = player.data.color_attributes.new("HadafTag", 'BYTE_COLOR', 'POINT')
for i, d in enumerate(tag.data):
    d.color = (float(kit_outer_attr[i].value), part_of[i] / 8.0, 0.0, 1.0)
player.data.color_attributes.active_color = tag
player.data.color_attributes.render_color_index = player.data.color_attributes.find("HadafTag")
R["vertex_tag"] = {"outer_kit_vertices": sum(a.value for a in kit_outer_attr), "materials_order": [m.name for m in player.data.materials]}
log("F final", R["final"])

shot("F_rest_front.png", [player])
shot("F_rest_side.png", [player], view="side")
shot("F_rest_back.png", [player], view="back")
shot("F_rest_3q.png", [player], view="three_quarter", scale=2.4)
shot("F_head.png", [player], view="three_quarter", center=(0, 0, 1.62), scale=0.45)
shot("F_feet.png", [player], view="three_quarter", center=(0, 0, 0.12), scale=0.6)

# save the work file (relative texture paths) before tests change the pose
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Hadaf_Player_Work.blend"), relative_remap=True, compress=True)

# export: armature + one skinned mesh
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True); player.select_set(True)
bpy.context.view_layer.objects.active = rig
fbx = os.path.join(OUT, "export", "Hadaf_Player_Ref.fbx")
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'},
                         use_mesh_modifiers=False, mesh_smooth_type='FACE', add_leaf_bones=False,
                         bake_anim=False, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         path_mode='RELATIVE', use_armature_deform_only=False, colors_type='LINEAR')
R["fbx_bytes"] = os.path.getsize(fbx)

# pose tests: kit vertices behind the full (uncut) body surface
mi = {m.name: i for i, m in enumerate(player.data.materials)}
kit_idx = sorted({v for p in player.data.polygons if p.material_index in (mi["Shirt"], mi["ShortsSocks"]) for v in p.vertices})
outer_flag = [a.value for a in player.data.attributes["kit_outer"].data]
skin_idx = sorted({v for p in player.data.polygons if p.material_index == mi["Skin"] for v in p.vertices})
outer_faces = [list(p.vertices) for p in player.data.polygons
               if p.material_index in (mi["Shirt"], mi["ShortsSocks"]) and all(outer_flag[i] for i in p.vertices)]
boot_idx = sorted({v for p in player.data.polygons if p.material_index == mi["Boots"] for v in p.vertices})
POSES = {
    "rest_tpose": [],
    "apose": "apose",
    "arms_up_60": [("LeftArm", 'Y', -60), ("RightArm", 'Y', 60)],
    "arms_down_75": [("LeftArm", 'Y', 75), ("RightArm", 'Y', -75)],
    "run_stride": [("LeftArm", 'Y', 70), ("RightArm", 'Y', -70), ("LeftUpLeg", 'X', -55), ("LeftLeg", 'X', 70),
                   ("RightUpLeg", 'X', 25), ("RightLeg", 'X', 20), ("Spine1", 'X', -10)],
    "kick_high": [("LeftArm", 'Y', 60), ("RightArm", 'Y', -60), ("RightUpLeg", 'X', -85), ("RightLeg", 'X', 15),
                  ("Spine", 'X', 12)],
    "crouch": [("LeftArm", 'Y', 70), ("RightArm", 'Y', -70), ("LeftUpLeg", 'X', -90), ("RightUpLeg", 'X', -90),
               ("LeftLeg", 'X', 110), ("RightLeg", 'X', 110), ("Spine", 'X', -20)],
    "twist_bend": [("LeftArm", 'Y', 70), ("RightArm", 'Y', -70), ("Spine1", 'Z', 30), ("Spine", 'X', -30)],
}
tests = {}
for name, ops in POSES.items():
    rest_pose()
    if ops == "apose":
        apose()
    else:
        for n, axis, deg in ops:
            rot_world(n, axis, deg)
    full = eval_coords(body_full)
    bvh = BVHTree.FromPolygons(full, [list(p.vertices) for p in body_full.data.polygons])
    co = eval_coords(player)
    n_in, deep = inside_count([co[i] for i in kit_idx], bvh)
    o_full = outer_clearance([co[i] for i in kit_idx], [outer_flag[i] for i in kit_idx], bvh)
    o_cut = skin_outside([co[i] for i in skin_idx], BVHTree.FromPolygons(co, outer_faces))
    b_in, b_deep = inside_count([co[i] for i in boot_idx], bvh)
    tests[name] = {"kit_verts": len(kit_idx), "kit_inside_2mm": n_in, "kit_inside_pct": round(100 * n_in / len(kit_idx), 3),
                   "kit_deepest_m": deep, "boot_inside_2mm": b_in,
                   "kit_outer_touching_full_body": o_full[0], "rendered_skin_in_front_of_kit": o_cut[0],
                   "rendered_skin_in_front_of_kit_max_m": o_cut[1]}
    if name != "rest_tpose":
        shot(f"T_{name}_front.png", [player], view="front")
        shot(f"T_{name}_side.png", [player], view="side")
    log("T", name, tests[name])
R["pose_tests"] = tests
rest_pose()

# re-import check of the exported FBX in an empty scene
bpy.ops.wm.read_factory_settings(use_empty=True)
ro = imp(fbx)
ra = [o for o in ro if o.type == 'ARMATURE']
rm = [o for o in ro if o.type == 'MESH']
dg = bpy.context.evaluated_depsgraph_get()
zz = []
for o in rm:
    e = o.evaluated_get(dg); me = e.to_mesh()
    zz += [(o.matrix_world @ v.co).z for v in me.vertices]
    e.to_mesh_clear()
R["fbx_reimport"] = {"armatures": len(ra), "bones": len(ra[0].data.bones) if ra else 0, "meshes": len(rm),
                     "tris": sum(tri_count(o) for o in rm), "height_m": round(max(zz) - min(zz), 4),
                     "groups": len(rm[0].vertex_groups) if rm else 0}
with open(os.path.join(OUT, "build_report.json"), "w") as f:
    json.dump(R, f, indent=1, default=lambda x: list(x))
log("DONE", json.dumps(R["fbx_reimport"]))
