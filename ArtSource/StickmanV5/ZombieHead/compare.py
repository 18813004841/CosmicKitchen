import bpy as b,bmesh
from pathlib import Path
from mathutils import Vector as V
out=Path(__file__).parent;s=b.context.scene
head=b.data.objects['Zombie Head']
bm=bmesh.new();bm.from_mesh(head.data)
seen=set();eyes=[]
for p in bm.verts:
 if p in seen:continue
 queue=[p];seen.add(p)
 for v in queue:
  for e in v.link_edges:
   q=e.other_vert(v)
   if q not in seen:queue.append(q);seen.add(q)
 if len(queue)==128:eyes.extend(queue)
assert len(eyes)==256
m=b.data.materials.new("Ice eyes");m.use_nodes=True
p=m.node_tree.nodes.get('Principled BSDF').inputs
p['Base Color'].default_value=(.02,.29,.66,1)
p['Emission Color'].default_value=(.06,.49,1,1);p['Emission Strength'].default_value=3.2
head.data.materials.append(m)
for v in eyes:
 for f in v.link_faces:f.material_index=1
bm.to_mesh(head.data);bm.free()
s.render.filepath='//Blue.png'
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(out/'ZombieBlue.blend'))
s.cycles.samples=9
cam=s.camera
s.render.resolution_x=1120;s.render.resolution_y=620
dg=b.context.evaluated_depsgraph_get()
for label in ['Stickman Body','Zombie Head','Lids']:
 ob=b.data.objects[label]
 me=b.data.meshes.new_from_object(ob.evaluated_get(dg))
 ob.hide_render=True
 for sign in (-1,1):
  copy=b.data.objects.new(label+str(sign),me.copy());s.collection.objects.link(copy)
  copy.location.x=sign*.402;copy.rotation_euler.z=-sign*.30
  if sign==-1 and label=='Zombie Head':copy.data.materials[1]=copy.data.materials[0]
cam.location=(0,-7,1.84);cam.rotation_euler=(V((0,0,1.691))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=1.678
s.render.filepath=str(out/'Compare.png');b.ops.render.render(write_still=True)
