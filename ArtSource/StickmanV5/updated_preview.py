import bpy as b
from pathlib import Path
from mathutils import Vector as V
out=Path(__file__).parent/'Variants'
data=[]
for name in ['Scout','Round','Ape','Titan']:
 b.ops.wm.open_mainfile(filepath=str(out/(name+'.blend')))
 sc=b.context.scene;sc.frame_set(1)
 o=b.data.objects['Stickman Body'];m=o.evaluated_get(b.context.evaluated_depsgraph_get()).data
 data.append((name,[v.co[:] for v in m.vertices],[p.vertices[:] for p in m.polygons],[p.material_index for p in m.polygons]))
o.hide_render=True
for (name,v,f,index),x in zip(data,[-2.14,-.96,.545,2.25]):
 me=b.data.meshes.new(name);me.from_pydata(v,[],f)
 for mat in o.data.materials:me.materials.append(mat)
 for p,k in zip(me.polygons,index):p.use_smooth=True;p.material_index=k
 obj=b.data.objects.new(name,me);sc.collection.objects.link(obj);obj.location.x=x
 obj.rotation_euler.z={'Ape':-.22,'Round':-.36,'Scout':.05,'Titan':-.085}[name]
cam=sc.camera;cam.location=(.25,-16,2.24);cam.rotation_euler=(V((.25,0,1.45))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=6.49
sc.render.resolution_x=1620;sc.render.resolution_y=868;sc.cycles.samples=10
sc.render.filepath=str(out/'Variants.png');b.ops.render.render(write_still=True)

import bpy as b
from pathlib import Path
from mathutils import Vector as V
out=Path(__file__).parent/'Variants'
data=[]
for name in ['Scout','Round','Ape','Titan']:
 b.ops.wm.open_mainfile(filepath=str(out/(name+'.blend')))
 sc=b.context.scene;sc.frame_set(124)
 o=b.data.objects['Stickman Body'];m=o.evaluated_get(b.context.evaluated_depsgraph_get()).data
 data.append((name,[v.co[:] for v in m.vertices],[p.vertices[:] for p in m.polygons],[p.material_index for p in m.polygons]))
o.hide_render=True
for (name,v,f,index),x in zip(data,[-2.14,-.96,.545,2.25]):
 me=b.data.meshes.new(name);me.from_pydata(v,[],f)
 for mat in o.data.materials:me.materials.append(mat)
 for p,k in zip(me.polygons,index):p.use_smooth=True;p.material_index=k
 obj=b.data.objects.new(name,me);sc.collection.objects.link(obj);obj.location.x=x
 obj.rotation_euler.z=-1.19 # {'Ape':-.22,'Round':-.36,'Scout':.05,'Titan':-.085}[name]
cam=sc.camera;cam.location=(.25,-16,2.24);cam.rotation_euler=(V((.25,0,1.45))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=6.49
sc.render.resolution_x=1620;sc.render.resolution_y=868;sc.cycles.samples=10
sc.render.filepath=str(out/'Running.png');b.ops.render.render(write_still=True)

