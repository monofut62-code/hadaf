"""Run in Blender: the points, triangles, picture places and weights of our own player.   blender -b art/street-player/Street_Player_Work.blend -P tools/people/ours.py -- ours.npz"""
import bpy,sys,numpy as np
out={}
R=[o for o in bpy.data.objects if o.type=="ARMATURE"][0]
for n in ("Body",*(f"Head_{i}" for i in range(10))):
    o=bpy.data.objects[n]; me=o.data; me.calc_loop_triangles(); print(n,o.matrix_world.to_translation(),[u.name for u in me.uv_layers],[m.name for m in me.materials],[k for k in o.modifiers.keys()])
    out[n+"_p"]=np.array([v.co[:] for v in me.vertices]); out[n+"_t"]=np.array([t.vertices[:] for t in me.loop_triangles]); out[n+"_uv"]=np.array([[me.uv_layers[0].data[l].uv[:] for l in t.loops] for t in me.loop_triangles])
    g=[x.name for x in o.vertex_groups]; W=np.zeros((len(me.vertices),len(g)))
    for v in me.vertices:
        for x in v.groups: W[v.index,x.group]=x.weight
    out[n+"_W"]=W; out[n+"_g"]=np.array(g)
np.savez(sys.argv[-1],**out)
