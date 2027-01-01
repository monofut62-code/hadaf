"""Run in Blender: the older heads of hair, whose heights the new locks follow.   blender -b art/street-player/Street_Player_Work.blend -P tools/people/older_hair.py -- hair.npz"""
import bpy,sys,numpy as np
out={}
for i in range(10):
    o=bpy.data.objects[f"Hair_{i}"]; me=o.data; me.calc_loop_triangles(); M=np.array(o.matrix_world)
    out[f"p{i}"]=np.array([v.co[:] for v in me.vertices]); out[f"t{i}"]=np.array([t.vertices[:] for t in me.loop_triangles]); out[f"uv{i}"]=np.array([[me.uv_layers[0].data[l].uv[:] for l in t.loops] for t in me.loop_triangles])
    print(i,len(me.vertices),out[f"p{i}"].min(0).round(3),out[f"p{i}"].max(0).round(3),M[:3,3],[g.name for g in o.vertex_groups])
np.savez(sys.argv[-1],**out)
