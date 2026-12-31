import bpy as b,math,bmesh,sys,numpy as np
from pathlib import Path
from mathutils import Vector as V, Quaternion as Q
from mathutils.bvhtree import BVHTree
from collections import Counter
out=Path(__file__).parent/'Variants';out.mkdir(exist_ok=True)
sc=b.context.scene;sc.use_preview_range=False
r=b.data.objects['Stickman'];o=b.data.objects['Stickman Body'];vs=o.data.vertices
orig={p.name:(p.head_local.copy(),p.tail_local.copy(),p.matrix_local.to_quaternion()) for p in r.data.bones}
sides=[(1,'.L'),(-1,'.R')]
frames={}
for f in range(1,209):
 sc.frame_set(f);frames[f]=({p.name:p.matrix.to_quaternion()@orig[p.name][2].inverted() for p in r.pose.bones},r.pose.bones['Hips'].head.copy())
sc.frame_set(0)
def sm(x):x=min(1,max(0,x));return x*x*(3-2*x)
def mix(a,b,t):return a+(b-a)*t
def bell(x):return math.exp(-x*x)
def pose(v):return v.normalized()
def bonevec(k):return orig[k][1]-orig[k][0]
name=sys.argv[-1]
ape=name=='Ape';fat=name=='Round'
# pelvis height, shoulder height, shoulder offset, head radius factor, head center z/y, waist, chest, limb length/width, leg width, hip and ankle spread, shoe scale
hip,sh,sx,hs,hz,hy,waist,chest,reach,thick,leg,hx,fx,shoe={
 'Scout':(.525,.79,.09,1.03,1.095,0,1.1,1.04,.61,1.02,1.02,.05,.15,.91),
 'Titan':(1.524,2.246,.264,1.24,2.686,0,2.56,3.06,1.76,2.4,2.38,.117,.356,1.88),
 'Round':(.79,1.346,.192,1.06,1.727,0,3.38,2.03,1.025,1.46,1.36,.132,.233,1.05),
 'Ape':(.635,1.19,.301,1.02,1.492,-.26,2.9,3.82,1.525,3.31,1.91,.128,.28,1.29)
}[name]
sy=-.068 if ape else 0
az=orig['Foot.L'][0].z*shoe
lz=(hip-az)/(orig['Hips'][0].z-orig['Foot.L'][0].z)
tz=(sh-hip)/(orig['Arm.L'][0].z-orig['Hips'][0].z)
def profile(z):
 if fat:
  return np.interp(z,[.974,1.01,1.065,1.12,1.16,1.2,1.24,1.29,1.35,1.41,1.48,1.52],[1.9,2.65,3.58,4.64,5.08,5.12,4.38,3.56,2.72,2.11,1.62,1.18])
 if ape:return np.interp(z,[.97,1.01,1.07,1.16,1.24,1.33,1.39,1.43,1.49,1.525],[1.9,2.18,2.53,3.46,3.87,4.38,4.43,3.87,3.06,2.63])
 return mix(waist,chest,sm((z-1.14)/.26))+.09*(chest-1)*bell((z-1.013)/.095)
def legpos(z):
 k=(1.009-z)/.877
 return mix(hx,fx,k)
def change(v):
 x,y,z=v.co;s=1 if x>0 else -1;a=abs(x)
 wt={o.vertex_groups[g.group].name.split('.')[0]:g.weight for g in v.groups}
 if wt.get('Head',0)>.5:return V((x*hs,y*hs+hy,(z-833/470)*hs+hz))
 if z<.97 and a<.32:
  t=sm((.245-z)/.13);ax=.045+.106*min(1,(1.009-z)/.877)
  radius=mix(leg,shoe,t)
  return V((s*(legpos(max(.132,z))+(a-ax)*radius),y*radius,az+(z-.132)*(shoe if z<.132 else lz)))
 w=profile(z);top=sm((z-1.449)/.071)
 w=mix(w,thick*.84 if not ape else 2.24,top)
 by=y*w*(1-.23*ape)
 if fat:by-=.061*bell((z-1.167)/.145)
 if ape:by+=mix(sy,hy,sm((z-1.374)/.176))*sm((z-1.03)/.33)
 bz=hip+(z-1.009)*tz
 if z>1.45:bz=mix(bz,hz-.239*hs+.045,sm((z-1.45)/.15))
 bx=a*w
 arm=sm((a-.068)/.043)
 if arm>0:
  u=(a-.08723+1.42553-z)*.707107;d=(a-.08723-1.42553+z)*.707107
  scale=thick*(1+(.20*bell((u-.119)/.156)+.18*bell((u-.54)/.13) if ape else 0))
  if u>.649*reach/reach:u+=max(0,u-.649)*(thick/reach-1)
  px=sx+.707107*(u*reach+d*scale)
  pz=sh+.707107*(-u*reach+d*scale)
  bx=mix(bx,px,arm);by=mix(by,y*scale+sy,arm);bz=mix(bz,pz,arm)
 return V((s*bx,by,bz))
for v in vs:v.co=change(v)
bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table()
for i in range(9):
 region=[v for v in bm.verts if hip-.077*lz<v.co.z<sh+.095*tz and abs(v.co.x)<sx+.10*thick and not any(o.vertex_groups[g.group].name=='Head' for g in vs[v.index].groups)]
 bmesh.ops.smooth_vert(bm,verts=region,factor=.43,use_axis_x=True,use_axis_y=True,use_axis_z=True)
bm.to_mesh(o.data);bm.free();o.data.update()
# Space the joint weights over the wider elbows, hips, shoulders and knees.
n=len(vs);groups=o.vertex_groups
W=np.zeros((n,len(groups)))
for v in vs:
 for g in v.groups:W[v.index,g.group]=g.weight
a,c=np.array([e.vertices[:] for e in o.data.edges]).T
deg=np.bincount(np.r_[a,c])[:,None]
fac=np.zeros((n,1))
for v in vs:
 x,y,z=v.co;x=abs(x)
 if W[v.index,groups['Head'].index]>.5:continue
 if x>sx+.15*reach and z>hip-.3*reach:fac[v.index]=.54
 if x<sx+.15*reach and z>hip+.31*(sh-hip):fac[v.index]=.62
 if abs(z-(az+hip)/2)<(hip-az)*.35 and x<fx+.08:fac[v.index]=.64 if fat else .47
 if ape and az-.023<z<az+.087:fac[v.index]=.59
 if abs(z-hip)<(hip-az)*.16 and x<hx+.1:fac[v.index]=.31
for _ in range(4):
 tmp=np.zeros_like(W);np.add.at(tmp,a,W[c]);np.add.at(tmp,c,W[a])
 W=W*(1-fac)+fac*tmp/deg
for g in groups:g.remove(list(range(n)))
for i,arr in enumerate(W):
 arr[np.argsort(arr)[:-4]]=0;arr[arr<.002]=0;arr/=arr.sum()
 for k in np.flatnonzero(arr):groups[int(k)].add([i],float(arr[k]),'REPLACE')
b.context.view_layer.objects.active=r
b.ops.object.mode_set(mode='EDIT')
def edit(k,h,t):
 p=r.data.edit_bones[k];p.head=h;p.tail=t
H=V((0,0,hip))
edit('Hips',H,H+V((0,0,.1*tz)));edit('Spine',H,V((0,0,sh)))
edit('Head',V((0,hy,hz-.24*hs)),V((0,hy,hz+.23*hs)))
for s,sd in sides:
 A=V((s*sx,sy,sh));E=A+bonevec('Arm'+sd)*reach
 edit('Arm'+sd,A,E);edit('Forearm'+sd,E,E+bonevec('Forearm'+sd)*reach)
 L=V((s*hx,0,hip));F=V((s*fx,0,az));K=L.lerp(F,.5)
 edit('Thigh'+sd,L,K);edit('Shin'+sd,K,F);edit('Foot'+sd,F,F+V((0,-.138*shoe,0)))
b.ops.object.mode_set(mode='OBJECT')
def rest(k):
 p=r.data.bones[k];return p.tail_local-p.head_local
for tr in r.animation_data.nla_tracks:
 st=tr.strips[0];act=st.action
 chans=act.layers[0].strips[0].channelbags[0].fcurves
 prev={}
 for i,f in enumerate(range(int(st.frame_start),int(st.frame_end)+1)):
  src,P=frames[f];rot=src.copy();idle=f<=76
  off=(P-orig['Hips'][0])*lz
  lows=[]
  for s,sd in sides:
   for k in ('Thigh','Shin'):
    key=k+sd;v=pose(src[key]@bonevec(key));v.x+=s*((fx-hx)/(hip-az)-.12)
    rot[key]=rest(key).rotation_difference(v)
   bend=.43 if ape else (.17 if name=='Scout' or fat else .10)
   for k in ['Thigh','Shin']:
    key=k+sd;rot[key]=rot[key].slerp(Q(),bend)
   rot['Foot'+sd]=rot['Foot'+sd].slerp(Q(),(.48 if ape else bend*.8))
   if ape:
    ankleQ=rot['Shin'+sd].rotation_difference(rot['Foot'+sd]);rot['Foot'+sd]=rot['Shin'+sd].slerp(rot['Foot'+sd],min(1,.41/max(.0001,ankleQ.angle)))
   for k in ('Arm','Forearm'):
    key=k+sd;d=pose(src[key]@bonevec(key))
    if ape or fat:
     d.x=s*((.385 if k=='Arm' else .14)+abs(d.x)*.24)
     d.y=d.y*(.56 if ape else .83)-(.155 if ape else 0)
     d.z=min(-.42,d.z)
    else:
     d.x=s*max(.19,s*d.x)
     d.z=min(-.38,d.z)
    if k=='Forearm':
     d=pose(d).lerp(pose(rot['Arm'+sd]@rest('Arm'+sd)),.22 if name=='Scout' else .085)
    rot[key]=rest(key).rotation_difference(d)
   if ape:rot['Spine']=Q().slerp(src['Spine'],.52)
   ankle=hip+sum((rot[k+sd]@rest(k+sd)).z for k in ['Thigh','Shin'])
   old=orig['Hips'][0].z+sum((src[k+sd]@bonevec(k+sd)).z for k in ['Thigh','Shin'])
   floor=min((rot['Foot'+sd]@(v.co-r.data.bones['Foot'+sd].head_local)).z for v in vs if v.co.z<az+.05 and v.co.x*s>0)
   oldfloor=min((src['Foot'+sd]@(v.co-r.data.bones['Foot'+sd].head_local)).z for v in vs if v.co.z<az+.05 and v.co.x*s>0)
   lows.append((ankle+floor,old+oldfloor/shoe))
  off.z=(min(q[1] for q in lows)+P.z-orig['Hips'][0].z)*lz-min(q[0] for q in lows)
  vals={}
  for p in r.pose.bones:
   R=p.bone.matrix_local.to_quaternion();q=R.inverted()@(rot[p.parent.name].inverted() if p.parent else Q())@rot[p.name]@R
   if p.name in prev and q.dot(prev[p.name])<0:q.negate()
   prev[p.name]=q;vals[p.path_from_id('rotation_quaternion')]=q
   if p.name=='Hips':vals[p.path_from_id('location')]=R.inverted()@off
  for c in chans:
   if c.data_path in vals:c.keyframe_points[i].co.y=vals[c.data_path][c.array_index]
 for c in chans:c.update()
sc.frame_set(1)
b.context.preferences.filepaths.save_version=0
cam=sc.camera;top=hz+.24*hs
center=V((0,0,top*.50));cam.location=center+V((4,-16,1.1));cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=top*1.21
sc.render.filepath='//Preview.png'
b.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
sc.render.resolution_x=400;sc.render.resolution_y=460;sc.cycles.samples=4
for frame in [1,124]:
 sc.frame_set(frame);sc.render.filepath=str(out/(name+str(frame)+'.png'));b.ops.render.render(write_still=True)
sc.frame_set(0)
o.data.materials.pop(index=1)
b.ops.object.select_all(action='DESELECT');r.select_set(True);o.select_set(True)
b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_simplify_factor=.25,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',colors_type='LINEAR')
labels=[o.vertex_groups[max(v.groups,key=lambda g:g.weight).group].name for v in vs]
faces=[tuple(p.vertices) for p in o.data.polygons if labels[p.vertices[0]]!='Head']
fail=Counter()
for f in range(209):
 sc.frame_set(f)
 mesh=o.evaluated_get(b.context.evaluated_depsgraph_get()).data
 tree=BVHTree.FromPolygons([p.co.copy() for p in mesh.vertices],faces,all_triangles=True)
 hits=set()
 for x,y in tree.overlap(tree):
  if x<y and set(faces[x]).isdisjoint(faces[y]):hits.add(tuple(sorted((labels[faces[x][0]],labels[faces[y][0]]))))
 fail.update(hits)
print(name,len(vs),fail)

