import bpy,numpy as np
from pathlib import Path
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
me=o.data
me.calc_loop_triangles()
uv=me.uv_layers.active.data
data=[[(*uv[i].uv[:],*me.vertices[me.loops[i].vertex_index].co[:]) for i in t.loops] for t in me.loop_triangles if t.material_index==0]
print('coat triangles',len(data))
Path('UserSettings/FurR06').mkdir(exist_ok=True)
np.asarray(data,dtype='<f4').tofile('UserSettings/FurR06/mesh.bin')

