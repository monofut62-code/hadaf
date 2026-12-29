"""Second half of man.py, run by Blender: puts the man on the skeleton of the rooftop players and writes the FBX.
  blender -b art/street-player/Street_Player_Work.blend -P tools/people/export.py -- MAN.npz OUT.fbx        (the .blend is only read)"""
import bpy, os, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from smooth import smooth
src, out = sys.argv[-2:]; d = np.load(src); rig = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]; groups = [str(g) for g in d["groups"]]
for o in [o for o in bpy.data.objects if o is not rig]: bpy.data.objects.remove(o)
def make(name, parts):
    P, F, U, W, n = [], [], [], [], 0
    for p, t, uv, w in parts:
        used = np.unique(t); new = np.full(len(p), -1); new[used] = np.arange(len(used)); P.append(p[used]); F.append(new[t] + n); U.append(uv); W.append(w[used]); n += len(used)
    P, F, U, W = map(np.concatenate, (P, F, U, W)); me = bpy.data.meshes.new(name); me.from_pydata(P.tolist(), [], F.tolist()); me.uv_layers.new(name="UV").data.foreach_set("uv", U.reshape(-1).astype(np.float32)); me.polygons.foreach_set("use_smooth", np.ones(len(F), bool)); me.materials.append(bpy.data.materials.new(name)); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = rig; o.modifiers.new("Armature", "ARMATURE").object = rig
    W = np.where(W < np.sort(W, 1)[:, -4:-3], 0, W); W = W / np.maximum(W.sum(1), 1e-6)[:, None]                                                                # four bones a point, as the game reads them
    for g, k in enumerate(groups):
        vg = o.vertex_groups.new(name=k)
        for i in np.nonzero(W[:, g] > .004)[0]: vg.add([int(i)], float(W[i, g]), "REPLACE")
    print("MADE", name, len(P), len(F), "unweighted", int((W.sum(1) < .5).sum()))
kit = smooth(d["kit_p"], d["kit_t"], d["kit_uv"], d["kit_w"], .00045); hp, ht, _, hw = smooth(d["head_p"], d["head_t"], np.zeros((len(d["head_t"]), 3, 2)), d["head_w"], .00030, 1)
ang = np.arctan2(hp[:, 0], -(hp[:, 1] - .02)) / (2 * np.pi) + .5; huv = np.stack([ang, (hp[:, 2] - 1.45) / .4], 1)[ht]
for name, limbs in (("Body_Keeper", "keeper_p"), ("Body_Field", "field_p")): make(name, [kit, smooth(d[limbs], d["limb_t"], d["limb_uv"], d["limb_w"], .00040)])
make("Head", [(hp, ht, huv, hw)])
bpy.ops.object.select_all(action="SELECT"); bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", add_leaf_bones=False, use_tspace=True, bake_anim=False, mesh_smooth_type="FACE")
