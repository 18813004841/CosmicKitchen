import bpy as b,bmesh,math
from pathlib import Path
from mathutils import Vector as V
out=Path(__file__).parent
s=b.context.scene;s.frame_set(0)
cam=s.camera
for obj in b.data.objects:
 if obj.type in ('ARMATURE','MESH') and obj.name!='Studio sweep':obj.hide_render=True
models={}
for glb in sorted(out.glob('*.glb')):
 old=set(b.data.objects)
 b.ops.import_scene.gltf(filepath=str(glb))
 new=set(b.data.objects)-old
 for o in new:
  o.hide_render=True
  if o.type=='ARMATURE':o.data.pose_position='REST'
 b.context.view_layer.update()
 models[glb.stem]=[o for o in new if o.type=='MESH']
 for o in models[glb.stem]:
  pts=[o.matrix_world@v.co for v in o.data.vertices]
  print(glb.stem,o.name,len(pts),[(round(min(k),3),round(max(k),3)) for k in zip(*pts)],[a.name for a in o.data.materials],o.vertex_groups.keys()[:12])

base=b.data.objects['Stickman Body']
def cut(obj,head):
 bm=bmesh.new();bm.from_mesh(obj.data)
 if 'Head' in obj.vertex_groups:
  dv=bm.verts.layers.deform.active;idx=obj.vertex_groups['Head'].index
  bmesh.ops.delete(bm,geom=[v for v in bm.verts if (v[dv].get(idx,0)>.45)!=head],context='VERTS')
 bm.transform(obj.matrix_world)
 me=b.data.meshes.new('preview');bm.to_mesh(me);bm.free()
 for mat in obj.data.materials:me.materials.append(mat)
 o=b.data.objects.new('preview',me);s.collection.objects.link(o)
 return o
body=cut(base,False)
cam.location=(1.08,-6,1.85);cam.rotation_euler=(V((0,0,1.70))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=.843
s.render.resolution_x=s.render.resolution_y=540;s.render.resolution_percentage=100;s.cycles.samples=8
def render(name):
 s.render.filepath=str(out/(name+'.png'));b.ops.render.render(write_still=True)
for id,objs in models.items():
 if id not in ('JoBvxIUpZP','TX8r9WBXpe','VGtSTNRf2O'):continue
 o=cut(max(objs,key=lambda q:len(q.data.vertices)),True)
 vs=o.data.vertices
 lo,hi=[V([fn(k) for k in zip(*(v.co for v in vs))]) for fn in [min,max]]
 print(id,lo,hi)
 scale=.525/max(hi.x-lo.x,hi.z-lo.z)
 for v in vs:v.co=(v.co-(lo+hi)/2)*scale+V((0,0,1.776))
 o.data.update()
 render(id)
 o.hide_render=True
from math import sin,cos,pi,sqrt
s.render.resolution_x=s.render.resolution_y=540;s.cycles.samples=8
def mat(n,c,glow=0):
 m=b.data.materials.new(n);m.use_nodes=True
 p=m.node_tree.nodes.get('Principled BSDF').inputs
 p['Base Color'].default_value=(*c,1);p['Roughness'].default_value=.77
 if glow:p['Emission Color'].default_value=(*c,1);p['Emission Strength'].default_value=glow
 return m
ink=mat('Ink',(.006,.006,.011));moss=mat('Moss',(.095,.198,.124));bone=mat('Ivory',(.88,.73,.45));lime=mat('Mist',(.55,1,.28),2)
red=mat('Ember',(1,.034,.013),4);aqua=mat('Ice',(.044,.76,1),4)
dark=mat('Cinder',(.021,.022,.034));band=mat('Linen',(.60,.54,.409));shade=mat('Old Linen',(.39,.337,.235))
def pos(x,z,h=0):return V((x,-sqrt(max(0,.24**2-x*x-z*z))-h,z+1.773))
def sphere(loc,scale,m):
 b.ops.mesh.primitive_uv_sphere_add(segments=64,ring_count=40,location=loc);o=b.context.object;o.scale=scale;o.data.materials.append(m)
 for p in o.data.polygons:p.use_smooth=True
 return o
def line(points,r,m,h=.002):
 data=b.data.curves.new('detail','CURVE');data.dimensions='3D';data.bevel_depth=r;data.bevel_resolution=3
 sp=data.splines.new('POLY');sp.points.add((len(points)-1)*6)
 for i,(a,c) in enumerate(zip(points,points[1:])):
  for j in range(7):
   x,z=[u+(v-u)*j/6 for u,v in zip(a,c)];sp.points[i*6+j].co=(*pos(x,z,h),1)
 o=b.data.objects.new('detail',data);s.collection.objects.link(o);o.data.materials.append(m)
def eye(x,z,w,h,m,tilt=0):
 o=sphere(pos(x,z,.018 if m in (lime,red) else .003),(w,.012,h),m);o.rotation_euler=(0,-tilt,x*4.43)
def head(m):sphere((0,0,1.773),(.24,)*3,m)
def clear():
 for o in set(b.data.objects)-keep:o.hide_render=True
keep=set(b.data.objects)
head(moss)
eye(-.088,.006,.061,.064,ink);eye(-.088,.007,.042,.045,lime)
for a in [-1,1]:line([(.059,.003+a*.029),(.125,.003-a*.029)],.010,ink)
line([(-.129,-.075),(-.073,-.105),(-.036,-.091),(.02,-.111),(.116,-.073)],.011,ink)
for x,z in [(-.063,-.111),(.056,-.099)]:eye(x,z,.012,.016,bone)
line([(-.09,.206),(-.062,.151),(.012,.127),(.055,.089)],.004,ink)
for x,z in [(-.074,.171),(-.038,.142),(.004,.128),(.036,.104)]:line([(x-.008,z-.013),(x+.008,z+.013)],.0035,bone)
render('Moss');clear()
head(dark)
for side in [-1,1]:
 eye(side*.083,.009,.066,.022,ink,.36*side)
 eye(side*.083,.009,.053,.010,red,.36*side)
for path in [[(.098,.016),(.12,.075),(.096,.102),(.149,.165),(.151,.18)],[(.097,.102),(.06,.147),(.065,.21)],[(.12,.075),(.172,.086),(.21,.053)],[(-.119,-.097),(-.159,-.12),(-.185,-.127)],[(-.077,-.111),(-.061,-.148),(-.098,-.201)]]:
 line(path,.006,ink);line(path,.0023,red,.009)
jaw=[(-.159,-.065),(-.119,-.097),(-.096,-.076),(-.077,-.111),(-.05,-.084),(-.022,-.124),(.007,-.091),(.041,-.117),(.066,-.082),(.091,-.103),(.132,-.059)]
line(jaw,.011,ink);line(jaw,.004,red,.012)
render('Ember');clear()
head(ink)
for side in [-1,1]:eye(side*.084,.008,.047,.019,aqua,.27*side)
def wrap(z,ang,width,m,radius):
 v=[];f=[]
 for i in range(129):
  t=2*pi*i/128
  for j in range(8):
   h=z+width*(j/7-.5)+.003*sin(5*t)
   r=sqrt(radius**2-h*h);x=r*cos(t);y=r*sin(t)
   v.append((x*cos(ang)-h*sin(ang),y,1.773+x*sin(ang)+h*cos(ang)))
   k=i*8+j
   if i and j:f.append((k-9,k-1,k,k-8))
 me=b.data.meshes.new('wrap');me.from_pydata(v,[],f);o=b.data.objects.new('wrap',me);s.collection.objects.link(o);me.materials.append(m)
 for p in me.polygons:p.use_smooth=True
 mod=o.modifiers.new('hem','SOLIDIFY');mod.thickness=.003
 mod=o.modifiers.new('edge','BEVEL');mod.width=.0014;mod.segments=2
for i,(z,a,w) in enumerate([(.191,.08,.094),(-.182,.05,.11),(.13,-.08,.079),(-.134,-.24,.086),(-.094,.14,.082),(.093,.14,.084),(.097,-.27,.059),(-.142,.39,.054)]):wrap(z,a,w,shade if i in [0,3,6] else band,.244+i*.00185)
render('Linen')


