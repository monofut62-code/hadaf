"""Run in Blender with MPFB 2 installed: an athletic man of its own shape, his points, weights and faces.   blender -b -P tools/people/body.py -- h1.blend h1.npz"""
import bpy,sys,numpy as np
from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.targetservice import TargetService
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
d=TargetService.get_default_macro_info_dict(); print("MACRO",d)
d.update(gender=1.0,age=0.5,muscle=0.72,weight=0.48,height=0.55,proportions=0.7)
h=HumanService.create_human(mask_helpers=False,detailed_helpers=True,extra_vertex_groups=True,feet_on_ground=True,scale=0.1,macro_detail_dict=d)
rig=HumanService.add_builtin_rig(h,"mixamo")
v=len(h.data.vertices); print("MESH",v,len(h.data.polygons),[ (g.name) for g in h.vertex_groups][:400])
for b in rig.data.bones: print("B",b.name,[round(x,3) for x in b.head_local],[round(x,3) for x in b.tail_local])
bpy.ops.wm.save_as_mainfile(filepath=sys.argv[-2])
h=[o for o in bpy.data.objects if o.type=="MESH"][0]
dg=bpy.context.evaluated_depsgraph_get()
if h.data.shape_keys:
    n=len(h.data.vertices); kb=h.data.shape_keys.key_blocks; base=np.array([v.co[:] for v in kb[0].data]); p=base.copy()
    for k in kb[1:]: p+=k.value*(np.array([v.co[:] for v in k.data])-base)
else: p=np.array([v.co[:] for v in h.data.vertices])
gn=[g.name for g in h.vertex_groups]; W=np.zeros((len(p),len(gn)),np.float32)
for v in h.data.vertices:
    for g in v.groups: W[v.index,g.group]=g.weight
f=[list(q.vertices) for q in h.data.polygons]; f4=np.array([q+[-1]*(4-len(q)) for q in f])
np.savez(sys.argv[-1],p=p,W=W,names=np.array(gn),f=f4); print("DUMP",p.shape,f4.shape,h.matrix_world)
