"""Phase 2 spike character: a procedural, rigged, low-poly humanoid with
idle / run / kick actions, exported as glTF (.glb).

Run headless (source of truth for the export):
  blender --background --factory-startup --python tools/blender/make_spike_character.py -- <out.glb>

Units: 1 Blender unit = 1 m. Blender is +Z up, character faces -Y.
The glTF exporter converts to +Y up (glTF convention), so the character faces +Z in glTF.
Everything here is original and generated from code (no external assets).

Contact metadata for the kick is written as a custom property on the action
(gltf "extras") and mirrored in the spike's data file:
  kick: contact_frame=16 (30 fps), contact_bone=foot.R
"""
import math
import sys

import bpy
from mathutils import Vector

FPS = 30
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "character.glb"

# ---------------------------------------------------------------- scene reset
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = FPS
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1.0

# ---------------------------------------------------------------- skeleton
# name: (head, tail, parent); heights for a 1.80 m player
BONES = {
    "hips":        ((0, 0, 0.95), (0, 0, 1.10), None),
    "spine":       ((0, 0, 1.10), (0, 0, 1.30), "hips"),
    "chest":       ((0, 0, 1.30), (0, 0, 1.48), "spine"),
    "neck":        ((0, 0, 1.48), (0, 0, 1.58), "chest"),
    "head":        ((0, 0, 1.58), (0, 0, 1.80), "neck"),
    "upper_arm.L": ((0.20, 0, 1.45), (0.20, 0, 1.17), "chest"),
    "forearm.L":   ((0.20, 0, 1.17), (0.20, 0, 0.92), "upper_arm.L"),
    "upper_arm.R": ((-0.20, 0, 1.45), (-0.20, 0, 1.17), "chest"),
    "forearm.R":   ((-0.20, 0, 1.17), (-0.20, 0, 0.92), "upper_arm.R"),
    "thigh.L":     ((0.10, 0, 0.95), (0.10, 0, 0.52), "hips"),
    "shin.L":      ((0.10, 0, 0.52), (0.10, 0, 0.08), "thigh.L"),
    "foot.L":      ((0.10, 0, 0.08), (0.10, -0.16, 0.03), "shin.L"),
    "thigh.R":     ((-0.10, 0, 0.95), (-0.10, 0, 0.52), "hips"),
    "shin.R":      ((-0.10, 0, 0.52), (-0.10, 0, 0.08), "thigh.R"),
    "foot.R":      ((-0.10, 0, 0.08), (-0.10, -0.16, 0.03), "shin.R"),
}
# limb thickness (radius) per bone for the mesh
RADIUS = {"hips": 0.15, "spine": 0.14, "chest": 0.17, "neck": 0.05, "head": 0.10,
          "upper_arm": 0.05, "forearm": 0.04, "thigh": 0.08, "shin": 0.06, "foot": 0.05}

arm_data = bpy.data.armatures.new("PlayerRig")
rig = bpy.data.objects.new("PlayerRig", arm_data)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for name, (head, tail, parent) in BONES.items():
    eb = arm_data.edit_bones.new(name)
    eb.head, eb.tail = Vector(head), Vector(tail)
    eb.roll = 0.0
    if parent:
        eb.parent = arm_data.edit_bones[parent]
        eb.use_connect = Vector(head) == arm_data.edit_bones[parent].tail
bpy.ops.object.mode_set(mode="OBJECT")

# ---------------------------------------------------------------- mesh (rigid skinned segments)
parts = []
for name, (head, tail, _) in BONES.items():
    h, t = Vector(head), Vector(tail)
    length = (t - h).length
    r = RADIUS[name.split(".")[0]]
    if name == "head":
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.11,
                                             location=(h + t) / 2)
    else:
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=r, depth=length,
                                            location=(h + t) / 2)
        obj = bpy.context.active_object
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((t - h).normalized())
    obj = bpy.context.active_object
    vg = obj.vertex_groups.new(name=name)
    vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    parts.append(obj)

bpy.ops.object.select_all(action="DESELECT")
for p in parts:
    p.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
body = bpy.context.active_object
body.name = "PlayerBody"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

mat = bpy.data.materials.new("Kit_Placeholder")
mat.diffuse_color = (0.85, 0.35, 0.10, 1.0)  # original placeholder colour
body.data.materials.append(mat)

body.parent = rig
mod = body.modifiers.new("Armature", "ARMATURE")
mod.object = rig

# ---------------------------------------------------------------- animation helpers
for pb in rig.pose.bones:
    pb.rotation_mode = "XYZ"


def new_action(name, frames, loop):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    act["loop"] = loop
    act["frame_count"] = frames
    rig.animation_data_create()
    rig.animation_data.action = act
    for pb in rig.pose.bones:
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
    return act


def key(frame, rot=None, loc=None):
    """rot: {bone: (x_deg, y_deg, z_deg)} in bone-local space; loc: {bone: (x,y,z)}"""
    for pb in rig.pose.bones:
        r = (rot or {}).get(pb.name, (0, 0, 0))
        pb.rotation_euler = tuple(math.radians(a) for a in r)
        pb.keyframe_insert("rotation_euler", frame=frame)
        l = (loc or {}).get(pb.name, (0, 0, 0))
        pb.location = l
        pb.keyframe_insert("location", frame=frame)


# Bone-local X rotation swings a limb forward/back. Legs point down (-Z), so a
# positive X rotation moves the foot toward -Y (forward, the facing direction).
# ---------------------------------------------------------------- idle (loop, 60 frames)
new_action("idle", 60, True)
for f, breath in ((0, 0.0), (30, 1.0), (60, 0.0)):
    key(f, rot={"chest": (-2 * breath, 0, 0), "upper_arm.L": (0, 0, -8), "upper_arm.R": (0, 0, 8),
                "forearm.L": (10, 0, 0), "forearm.R": (10, 0, 0)},
        loc={"hips": (0, 0, -0.005 * breath)})

# ---------------------------------------------------------------- run (loop, 20 frames = 0.667 s cycle)
new_action("run", 20, True)
for f in (0, 5, 10, 15, 20):
    phase = (f / 20.0) * 2 * math.pi
    s = math.sin(phase)
    c = math.cos(phase)
    key(f, rot={
        "thigh.L": (40 * s, 0, 0), "thigh.R": (-40 * s, 0, 0),
        "shin.L": (-(45 + 35 * c), 0, 0), "shin.R": (-(45 - 35 * c), 0, 0),
        "upper_arm.L": (-35 * s, 0, -6), "upper_arm.R": (35 * s, 0, 6),
        "forearm.L": (60, 0, 0), "forearm.R": (60, 0, 0),
        "spine": (8, 0, 0), "chest": (0, 6 * s, 0),
    }, loc={"hips": (0, 0, 0.03 * abs(c) - 0.04)})

# ---------------------------------------------------------------- kick (one-shot, 30 frames, contact at 16)
act = new_action("kick", 30, False)
act["contact_frame"] = 16
act["contact_bone"] = "foot.R"
act["contact_offset_m"] = [-0.10, -0.25, 0.11]  # ideal ball centre relative to root at contact (Blender axes)
poses = {
    0:  {"thigh.R": (0, 0, 0), "shin.R": (0, 0, 0)},
    8:  {"thigh.R": (-35, 0, 0), "shin.R": (-80, 0, 0), "upper_arm.L": (-30, 0, -25), "upper_arm.R": (25, 0, 15),
         "spine": (-6, 0, 0), "thigh.L": (10, 0, 0), "shin.L": (-15, 0, 0)},
    16: {"thigh.R": (35, 0, 0), "shin.R": (-10, 0, 0), "upper_arm.L": (30, 0, -30), "upper_arm.R": (-20, 0, 20),
         "spine": (10, 0, 0), "thigh.L": (5, 0, 0), "shin.L": (-10, 0, 0)},
    22: {"thigh.R": (60, 0, 0), "shin.R": (-5, 0, 0), "upper_arm.L": (20, 0, -15), "spine": (12, 0, 0)},
    30: {},
}
for f, rot in poses.items():
    key(f, rot=rot)

rig.animation_data.action = None

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action="SELECT")
if OUT.lower().endswith(".fbx"):
    # Unity path: FBX, 1 unit = 1 m, Y up / -Z forward conversion done by the exporter.
    bpy.ops.export_scene.fbx(
        filepath=OUT,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
    )
    print(f"EXPORTED {OUT}")
    raise SystemExit(0)
bpy.ops.export_scene.gltf(
    filepath=OUT,
    export_format="GLB",
    use_selection=True,
    export_yup=True,
    export_apply=True,
    export_animations=True,
    export_animation_mode="ACTIONS",
    export_extras=True,
    export_force_sampling=True,
)
print(f"EXPORTED {OUT}")
