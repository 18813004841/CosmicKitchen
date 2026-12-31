import bpy as b,math
from mathutils import Vector as V,Quaternion as Q
from pathlib import Path
out=Path(__file__).parent
sc=b.context.scene
sc.use_preview_range=False;sc.frame_set(0)
rig=b.data.objects['Stickman'];body=b.data.objects['Stickman Body'];face=b.data.objects['Stickman Face']
rig.animation_data_clear()
for p in rig.pose.bones:
 p.matrix_basis.identity()
 p.rotation_mode='QUATERNION'
 p.rotation_quaternion=Q()
 p.location=(0,0,0)
 if p.name.startswith('Arm'):
  R=p.bone.matrix_local.to_quaternion()
  p.rotation_quaternion=R.inverted()@Q((0,1,0),(.44 if p.name.endswith('.L') else -.44))@R
b.context.view_layer.update()
dg=b.context.evaluated_depsgraph_get()
for o in (body,face):
 if o==body:o.modifiers['Polish'].levels=2
b.context.view_layer.update()
def smooth(t):
 t=max(0,min(1,t));return t*t*(3-2*t)
def bell(t):return math.exp(-t*t)
def model(name,offset,leg,torso,head,waist,chest,limb,reach,stance,shoe,neck,angle):
 hip=1.009*leg;shoulder=hip+.417*torso
 for orig in (body,face):
  me=b.data.meshes.new_from_object(orig.evaluated_get(dg),preserve_all_data_layers=True,depsgraph=dg)
  ob=b.data.objects.new(name+(' Head' if orig==face else ' Body'),me);sc.collection.objects.link(ob)
  ob.location.x=offset;ob.rotation_euler.z=angle
  for v in me.vertices:
   x,y,z=v.co
   if orig==face:
    v.co=(x*head,y*head,(z-833/470)*head+shoulder+neck+.23936*head)
    continue
   a=abs(x);sign=1 if x>0 else -1
   weights={orig.vertex_groups[g.group].name.split('.')[0]:g.weight for g in v.groups}
   arm=weights.get('Arm',0)+weights.get('Forearm',0)
   if z>1.05:arm=max(arm,smooth((a-.086)/.055)*smooth((1.47-z)/.1))
   q=smooth((z-1.14)/.26)
   width=(waist+(chest-waist)*q)
   width+=.09*(chest-1)*bell((z-1.013)/.095)
   width=width+(limb-width)*smooth((z-1.45)/.059)
   ax=.045+(.151-.045)*min(1,max(0,(1.009-z)/.877))
   foot=smooth((.24-z)/.12)
   radius=limb*(1-foot)+shoe*foot
   legx=ax*(waist+(.151*stance-.151*waist)/.151*smooth((1.009-z)/.86))+(a-ax)*radius
   t=smooth((z-.922)/.13)
   bx=legx*(1-t)+a*width*t
   by=y*(radius*(1-t)+width*t)
   bz=hip+(z-1.009)*torso if z>1.009 else z*leg+(shoe-leg)*min(z,.132)*smooth((.68-z)/.54)
   if arm>.001:
    dx=a-.087;dz=z-1.426
    u=dx*.3386-dz*.9409;w=dx*.9409+dz*.3386
    thick=limb*(1+.085*(chest-1)*bell((u-.14)/.16))
    px=.087*chest+.3386*u*reach+.9409*w*thick
    pz=shoulder-.9409*u*reach+.3386*w*thick
    bx+=(px-bx)*arm;by+=(y*thick-by)*arm;bz+=(pz-bz)*arm
   bz-=.021*(chest-1)*smooth((a-.02)/.093)*bell((z-1.459)/.076)
   v.co=(sign*bx,by,bz)
  if orig==body and name!='Standard':
   import bmesh
   bm=bmesh.new();bm.from_mesh(me)
   region=[v for v in bm.verts if shoulder-.16*torso<v.co.z<shoulder+.092*torso]
   for i in range(13):bmesh.ops.smooth_vert(bm,verts=region,factor=.47,use_axis_x=True,use_axis_y=True,use_axis_z=True)
   bm.to_mesh(me);bm.free()
  me.update()
  print(name,orig.name,min(v.co.z for v in me.vertices),max(v.co.z for v in me.vertices))
model('Scout',-1.45,.52,.62,1.03,1.10,1.04,1.02,.61,.96,.91,.065,.13)
model('Standard',-.25,1,1,1,1,1,1,1,1,1,.107,0)
model('Titan',1.29,1.51,1.73,1.24,2.57,3.08,2.39,1.76,2.36,1.89,.144,-.12)
for o in (body,face,rig):o.hide_render=True;o.hide_set(True)
cam=sc.camera;cam.location=(0,-16,2.5);cam.rotation_euler=(V((0,0,1.49))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=4.75
sc.render.resolution_x=1500;sc.render.resolution_y=1160;sc.render.resolution_percentage=100;sc.cycles.samples=14
sc.render.filepath=str(out/'BodyTypes.png')
sc.render.filepath='//BodyTypes.png'
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(out/'BodyTypes.blend'))
b.ops.render.render(write_still=True)

