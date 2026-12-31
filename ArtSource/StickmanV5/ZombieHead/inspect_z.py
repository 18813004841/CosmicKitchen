import bpy as b,bmesh
from mathutils import Vector as V
from pathlib import Path
out=Path(__file__).parent
sc=b.context.scene;sc.frame_set(0)
old=set(b.data.objects)
b.ops.import_scene.gltf(filepath=str(out/'Zombie.glb'))
new=set(b.data.objects)-old
for p in new:
 if p.type=='ARMATURE':p.data.pose_position='REST'
b.context.view_layer.update()
z=b.data.objects['Zombie']
bm=bmesh.new();bm.from_mesh(z.data);bm.transform(z.matrix_world)
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
def islands(bm):
 unseen=set(bm.verts)
 while unseen:
  queue=[unseen.pop()];group=set(queue)
  for p in queue:
   for e in p.link_edges:
    q=e.other_vert(p)
    if q in unseen:queue.append(q);group.add(q);unseen.remove(q)
  yield group
dv=bm.verts.layers.deform.active
def bone(p):return z.vertex_groups[max(p[dv].keys(),key=p[dv].get)].name

from collections import Counter
for g in sorted(islands(bm),key=len,reverse=True):
 if max(p.co.z for p in g)>.85:print(len(g),[tuple(round(f(a),3) for f in [min,max]) for a in zip(*(p.co for p in g))],Counter(bone(p) for p in g).most_common(4))
print(b.data.objects['Eyelid'].hide_render)

