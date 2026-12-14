"""Read-only FBX inspection for M4 asset intake.

Usage (Blender 5.3, background):
  blender.exe -b --factory-startup -P tools/blender/inspect_fbx.py -- <out.json> <file1.fbx> [file2.fbx ...]

For each file: imports it into an empty scene (nothing is saved, the source is never written) and
records meshes (triangles, vertices, materials, UV layers, images, skin weights), armatures (bones,
names, rest pose of the arms), dimensions, and actions (frame range, fps, keyed bones, hips travel).
"""
import bpy, sys, json, math, os
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
out_path, files = argv[0], argv[1:]


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def do_import(path):
    if hasattr(bpy.ops.wm, "fbx_import"):
        try:
            bpy.ops.wm.fbx_import(filepath=path)
            return "wm.fbx_import"
        except Exception as e:  # fall back to the Python importer
            err = str(e)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True)
    return "import_scene.fbx"


def tris(me):
    me.calc_loop_triangles()
    return len(me.loop_triangles)


def angle_from_horizontal(v):
    flat = math.hypot(v.x, v.y)
    return math.degrees(math.atan2(v.z, flat))


def inspect_mesh(ob):
    me = ob.data
    arm_mods = [m for m in ob.modifiers if m.type == 'ARMATURE']
    groups = {g.index: g.name for g in ob.vertex_groups}
    unweighted, over4, maxinf, nonnorm = 0, 0, 0, 0
    for v in me.vertices:
        ws = [g.weight for g in v.groups if g.weight > 1e-5]
        n = len(ws)
        maxinf = max(maxinf, n)
        if n == 0: unweighted += 1
        if n > 4: over4 += 1
        if n and abs(sum(ws) - 1.0) > 0.01: nonnorm += 1
    imgs = set()
    for slot in ob.material_slots:
        m = slot.material
        if m and m.use_nodes and m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image:
                    imgs.add(os.path.basename(n.image.filepath) or n.image.name)
    uvmin, uvmax = [1e9, 1e9], [-1e9, -1e9]
    if me.uv_layers.active:
        for d in me.uv_layers.active.data:
            uvmin = [min(uvmin[0], d.uv.x), min(uvmin[1], d.uv.y)]
            uvmax = [max(uvmax[0], d.uv.x), max(uvmax[1], d.uv.y)]
    bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    return {
        "name": ob.name, "vertices": len(me.vertices), "triangles": tris(me), "faces": len(me.polygons),
        "materials": [s.material.name if s.material else None for s in ob.material_slots],
        "images": sorted(imgs), "uv_layers": [u.name for u in me.uv_layers],
        "uv_range": [round(x, 3) for x in uvmin + uvmax] if me.uv_layers.active else None,
        "armature_modifier": [m.object.name if m.object else None for m in arm_mods],
        "parent": ob.parent.name if ob.parent else None,
        "vertex_groups": len(groups), "unweighted_vertices": unweighted,
        "vertices_over_4_influences": over4, "max_influences": maxinf, "non_normalized_vertices": nonnorm,
        "shape_keys": len(me.shape_keys.key_blocks) if me.shape_keys else 0,
        "world_bbox_min": [round(min(v[i] for v in bb), 4) for i in range(3)],
        "world_bbox_max": [round(max(v[i] for v in bb), 4) for i in range(3)],
        "scale": [round(s, 4) for s in ob.matrix_world.to_scale()],
    }


def bone_world(arm, name, rest=True):
    if rest:
        b = arm.data.bones.get(name)
        return (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) if b else None
    pb = arm.pose.bones.get(name)
    return (arm.matrix_world @ pb.head, arm.matrix_world @ pb.tail) if pb else None


def find_bone(arm, *keys):
    for b in arm.data.bones:
        low = b.name.lower()
        if all(k in low for k in keys):
            return b.name
    return None


def inspect_armature(ob):
    bones = [b.name for b in ob.data.bones]
    roots = [b.name for b in ob.data.bones if b.parent is None]
    info = {"name": ob.name, "bones": len(bones), "roots": roots, "bone_names": bones,
            "scale": [round(s, 4) for s in ob.matrix_world.to_scale()]}
    la = find_bone(ob, "left", "arm") if not find_bone(ob, "leftarm") else find_bone(ob, "leftarm")
    lfa = find_bone(ob, "leftforearm") or find_bone(ob, "left", "fore")
    if la and lfa:
        a, b = bone_world(ob, la)[0], bone_world(ob, lfa)[0]
        info["left_upper_arm_angle_deg"] = round(angle_from_horizontal(b - a), 1)
        info["left_upper_arm_bones"] = [la, lfa]
        info["left_arm_head_world"] = [round(x, 3) for x in a]
        h = find_bone(ob, "head")
        if h: info["head_world_z"] = round(bone_world(ob, h)[0].z, 3)
    return info


def inspect_action(arm, act, fps):
    fr = act.frame_range
    keyed = set()
    for fc in getattr(act, "fcurves", []):
        p = fc.data_path
        if p.startswith('pose.bones["'):
            keyed.add(p.split('"')[1])
    # Blender 5 layered actions: walk channelbags if fcurves is empty
    if not keyed and hasattr(act, "layers"):
        for layer in act.layers:
            for strip in layer.strips:
                for cb in getattr(strip, "channelbags", []):
                    for fc in cb.fcurves:
                        p = fc.data_path
                        if p.startswith('pose.bones["'):
                            keyed.add(p.split('"')[1])
    res = {"name": act.name, "frame_start": fr[0], "frame_end": fr[1],
           "frames": int(round(fr[1] - fr[0])) + 1, "seconds": round((fr[1] - fr[0]) / fps, 3),
           "keyed_bones": len(keyed)}
    hips = find_bone(arm, "hips")
    if hips:
        arm.animation_data.action = act
        sc = bpy.context.scene
        pts = []
        n = 10
        for k in range(n + 1):
            f = fr[0] + (fr[1] - fr[0]) * k / n
            sc.frame_set(int(math.floor(f)), subframe=f - math.floor(f))
            pts.append((arm.matrix_world @ arm.pose.bones[hips].head).copy())
        d = pts[-1] - pts[0]
        res["hips_start"] = [round(x, 3) for x in pts[0]]
        res["hips_delta_xyz_m"] = [round(d.x, 3), round(d.y, 3), round(d.z, 3)]
        res["hips_travel_xy_m"] = round(math.hypot(d.x, d.y), 3)
        res["hips_travel_z_m"] = round(d.z, 3)
        res["hips_max_xy_from_start_m"] = round(max(math.hypot((p - pts[0]).x, (p - pts[0]).y) for p in pts), 3)
        res["hips_min_z_m"] = round(min(p.z for p in pts), 3)
    return res


results = []
for path in files:
    clear()
    entry = {"file": path}
    try:
        entry["importer"] = do_import(path)
        sc = bpy.context.scene
        fps = sc.render.fps / sc.render.fps_base
        entry["scene_fps"] = round(fps, 3)
        entry["unit_scale"] = sc.unit_settings.scale_length
        entry["meshes"] = [inspect_mesh(o) for o in sc.objects if o.type == 'MESH']
        arms = [o for o in sc.objects if o.type == 'ARMATURE']
        entry["armatures"] = [inspect_armature(o) for o in arms]
        entry["other_objects"] = [f"{o.name}:{o.type}" for o in sc.objects if o.type not in ('MESH', 'ARMATURE')]
        entry["actions"] = []
        if arms:
            a = arms[0]
            if a.animation_data is None:
                a.animation_data_create()
            for act in bpy.data.actions:
                entry["actions"].append(inspect_action(a, act, fps))
        entry["total_triangles"] = sum(m["triangles"] for m in entry["meshes"])
    except Exception as e:
        entry["error"] = repr(e)
    results.append(entry)
    print("INSPECTED", path, entry.get("error", "ok"))

with open(out_path, "w", encoding="utf-8") as f:
    json.dump(results, f, indent=1)
print("HADAF_INSPECT_DONE", len(results))
