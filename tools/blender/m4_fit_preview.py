"""M4 intake: front/side preview renders of body, kit and Y Bot (read-only; nothing is saved to the sources).

Usage:
  blender.exe -b --factory-startup -P tools/blender/m4_fit_preview.py -- <Resources-M4 dir> <out dir>

Corrections applied in memory only, to see the assets as they would be used:
  body: rest pose (mesh lies along -Y in the file) rotated upright and scaled x0.1 (file node scale);
        delivered diffuse 'young_lightskinned_male_diffuse.png' assigned (the FBX names a missing 'middleage' file).
  kit:  as imported (cm -> m); UDIM tiles 1001/1002 base colour assigned per material.
Writes: lineup.png (Y Bot | body | kit mannequin), overlay_front.png / overlay_side.png (body + kit in x-ray),
        body_textured.png, kit_textured.png, and fit.json (heights and key points).
"""
import bpy, sys, os, json, math
from mathutils import Matrix, Vector

src, out = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(out, exist_ok=True)
BODY = os.path.join(src, "Fab/Male Character Base - Rigged/Male Character Base - Rigged-774321cc/male-character-base-rigged")
KIT = os.path.join(src, "Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01")
YBOT = os.path.join(src, "Mixamo/Characters/Y Bot.fbx")


def imp(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.wm.fbx_import(filepath=path)
    return [o for o in bpy.context.scene.objects if o not in before]


def world_bbox(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in objs:
        if o.type != 'MESH':
            continue
        e = o.evaluated_get(dg); me = e.to_mesh()
        pts += [o.matrix_world @ v.co for v in me.vertices]
        e.to_mesh_clear()
    return [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]


def set_image(mat, path):
    """Point the material's image nodes (or a new one) at the delivered file; drop the alpha link."""
    mat.use_nodes = True
    nt = mat.node_tree
    img = bpy.data.images.load(path, check_existing=True)
    texs = [n for n in nt.nodes if n.type == 'TEX_IMAGE']
    if not texs:
        texs = [nt.nodes.new("ShaderNodeTexImage")]
    for t in texs:
        t.image = img
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf:
        if not bsdf.inputs["Base Color"].is_linked:
            nt.links.new(texs[0].outputs["Color"], bsdf.inputs["Base Color"])
        for l in list(bsdf.inputs["Alpha"].links):     # the body FBX links alpha to a missing image
            nt.links.remove(l)
        bsdf.inputs["Alpha"].default_value = 1.0
    nt.nodes.active = texs[0]


bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
info = {}

# --- Y Bot
yb = imp(YBOT)
yarm = next(o for o in yb if o.type == 'ARMATURE')
for o in yb:
    if o.parent is None: o.location.x -= 1.6
bpy.context.view_layer.update()
ymin, ymax = world_bbox(yb); info["ybot_height_m"] = round(ymax[2] - ymin[2], 3)

# --- Body (rest pose, upright, x0.1)
bd = imp(os.path.join(BODY, "source/Hombre_Base.fbx"))
barm = next(o for o in bd if o.type == 'ARMATURE')
extra = [o for o in bd if o.type in ('CAMERA', 'LIGHT')]
bd = [o for o in bd if o not in extra]
for o in extra: bpy.data.objects.remove(o)
if barm.animation_data:                 # the bundled action also animates the armature object
    barm.animation_data.action = None
barm.data.pose_position = 'REST'
barm.matrix_world = Matrix.Scale(0.1, 4) @ Matrix.Rotation(math.radians(-90), 4, 'X') @ barm.matrix_world
bpy.context.view_layer.update()
bmin, bmax = world_bbox(bd)
barm.location.z -= bmin[2]           # feet on the ground
bpy.context.view_layer.update()
bmin, bmax = world_bbox(bd)
info["body_height_m"] = round(bmax[2] - bmin[2], 3)
info["body_bbox"] = [[round(x, 3) for x in bmin], [round(x, 3) for x in bmax]]
for n in ("Hips", "LeftArm", "LeftHand", "LeftUpLeg", "LeftFoot", "Head"):
    b = barm.data.bones.get(n)
    if b: info["body_" + n] = [round(x, 3) for x in barm.matrix_world @ b.head_local]
body = next(o for o in bd if o.name.startswith("male_muscle"))
set_image(body.active_material, os.path.join(BODY, "textures/young_lightskinned_male_diffuse.png"))
eyes = next((o for o in bd if o.name.startswith("low-poly")), None)
if eyes: set_image(eyes.active_material, os.path.join(BODY, "textures/brown_eye.png"))

# --- Kit (+ its mannequin) placed on the body
kt = imp(os.path.join(KIT, "Soccer_Outfit_Kit_01.fbx"))
kmin, kmax = world_bbox(kt)
info["kit_set_height_m"] = round(kmax[2] - kmin[2], 3)
for o in kt:
    m = o.active_material
    if not m: continue
    if o.name.startswith("Soccer_Outfit_Kit_01"):
        set_image(m, os.path.join(KIT, "Soccer_Outfit_Kit_01_1001_bcolor.png"))
    elif o.name == "Mesh":
        set_image(m, os.path.join(KIT, "Soccer_Outfit_Kit_01_1002_bcolor.png"))
manq = next(o for o in kt if o.name.startswith("G2M"))
mmin, mmax = world_bbox([manq]); info["kit_mannequin_height_m"] = round(mmax[2] - mmin[2], 3)
info["kit_mannequin_width_m"] = round(mmax[0] - mmin[0], 3)

# --- camera and render settings
cam_data = bpy.data.cameras.new("cam"); cam_data.type = 'ORTHO'; cam_data.ortho_scale = 2.4
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
sh = sc.display.shading
sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'


def shot(name, x, side=False, xray=False, hide=(), scale=2.4, width=1000):
    cam_data.ortho_scale = scale
    sc.render.resolution_x = width
    for o in sc.objects:
        o.hide_render = o in hide
    sh.show_xray = xray; sh.xray_alpha = 0.55
    if side:
        cam.location = (x + 6, 0, 1.0); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    else:
        cam.location = (x, -6, 1.0); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.render.filepath = os.path.join(out, name)
    bpy.ops.render.render(write_still=True)


# lineup: Y Bot at x=-1.6, body at 0, kit set moved to x=+1.6
for o in kt:
    if o.parent is None: o.location.x += 1.6
bpy.context.view_layer.update()
shot("lineup.png", 0, scale=5.4, width=2000)
shot("body_textured.png", 0, hide=set(yb) | set(kt))
# kit alone (textures), then kit over body
shot("kit_textured.png", 1.6, hide=set(yb) | set(bd) | {manq})
for o in kt:
    if o.parent is None: o.location.x -= 1.6
bpy.context.view_layer.update()
shot("overlay_front.png", 0, xray=True, hide=set(yb) | {manq})
shot("overlay_side.png", 0, side=True, xray=True, hide=set(yb) | {manq})
shot("mannequin_vs_body.png", 0, xray=True, hide=set(yb) | (set(kt) - {manq}))

with open(os.path.join(out, "fit.json"), "w") as f:
    json.dump(info, f, indent=1)
print("HADAF_FIT", json.dumps(info))
