import bpy as b, math, bmesh
from mathutils import Vector as V
from pathlib import Path
out=Path(__file__).parent
sc=b.context.scene
sc.use_preview_range=False;sc.frame_set(0)
rig=b.data.objects['Stickman'];body=b.data.objects['Stickman Body']
b.ops.object.select_all(action='DESELECT')
body.select_set(True);b.context.view_layer.objects.active=body
rig.data.pose_position='REST'
skin=body.modifiers['Skin'];skin.use_deform_preserve_volume=False
body.modifiers.remove(body.modifiers['Articulation'])
skin.show_viewport=False
body.modifiers.remove(body.modifiers['Polish'])
for label in ['Joint contours']:
 b.ops.object.modifier_apply(modifier=label)
skin.show_viewport=True
body.vertex_groups.remove(body.vertex_groups['Joint easing'])
import numpy as np
vs=body.data.vertices
w=np.zeros((len(vs),len(body.vertex_groups)))
fac=np.zeros((len(vs),1))
for p in vs:
 for g0 in p.groups:w[p.index,g0.group]=g0.weight
 x,y,z=p.co*470;h=964-z
 if 245<h<374 and abs(x)<105:fac[p.index]=.77
 if 615<h<785 and abs(x)<92:fac[p.index]=.55
a,c=np.array([e.vertices[:] for e in body.data.edges]).T
for _ in range(5):
 tmp=np.zeros_like(w);np.add.at(tmp,c,w[a]);np.add.at(tmp,a,w[c])
 w=w*(1-fac)+fac*tmp/np.maximum(.001,tmp.sum(axis=1)[:,None])
for i in np.flatnonzero(fac):
 for k,t in enumerate(w[i]):
  if t>0:body.vertex_groups[k].add([int(i)],float(t),'REPLACE')
b.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4)
b.ops.object.vertex_group_normalize_all(lock_active=False)
b.data.objects.remove(b.data.objects['Stickman Face'],do_unlink=True)
bm=bmesh.new();bm.from_mesh(body.data)
bm.verts.ensure_lookup_table()
edges=[]
for off in (0,762):
 for seq,step,indices in [(list(range(458,714,16)),16,[2,6,10,14]),(list(range(715,1003,24))+list(range(1196,1003,-24)),24,range(1,24,2))]:
  for k in indices:
   vs=[bm.verts[off+i+(23-k if i>=1004 else k)] for i in seq]
   for v1,v2 in zip(vs,vs[1:]):
    e=bm.edges.get((v1,v2))
    assert e,(v1.index,v2.index)
    edges.append(e)
bmesh.ops.dissolve_edges(bm,edges=edges,use_verts=True,use_face_split=False)
assert all(e.is_manifold for e in bm.edges)
g=body.vertex_groups.new(name='Head').index
deform=bm.verts.layers.deform.verify()
def add(p):
 v=bm.verts.new(V(p)/470);v[deform][g]=1;return v
from math import sin,cos,pi,sqrt
verts=bmesh.ops.create_uvsphere(bm,u_segments=28,v_segments=18,radius=112.5/470)['verts']
for v in verts:v.co.z+=833/470;v[deform][g]=1
for side in [-1,1]:
 for i in range(17):
  t=.002+.996*i/16;x=side*(18+54*t);h=33-36*t+6*sin(pi*t);r=9.06*sin(pi*t)**1.11
  row=[add((x,-sqrt(113.55**2-x*x-(h+dy)**2),833-h-dy)) for dy in [-r,r]]
  if i:
   vs=prev+row[::-1];f=bm.faces.new(vs if side>0 else vs[::-1]);f.material_index=1
  prev=row
for f in bm.faces:f.smooth=True
bmesh.ops.triangulate(bm,faces=list(bm.faces))
body.data.materials.append(b.data.materials['Light'])
bm.to_mesh(body.data);bm.free();body.data.update()
me=body.data
col=me.color_attributes.new(name='Eye',type='BYTE_COLOR',domain='CORNER')
for p in me.polygons:
 for k in p.loop_indices:col.data[k].color=(1,1,1,1) if p.material_index else (0,0,0,1)
print('Mobile',len(me.vertices),len(me.polygons),len(rig.data.bones),max(len(v.groups) for v in me.vertices),flush=True)
rig.data.pose_position='POSE'
for tr in rig.animation_data.nla_tracks:
 a=tr.strips[0].action;a.name=tr.name;tr.strips[0].name=tr.name
sc.frame_set(77)
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(out/'StickmanMobile.blend'))
body.data.materials.pop(index=1)
rig.select_set(True)
b.ops.export_scene.fbx(filepath=str(out/'Stickman.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_simplify_factor=.25,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',colors_type='LINEAR',use_custom_props=False)

