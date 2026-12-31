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
from math import cos,sin,pi
model('Standard',-1.12,1,1,1,1,1,1,1,1,1,.107,.07)
for o in (body,face,rig):o.hide_render=True;o.hide_set(True)
vs=[];fs=[]
def loft(rows,n=48):
 if n==80:
  for _ in range(3):
   rows=[rows[0]]+[tuple((1-t)*x+t*y for x,y in zip(a,c)) for a,c in zip(rows,rows[1:]) for t in [.25,.75]]+[rows[-1]]
 start=len(vs)
 for j,(x,y,z,r,d) in enumerate(rows):
  for k in range(n):
   t=k*2*pi/n
   vs.append((x+r*cos(t),y+d*sin(t),z))
   if j:
    i=start+j*n+k;h=start+j*n+(k+1)%n
    fs.append((i-n,h-n,h,i))
 fs.extend([tuple(reversed(range(start,start+n))),tuple(range(len(vs)-n,len(vs)))])
loft([(0,y,z,r,d) for z,y,r,d in [(.684,-.037,.045,.05),(.699,-.04,.11,.115),(.74,-.05,.183,.178),(.81,-.062,.246,.235),(.90,-.073,.28,.265),(.99,-.071,.285,.265),(1.08,-.056,.264,.242),(1.2,-.025,.216,.192),(1.3,-.005,.193,.147),(1.36,0,.175,.118),(1.395,0,.124,.087),(1.421,0,.049,.045),(1.445,0,.04,.04),(1.56,0,.038,.038)]],80)
for s in [-1,1]:
 loft([(s*(x+.059*smooth((1.372-z)/.18)),.01,z,r,r*.94) for x,z,r in [(.413,.685,.013),(.413,.694,.034),(.407,.711,.045),(.393,.75,.047),(.282,1.09,.051),(.213,1.29,.064),(.185,1.334,.07),(.151,1.368,.061),(.119,1.39,.027)]])
 loft([(s*x,0,z,r,r) for x,z,r in [(.232,.08,.071),(.226,.17,.06),(.19,.47,.053),(.145,.79,.062),(.125,.88,.066)]])
 loft([(s*.236,y,z,r,d) for z,y,r,d in [(-.004,-.08,.119,.162),(.018,-.08,.126,.171),(.059,-.077,.118,.163),(.105,-.064,.097,.132),(.139,-.037,.066,.084),(.154,-.026,.021,.027)]])
me=b.data.meshes.new('Round');me.from_pydata(vs,[],fs);me.update()
ob=b.data.objects.new('Round Body',me);sc.collection.objects.link(ob)
b.context.view_layer.objects.active=ob;ob.select_set(True);me.remesh_voxel_size=.009
b.ops.object.voxel_remesh()
ob.data.materials.append(body.data.materials[0])
for p in ob.data.polygons:p.use_smooth=True
mod=ob.modifiers.new('Smooth','SMOOTH');mod.factor=.92;mod.iterations=23
mod=ob.modifiers.new('Polish','SUBSURF');mod.render_levels=1
head=b.data.objects.new('Round Head',b.data.meshes.new_from_object(face.evaluated_get(dg)));sc.collection.objects.link(head)
head.scale=(1.06,)*3
head.location.z=1.727-833/470*1.06
for o in [ob,head]:
 o.location.x=-.025
 o.rotation_euler.z=.0
 side=o.copy();sc.collection.objects.link(side);side.location.x=1.19;side.rotation_euler.z=-1.02
cam=sc.camera;cam.location=(0,-16,2.05);cam.rotation_euler=(V((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=3.58
sc.render.resolution_x=1600;sc.render.resolution_y=1080;sc.render.resolution_percentage=100;sc.cycles.samples=10
sc.render.filepath='//Round.png'
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(out/'Round.blend'))
b.ops.render.render(write_still=True)
