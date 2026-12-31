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

body=b.data.objects['Stickman Body'];r=b.data.objects['Stickman']
selected=[v for g in islands(bm) if not all(bone(p)=='Head' or bone(p).startswith('Tongue') for p in g) for v in g]
bmesh.ops.delete(bm,geom=selected,context='VERTS')
bm.verts.layers.deform.remove(dv)
def attach(bm,label):
 for p in bm.verts:p.co=(p.co-V((0,-.048,1.056)))*.833+V((0,0,1.778))
 me=b.data.meshes.new(label);bm.to_mesh(me);bm.free()
 me.materials.append(b.data.materials['Atlas'])
 ob=b.data.objects.new(label,me);body.users_collection[0].objects.link(ob);ob.parent=r
 ob.vertex_groups.new(name='Head').add(list(range(len(me.vertices))),1,'REPLACE')
 ob.modifiers.new('Follow Head','ARMATURE').object=r
 print(label,len(me.loop_triangles))
 return ob
h=attach(bm,'Zombie Head')
lid=b.data.objects['Eyelid'];bm=bmesh.new();bm.from_mesh(lid.data);bm.transform(lid.matrix_world);bm.verts.layers.deform.remove(bm.verts.layers.deform.active)
l=attach(bm,'Lids')
for p in new:b.data.objects.remove(p,do_unlink=True)
bm=bmesh.new();bm.from_mesh(body.data);dv=bm.verts.layers.deform.active
bmesh.ops.delete(bm,geom=[v for v in bm.verts if body.vertex_groups['Head'].index in v[dv].keys()],context='VERTS')
bm.to_mesh(body.data);bm.free()
body.data.materials.pop(index=1)
sc.render.fps=30;sc.frame_set(1)
cam=sc.camera
def aim(pos,target,scale):
 cam.location=pos;cam.rotation_euler=(V(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
aim((3,-9,1.67),(0,0,1.01),2.35)
b.context.preferences.filepaths.save_version=0
sc.render.filepath='//Zombie.png'
sc.use_preview_range=True;sc.frame_preview_start=1;sc.frame_preview_end=75
b.context.view_layer.objects.active=h;h.select_set(True)
b.ops.file.pack_all()
b.ops.wm.save_as_mainfile(filepath=str(out/'ZombieHead.blend'))
sc.cycles.samples=5
def shot(n,w,h):
 sc.render.resolution_x=w;sc.render.resolution_y=h;sc.render.filepath=str(out/(n+'.png'));b.ops.render.render(write_still=True)
shot('Full',440,660)
aim((0,-5,1.85),(0,0,1.694),.867)
shot('Close',610,610)

