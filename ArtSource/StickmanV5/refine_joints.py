import bpy as b, bmesh, math, sys
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from collections import Counter
from pathlib import Path
folder=Path(__file__).parent/'Variants'
out=folder/'Joints';out.mkdir(exist_ok=True)
ref=b.data.objects['Stickman Body']
refco=[v.co.copy() for v in ref.data.vertices]
def smooth(t):
 t=min(1,max(0,t));return t*t*(3-2*t)
def ease(t,width):return .5*(1+t/math.sqrt(t*t+width*width))
def bell(t):return math.exp(-t*t)
def process(name):
 b.ops.wm.open_mainfile(filepath=str(folder/'BeforeJoints'/(name+'.blend')))
 sc=b.context.scene;sc.frame_set(0)
 o=b.data.objects['Stickman Body'];r=b.data.objects['Stickman'];bones=r.data.bones
 bm=bmesh.new();bm.from_mesh(o.data);bm.verts.ensure_lookup_table()
 verts=list(bm.verts);dv=bm.verts.layers.deform.active
 groups={g.name:g.index for g in o.vertex_groups}
 def setweights(v,weights):
  d=v[dv];d.clear()
  weights=sorted([(val,k) for k,val in weights.items() if val>.001],reverse=True)[:4]
  total=sum(t for t,k in weights)
  for val,k in weights:d[groups[k]]=val/total
 def bone(k):return bones[k].head_local.copy()
 def ring(a,c):
  return [verts[i] for i in range(a,c) if refco[i].z<1.52]
 def insert(row,nextrow,count):
  # Replace only the strip between complete neighboring cross sections.
  span=set(row+nextrow)
  faces={f for v in row for f in v.link_faces if all(p in span for p in f.verts)}
  assert len(faces)==24,len(faces)
  bmesh.ops.delete(bm,geom=list(faces),context='FACES_ONLY')
  for v in row:
   for e in list(v.link_edges):
    if not e.link_faces:bm.edges.remove(e)
  new=[[bm.verts.new(v.co.lerp(q.co,(j+1)/(count+1))) for v,q in zip(row,nextrow)] for j in range(count)]
  for a,c in zip([row]+new,new+[nextrow]):
   for i in range(12):
    for f in [(a[i-1],a[i],c[i]),(a[i-1],c[i],c[i-1])]:bm.faces.new(f).smooth=True
  return new
 ape=name=='Ape';fat=name=='Round'
 for sign,side,start,armstart in [(-1,'.R',458,685),(1,'.L',1190,1447)]:
  hip,knee,ankle=[bone(k+side) for k in ('Thigh','Shin','Foot')]
  shoulder,elbow=[bone(k+side) for k in ('Arm','Forearm')]
  length=(ankle-hip).length
  axis=(ankle-hip).normalized();radial=V((-axis.z,0,axis.x));Y=V((0,1,0))
  lower=ring(start+16,armstart)
  rings=[lower[i:i+12] for i in range(0,108,12)]
  leg={'Ape':.073,'Round':.054,'Scout':.041,'Titan':.093}[name]
  # Space the rows by arc length and preserve the ankle flare into the original shoe.
  mid=rings[:2]+insert(rings[1],rings[2],2)+rings[2:5]+insert(rings[4],rings[5],2)+rings[5:7]
  for j,(row,t) in enumerate(zip(mid,[.165,.275,.357,.416,.46,.5,.54,.591,.665,.761,.882])):
   center=hip.lerp(ankle,t)
   radius=leg*(1.015-.04*bell((t-.475)/.16)+.052*bell((t-.76)/.14)+.065*smooth((t-.79)/.12))
   flex=ease(t-.5,max(.146,leg/length*1.24))
   for k,v in enumerate(row):
    ang=k*math.pi/6
    target=center+radius*(radial*math.cos(ang)+Y*math.sin(ang))
    if j==10:target=v.co.lerp(target,.77)
    if not j:target=v.co.lerp(target,.85)
    v.co=target
    hp=.091 if j==0 else (.018 if j==1 else 0)
    foot=.084 if j==10 else (.014 if j==9 else 0)
    setweights(v,{'Thigh'+side:(1-flex)*(1-hp-foot),'Shin'+side:flex*(1-hp-foot),'Foot'+side:foot,'Hips':hp})
  # Ease thick upper legs into the lower pelvis without a projecting ledge.
  for v in ring(start,start+16):
   x,y,z=v.co;cx=hip.lerp(ankle,.088)
   x=cx.x+leg*(.99 if ape else 1.03)*math.cos(math.atan2(y,x-cx.x))
   v.co.x=.8*x+.2*v.co.x;v.co.z=cx.z
   setweights(v,{'Hips':.32,'Thigh'+side:.68})
  ar=ring(armstart+24,armstart+288)
  ar=[ar[i:i+12] for i in range(0,len(ar),12)]
  u=(elbow-shoulder).normalized();perp=V((-sign,0,-1)).normalized()
  L=(elbow-shoulder).length
  base={'Ape':.112,'Round':.049,'Scout':.034,'Titan':.081}[name]
  rows=ar[:4]+insert(ar[3],ar[4],1)+ar[4:8]+insert(ar[7],ar[8],1)+ar[8:]
  for j,(row,t) in enumerate(zip(rows,[.215,.355,.515,.654,.739,.82,.91,1,1.09,1.18,1.27,1.415,1.57])):
   radius=base*(1.02-.066*t+.033*bell((t-.48)/.36))
   if ape:radius=base*(1.055-.088*smooth((t-.18)/.87)+.085*smooth((t-1)/.64))
   flex=ease(t-1,max(.22,base/L*1.25))
   for k,v in enumerate(row):
    ang=k*math.pi/6
    target=shoulder+u*(L*t)+radius*(perp*math.cos(ang)-Y*math.sin(ang))
    v.co=v.co.lerp(target,[.23,.71,.95][j] if j<3 else (.43 if j==12 else 1))
    sp=([.36,.19,.077,.024] if fat or name=="Scout" else [.31,.135,.052,.016])[j] if j<4 else 0
    setweights(v,{'Spine':sp,'Arm'+side:(1-flex)*(1-sp),'Forearm'+side:flex*(1-sp)})
  for j,row in enumerate(rings[7:]):
   for k,v in enumerate(row):
    q=k*math.pi/6
    ax=hip.lerp(ankle,[.95,.993][j])
    target=ax+V((math.cos(q),math.sin(q),0))*leg*(1.15+.07*j)
    v.co.x=v.co.x*.45+target.x*.55
    v.co.y=v.co.y*.5+target.y*.5
 # Relax uneven shoulder and hip outlines while keeping the limb centers fixed.
 sh=bone('Arm.L');hip=bone('Thigh.L');leglen=(hip-bone('Foot.L')).length;armlen=(sh-bone('Forearm.L')).length
 mask={}
 for i,v in enumerate(verts):
  if groups['Head'] in v[dv]:continue
  x,y,z=v.co;x=abs(x)
  d=math.hypot(x-sh.x,z-sh.z)/armlen
  h=math.hypot(x-hip.x,z-hip.z)/leglen
  a=(.11 if fat else (.48 if name=='Scout' else .57))*smooth((.53-d)/.28)
  c=.58*smooth((.235-h)/.15)
  if max(a,c)>0:mask[v]=max(a,c)
 for _ in range(6):
  update={}
  for v,strength in mask.items():
   adj=[e.other_vert(v) for e in v.link_edges]
   weights=[1/max((p.co-v.co).length,.001) for p in adj]
   target=sum((p.co*w for p,w in zip(adj,weights)),V())/sum(weights)
   update[v]=v.co.lerp(target,strength)
  for v,q in update.items():v.co=q
 # Blend the wider pelvis and round the shoulder cap with the original contours.
 for i,v in enumerate(verts):
  if groups['Head'] in v[dv]:continue
  x,y,z=v.co
  if ape and abs(x)<.32 and z<.9:
   v.co.x+=math.copysign(.032*bell((z-hip.z-.016)/.091)*smooth(abs(x)/.135),x)
  if name!='Scout' and abs(x)>sh.x*.72 and z>sh.z-.25*armlen:
   v.co.z-=.021*armlen*bell((abs(x)-sh.x*1.18)/(.23*armlen))*smooth((z-sh.z+.22*armlen)/(.33*armlen))
 # Feather the hip and shoulder blend out over the junction, including both neighboring loops.
 for _ in range(4):
  update={}
  for i,v in enumerate(verts):
   if groups['Head'] in v[dv]:continue
   x,y,z=v.co
   h=math.hypot(abs(x)-hip.x,z-hip.z)/leglen
   a=math.hypot(abs(x)-sh.x,z-sh.z)/armlen
   k=.48*bell(h/.255)
   if k<.025:continue
   adj=[e.other_vert(v) for e in v.link_edges]
   ww=[1/max(.001,(p.co-v.co).length)**1.55 for p in adj]
   q=sum((p.co*w for p,w in zip(adj,ww)),V())/sum(ww)
   update[v]=v.co.lerp(q,k)
  for v,q in update.items():v.co=q
 bmesh.ops.recalc_face_normals(bm,faces=[f for f in bm.faces if not any(groups['Head'] in v[dv] for v in f.verts)])
 bm.to_mesh(o.data);bm.free();o.data.update()
 colors=o.data.color_attributes['Eye']
 for p in o.data.polygons:
  for j in p.loop_indices:colors.data[j].color=(1,1,1,1) if p.material_index else (0,0,0,1)
 vs=o.data.vertices
 assert all(abs(sum(g.weight for g in v.groups)-1)<.002 for v in vs)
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
 print(name,len(vs),len(o.data.loop_triangles),fail,flush=True)
 sc.frame_set(1)
 b.context.preferences.filepaths.save_version=0
 b.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
 sc.frame_set(0);o.data.materials.pop(index=1)
 b.ops.object.select_all(action='DESELECT');r.select_set(True);o.select_set(True)
 b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},use_mesh_modifiers=False,add_leaf_bones=False,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=True,bake_anim_simplify_factor=.25,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',colors_type='LINEAR')
for name in ['Scout','Round','Ape','Titan']:process(name)


