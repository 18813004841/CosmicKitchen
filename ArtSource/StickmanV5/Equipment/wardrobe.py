import bpy as b, bmesh, os
from mathutils import Vector as V, Matrix as M
from math import *
from pathlib import Path
out=Path(__file__).parent
s=b.context.scene
src=b.data.objects['Stickman']; base=b.data.objects['Stickman Body']
for o in list(s.objects):
 if o not in (src,base):b.data.objects.remove(o,do_unlink=True)
src.animation_data_clear();src.data.pose_position='POSE'
for p in src.pose.bones:p.matrix_basis=M.Identity(4)
def mat(name,h,metal=0,glow=0):
 m=b.data.materials.new(name);m.use_nodes=True
 c=tuple((i/255)**2.2 for i in bytes.fromhex(h))+(1,)
 m.diffuse_color=c;n=m.node_tree.nodes.get('Principled BSDF').inputs
 n['Base Color'].default_value=c;n['Metallic'].default_value=metal;n['Roughness'].default_value=.29 if metal else .58
 if glow:n['Emission Color'].default_value=c;n['Emission Strength'].default_value=glow
 elif not metal:n['Sheen Weight'].default_value=.16
 return m
gold=mat('Champagne','ffc36a',.78);edge=mat('Pale gold','ffe2a0',.64);steel=mat('Blade','a9b5ca',.87);iron=mat('Fuller','494354',.72)
hide=mat('Leather','633628');ink=mat('Onyx','201d29');red=mat('Crimson','be1830');ruby=mat('Lacquer','ab1d30',.48)
blue=mat('Cobalt','2544ab');green=mat('Jade silk','168365');white=mat('Ivory','fff3d9');sun=mat('Saffron','f8a514');purple=mat('Amethyst velvet','772594');silver=mat('Moon silver','eed5ff',.63)
fire,ice,leaf,ray,arc=[mat(n,h,0,6) for n,h in zip(['Ember','Frost','Spring','Solar','Void'],['ff4513','339aff','52ffad','ffab26','c046ff'])]
violet=mat('Iolite','7315b3',.5,.18);emerald=mat('Peridot','18d86b',.45,.65)
tau=2*pi
def obj(n,d):
 o=b.data.objects.new(n,d);col.objects.link(o);return o
def finish(o,m):
 o.data.materials.append(m)
 if slot:
  o.parent=rig;o.parent_type='BONE';o.parent_bone=slot
  p=rig.pose.bones[slot];o.matrix_parent_inverse=(p.matrix@M.Translation((0,p.length,0))).inverted()
 return o
def mesh(n,v,f,m,soft=True,t=0,bev=0):
 d=b.data.meshes.new(n);d.from_pydata(v,[],f);d.update()
 bm=bmesh.new();bm.from_mesh(d);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(d);bm.free()
 o=obj(n,d)
 for p in d.polygons:p.use_smooth=soft
 if t:
  a=o.modifiers.new('Fabric','SOLIDIFY');a.thickness=t;a.offset=0
 if bev:
  a=o.modifiers.new('Edge','BEVEL');a.width=bev;a.segments=3
 return finish(o,m)
def grid(n,rows,m,loop=True,caps=False,soft=True,t=0,bev=0):
 k=len(rows[0]);f=[(i*k+j,i*k+(j+1)%k,(i+1)*k+(j+1)%k,(i+1)*k+j) for i in range(len(rows)-1) for j in range(k if loop else k-1)]
 if caps:f.extend([tuple(range(k)),tuple(range((len(rows)-1)*k,len(rows)*k))])
 return mesh(n,sum(rows,[]),f,m,soft,t,bev)
def line(n,pts,r,m,loop=False,smooth=False):
 d=b.data.curves.new(n,'CURVE');d.dimensions='3D';d.bevel_depth=r;d.bevel_resolution=2;d.use_fill_caps=True
 sp=d.splines.new('BEZIER' if smooth else 'POLY')
 a=sp.bezier_points if smooth else sp.points;a.add(len(pts)-1)
 for q,p in zip(a,pts):
  if smooth:q.co=p;q.handle_left_type=q.handle_right_type='AUTO'
  else:q.co=(*p,1)
 sp.use_cyclic_u=loop
 return finish(obj(n,d),m)
def angles(k):return [tau*j/k for j in range(k)]
def ring(c,x,y=None,k=48,tilt=0):
 return [V(c)+V((x*cos(a),(y or x)*sin(a),tilt*cos(a))) for a in angles(k)]
def loft(n,prof,m,trim=None,t=.008):
 rows=[ring((x,y,z),w,d,64,h) for x,y,z,w,d,h in prof]
 grid(n,rows,m,t=t,bev=t*.35)
 if trim:
  for row in (rows[0],rows[-1]):line('Piping',row,.006,trim,True)
def ball(c,r,m,n='Stud'):
 if isinstance(r,(float,int)):r=(r,)*3
 rows=[ring(V(c)+V((0,0,r[2]*sin(a))),r[0]*cos(a),r[1]*cos(a),24) for a in [-1.57+3.14*i/16 for i in range(17)]]
 return grid(n,rows,m,caps=True)
def rod(a,z,r,m,r2=None,n='Shaft',k=20):
 a,z=V(a),V(z);q=(z-a).to_track_quat('Z','Y')
 grid(n,[[c+q@v for v in ring((0,0,0),w,k=k)] for c,w in [(a,r),(z,r if r2==None else r2)]],m,caps=True,soft=False,bev=min(.002,r*.2))
def gem(c,w,h,m,rim):
 x,y,z=c
 pts=[(x+w*cos(a),y,z+h*sin(a)) for a in angles(4)]
 line('Setting',pts,.009,rim,True)
 mesh('Jewel',pts+[(x,y-.032,z),(x,y+.02,z)],[(i,(i+1)%4,j) for i in range(4) for j in (4,5)],m,False)
def panel(n,ctrl,width,m,trim=None,bend=.02,axis=(1,0,0),rag=0):
 rows=[]
 for i in range(29):
  u=i/28;v=1-u;w=[v**3,3*u*v*v,3*u*u*v,u**3]
  c=sum((V(p)*a for p,a in zip(ctrl,w)),V());r=sum(a*d for a,d in zip(width,w))
  row=[]
  for j in range(21):
   a=j/10-1
   row.append(c+V(axis)*a*r+V((0,bend*(a*a+.28*sin(6*a+u*3)),rag*u**7*(.42*sin(17*a)+.24*cos(29*a)+a*a))))
  rows.append(row)
 grid(n,rows,m,False,t=.007,bev=.002)
 if trim:
  for j in (0,-1):line('Embroidered hem',[row[j] for row in rows],.005,trim)
def back_drape(lotus):
 first=len(col.objects)
 # Meet the existing outer panels along their Bezier centre lines. The
 # shoulders wrap around the body while the lower folds sweep behind it.
 trim=gold if lotus else silver
 cloth=green if lotus else purple
 def surface(u,a):
  v=1-u
  if lotus:
   width=.045*v**3+3*.111*u*v*v+3*.51*u*u*v+.41*u**3
   side=-.058*v**3-3*.117*u*v*v-3*.125*u*u*v-.14*u**3
   z=1.423*v**3+3*1.03*u*v*v+3*.818*u*u*v+.474*u**3
  else:
   width=.079*v**3+3*.05*u*v*v+3*.687*u*u*v+.484*u**3
   side=-.065*v**3-3*.106*u*v*v+3*.093*u*u*v+.174*u**3
   z=1.457*v**3+3*1.108*u*v*v+3*.982*u*u*v+.676*u**3
  angle=a*pi*.5
  width+=.041*(1-u)**3
  fold=(.004+.025*u)*cos(6*pi*a)*cos(angle)
  depth=.107+.082*u+(.126 if lotus else .161)*u*u
  y=side+(depth-side)*cos(angle)+fold
  z+=u**4*((.12*sin(2*pi*a)**2+.052*cos(angle)) if lotus else
           (-.233*cos(angle)**2+.084*sin(2*pi*a)**2))
  return V((width*sin(angle),y,z))
 def patch(n,fn,m,cols=40,rows=18):
  data=[[fn(i/rows,j*2/cols-1) for j in range(cols+1)] for i in range(rows+1)]
  return grid(n,data,m,False,t=.007,bev=.0015)
 def stitch(pts,r=.005,m=trim):
  line('Back embroidery',pts,r,m)
 patch('Jade back robe' if lotus else 'Astral cape',surface,cloth)
 stitch([surface(1,j/48-1) for j in range(97)],.007)
 for sign in [-1,1]:
  stitch([surface(i/40,sign*(.27+.14*(1-i/40)))+V((.004*sign,.005,0)) for i in range(41)])
 if lotus:
  # A tapered ivory stole and scalloped petals overlap the neckline.
  def stole(u,a):
   p=surface(.07+.93*u,a*(.21-.175*u**3))
   return p+V((0,.02+.034*u**5,.022*a*a-.052*u**5))
  patch('Ivory stole',stole,white,12)
  for sign in [-1,1]:
   stitch([stole(i/36,sign) for i in range(37)])
  def collar(u,a):
   t=a*2.19
   return V(((.083+.17*u)*sin(t),(.096+.102*u)*cos(t),
             1.495-.198*u-.066*u**3*cos(2*pi*a)**2+.046*abs(a)))
  patch('Lotus shoulder cape',collar,white,40,9)
  stitch([collar(1,j/48-1) for j in range(97)],.006)
  for j in [-.75,-.25,.25,.75]:
   stitch([collar(i/20,j) for i in range(21)],.003)
  gem((0,.201,1.354),.038,.068,emerald,gold)
 else:
  # Nested diamonds echo the orbiting crystals on the back of the cloak.
  def motif(x,u):
   return surface(u,x)+V((0,.018,0))
  for span,h,r in [(.184,.192,.006),(.103,.109,.004)]:
   corners=[(0,.46-h),(span,.46),(0,.46+h),(-span,.46),(0,.46-h)]
   pts=[]
   for (x,u),(y,v) in zip(corners,corners[1:]):
    pts.extend(motif(x+(y-x)*i/12,u+(v-u)*i/12) for i in range(12))
   stitch(pts+[pts[0]],r)
  gem(motif(0,.46)+V((0,.012,0)),.025,.05,violet,silver)
  stitch([motif(0,.652+i*.006) for i in range(47)],.004)
  stitch([surface(.97,j/48-1)+V((0,.006,0)) for j in range(97)],.0035)
 for o in list(col.objects)[first:]:o['back_drape']=True
def pose(name,d):
 p=rig.pose.bones[name];a=p.matrix;p.matrix=M.Translation(p.head)@(p.tail-p.head).rotation_difference(V(d)).to_matrix().to_4x4()@M.Translation(-p.head)@a
 b.context.view_layer.update()
def arm(side,to,pole):
 global slot
 slot='Forearm.'+side;up='Arm.'+side
 a=rig.pose.bones[up];f=rig.pose.bones[slot];d=V(to)-a.head;l=d.length;u=d.normalized()
 h=(l*l+a.length**2-f.length**2)/(2*l);v=V(pole)
 elbow=u*h+(v-u*v.dot(u)).normalized()*sqrt(max(0,a.length**2-h*h))
 pose(up,elbow);pose(slot,V(to)-f.head)
 c=f.tail.copy()
 ball(c,(.06,.054,.062),ink,'Glove')
 ball(c+V((.035 if side=='R' else -.035,-.032,.012)),.029,ink,'Thumb')
 return c
def start(idx,name,x,z,spread,eyes,right,left):
 global col,rig,slot,R,L
 col=b.data.collections.new(name);s.collection.children.link(col)
 rig=src.copy();rig.data=src.data.copy();col.objects.link(rig);rig.name=name+' Rig';rig.location=(x,0,z);rig.hide_render=True;rig.display_type='WIRE'
 o=base.copy();o.data=base.data.copy();col.objects.link(o);o.parent=rig;o.modifiers[0].object=rig;o.data.materials[0]=ink;o.data.materials[1]=eyes;o.name=name+' Body'
 b.context.view_layer.update()
 for side,sign in [('L',1),('R',-1)]:
  pose('Thigh.'+side,(sign*spread,0,-1));pose('Shin.'+side,(sign*spread,0,-1))
  pose('Foot.'+side,(sign*.52,-1,0))
 if idx==3:
  for j in set(j for p in o.data.polygons if p.material_index for j in p.vertices):
   v=o.data.vertices[j].co;t=(abs(v.x)*470-18)/54
   z=-(33-36*t+6*sin(pi*t))/470
   h=-.038+.039*sin(pi*t)+(v.z-833/470-z)*.52
   v.z=833/470+h;v.y=-sqrt(.242**2-v.x*v.x-h*h)
 R=arm('R',right,(-1,0,.22) if idx==4 else (-1,0,-.4) if idx==1 else (-1,0,-1));L=arm('L',left,(1,0,-1))
 slot='Head'
 print(name,R,L,flush=True)
start(1,'01 Crimson',-2.54,-.04,.32,fire,(-.53,-.14,1.37),(.355,-.09,.84))
loft('Head wrap',[(0,0,z,r,r,h) for z,r,h in [(1.786,.243,.033),(1.8,.249,.032),(1.82,.247,.035),(1.839,.245,.033),(1.87,.229,.028),(1.894,.217,.026)]],red)
ball((-.226,0,1.8),(.056,.081,.066),red,'Knot')
for i in [-1,1]:
 panel('Torn silk',[(-.23,0,1.8),(-.46,.08,1.78+i*.07),(-.65,.13,1.89+i*.24),(-.86,.03,1.72+i*.23)],[.025,.107,.067,.009],red,axis=(0,0,1),rag=.023)
slot='Spine'
loft('Right pauldron',[(.167,0,1.298,.176,.169,-.055),(.153,0,1.34,.168,.163,-.052),(.144,0,1.42,.144,.14,-.036),(.138,0,1.48,.101,.115,-.02),(.126,0,1.515,.045,.062,0),(.12,0,1.52,.002,.002,0)],ruby,gold,.018)
line('Flange',ring((.165,0,1.323),.175,.169,48,-.055),.008,edge,True)
ball((.109,-.155,1.405),.03,gold)
slot='Hips'
for i in [-1,0,1]:
 panel('Ragged tabard',[(0,0,1.02),(-.04,-.12,.89),(-.08+i*.14,-.16,.72),(-.15+i*.218,-.174,.51+.11*abs(i))],[.1,.16,.12,.067],red if i<=0 else ruby,rag=.065)
loft('Belt',[(0,0,1,.143,.122,-.01),(0,0,1.082,.135,.115,-.01)],hide,gold)
line('Buckle',[(x,-.127,z) for x,z in [(-.01,.99),(.1,.99),(.1,1.08),(-.01,1.08)]],.011,gold,True)
slot='Forearm.R'
def sword(x,y,z):return R+V((x+.153*z,y,z))
rod(sword(0,0,-.22),sword(0,0,.166),.035,hide)
for i in range(10):line('Grip', [sword(.036*cos(a),.036*sin(a),.139-i*.036+.01*cos(a)) for a in angles(20)],.004,gold if i in (0,9) else iron,True)
rod(sword(0,0,.146),sword(0,0,.2),.072,gold,.008,k=6)
rows=[]
for z,w in [(-.19,.133),(-.27,.149),(-1.12,.148),(-1.321,.054)]:
 rows.append([sword(w*u,v,z) for u,v in [(-1,0),(-.73,-.038),(.73,-.038),(1,0),(.73,.038),(-.73,.038)]])
blade=grid('Greatsword',rows,steel,caps=True,soft=False,bev=.004);blade.data.materials.append(iron)
for p in blade.data.polygons:
 if p.index%6 in (1,4):p.material_index=1
line('Molten fissure',[sword(x,-.042,z) for x,z in [(0,-.22),(.018,-.56),(-.029,-.63),(.008,-.99),(-.019,-1.05),(0,-1.315)]],.009,fire)
line('Guard',[sword(x,0,-.164-.086*abs(x)/.19) for x in [-.19,0,.19]],.047,gold)
gem(sword(0,-.057,-.19),.057,.085,fire,edge)
def mantle(m,trim):
 loft('High collar',[(0,0,1.38,.122,.117,0),(0,0,1.49,.131,.117,0),(0,0,1.535,.175,.157,0)],m,trim)
 loft('Mantle',[(0,0,1.49,.093,.09,0),(0,0,1.446,.18,.128,0),(0,0,1.36,.236,.168,0),(0,0,1.309,.293,.197,0)],m,trim)
 for i in (-1,1):line('Lapels',[(0,-.134,1.459),(.09*i,-.171,1.361),(.199*i,-.145,1.316),(.29*i,0,1.31)],.005,trim,smooth=True)
start(2,'02 Azure',-1.36,-.009,.144,ice,(-.306,-.08,.815),(.476,-.146,1.337))
loft('Witch brim',[(0,0,1.876,.213,.22,.06),(0,0,1.87,.295,.286,.086),(-.02,0,1.84,.44,.372,.13),(-.024,0,1.848,.5,.419,.156)],blue,edge,.012)
loft('Crooked crown',[(0,0,1.869,.259,.251,.076),(-.012,0,1.97,.207,.211,.072),(-.062,0,2.075,.166,.168,.061),(-.175,0,2.191,.118,.108,.041),(-.285,0,2.24,.077,.078,.025),(-.363,0,2.197,.051,.056,-.02),(-.403,0,2.09,.041,.039,-.008),(-.49,0,2.126,.024,.027,.022),(-.555,0,2.013,.002,.002,0)],blue)
loft('Hat band',[(0,0,1.897,.254,.252,.076),(-.009,0,1.949,.231,.233,.075)],hide,gold)
pts=[V((-.123+w*sin(a),-.223,1.906+w*cos(a))) for i,a in enumerate(angles(10)) for w in [.098 if i%2==0 else .045]]
mesh('North star',pts+[(-.123,-.284,1.906)],[(i,(i+1)%10,10) for i in range(10)],gold,False,.009,.002)
slot='Spine';mantle(blue,edge)
ball((0,-.153,1.444),.043,gold);ball((0,-.19,1.444),.021,edge)
slot='Forearm.L'
C=L+V((0,0,.206))
ball(C,.106,mat('Mana','1262e9',.45,.68),'Sphere')
ball(C+V((0,-.099,0)),.037,ice)
for i in range(4):
 q=M.Rotation([.44,-.37,1.1,-.88][i],3,'Y')@M.Rotation(.37+i*.12,3,'X')
 line('Orbit',[C+q@p for p in ring((0,0,0),.195-i*.018)],.006 if i<2 else .003,gold if i<2 else ice,True)
def aura(c,color,power):
 d=b.data.lights.new('Aura','POINT');d.energy=power;d.color=color;d.shadow_soft_size=.105
 o=obj('Aura',d);o.location=c
 p=rig.pose.bones[slot];o.parent=rig;o.parent_type='BONE';o.parent_bone=slot;o.matrix_parent_inverse=(p.matrix@M.Translation((0,p.length,0))).inverted()
aura(C+V((0,-.157,.01)),(.034,.35,1),2.5)
for i in range(3):
 line('Wisp',[C+V((.089*sin(4*t+2*i),-.114+.052*t,.03+.2*t)) for t in [j/30 for j in range(31)]],.0016,ice)
start(3,'03 Lotus',0,0,.024,leaf,(-.414,-.153,1.281),(.497,-.14,1.363))
line('Halo',ring((0,0,2.085),.25),.012,gold,True)
line('Nimbus',ring((0,0,2.092),.246),.004,ray,True)
slot='Spine'
for i in [-1,1]:
 for j in [0,1]:
  panel('Vestment',[(.045*i,-.058,1.423),(.111*i,-.117,1.03),((.51-.32*j)*i,-.125,.818),((.41-.246*j)*i,-.14,.474+.126*j)],[.06,.096,.103,.002],white if j else green,gold,.034,axis=(1,0,.42*i))
  if j:line('Sprig',[(.164*i,-.161,.625),(.144*i,-.164,.725),(.161*i,-.169,.785)],.004,gold)
for i in [-1,1]:
 for w,z,y in [(.316,1.281,-.083),(.222,1.206,-.14),(.217,1.394,-.17)]:
  panel('Lotus collar',[(.018*i,-.116,1.508),(.104*i,y,1.451),(w*.648*i,y,z-.01),(w*i,y,z)],[.055,.096,.076,.002],white,gold,.016,axis=(1,0,.58*i))
gem((0,-.208,1.425),.051,.078,emerald,gold)
back_drape(True)
slot='Forearm.R'
def staff(z):return R+V((-.085*(z-R.z),0,z-R.z))
rod(staff(.001),staff(1.875),.023,hide,.032)
for z in [.026,1.793]:rod(staff(z),staff(z+.076),.028,gold,.048)
line('Vine',[staff(.075+.009*i)+V((.039*cos(i*.142),.039*sin(i*.142),0)) for i in range(198)],.01,gold)
for i in range(8):
 a=tau*i/8;v=V((cos(a),sin(a),0));c=staff(1.847)
 panel('Bloom',[c,c+v*.061+V((0,0,.03)),c+v*.141+V((0,0,.046)),c+v*(.165+.038*(i%2))+V((0,0,.18-.057*(i%2)))],[.019,.083,.078,.001],white,None,.009,(-sin(a),cos(a),0))
gem(staff(2.016),.071,.128,emerald,leaf)
for i in [-1,1]:
 for j in range(3):
  c=staff(1.625+j*.216)+V((i*(.15+.042*j),-.026,.054*i))
  panel('Floating leaf',[c,c+V((.046*i,0,.015)),c+V((.054*i,0,.068)),c+V((.094*i,0,.066))],[.001,.034,.027,.001],emerald,None,.004,(-.48*i,0,1))
slot='Forearm.L'
for x,z,r in [(-.125,.146,.055),(.036,.217,.041),(-.018,.354,.045)]:
 c=L+V((x,0,z))
 for v in [V((r,0,0)),V((0,0,r))]:rod(c-v,c+v,.014,leaf,k=4)
start(4,'04 Solar',1.266,-.063,.401,ray,(-.106,-.354,1.497),(.607,-.21,1.246))
# Hood cross sections from face to back
rows=[]
for y,w,h,z,peak in [(-.282,.252,.23,1.698,.074),(-.222,.28,.284,1.735,.09),(-.09,.295,.314,1.765,.098),(.055,.282,.317,1.779,.091),(.209,.229,.246,1.825,.071),(.34,.119,.132,1.846,.04),(.456,.002,.003,1.69,0)]:
 rows.append([(w*cos(a),y,z+h*sin(a)+peak*max(0,sin(a))**8) for a in angles(64)])
grid('Hood',rows,sun,t=.018,bev=.005)
line('Hood binding',rows[0],.009,edge,True)
slot='Spine'
loft('Tunic',[(0,0,.88,.18,.153,.075),(0,0,1.065,.107,.1,.015),(0,0,1.364,.144,.14,0),(0,0,1.455,.173,.143,0)],sun,gold)
for i in [-1,1]:
 panel('Cross belt',[(-i*.121,-.137,1.392),(-i*.033,-.162,1.245),(i*.061,-.133,1.102),(i*.125,-.125,1.04)],[.038]*4,hide,gold,.005,(1,0,.82*i))
 panel('Scarf',[(-.094,0,1.441),(-.311,.148,1.38),(-.482,.149,1.211+i*.108),(-.701,.133,1.08+i*.165)],[.066,.104,.07,.003],sun,axis=(0,0,1))
loft('Cowl',[(0,0,1.355,.15,.207,.057),(0,0,1.429,.234,.284,.017),(0,0,1.487,.229,.305,-.026),(0,0,1.532,.212,.295,.019)],sun,gold)
A=V((-.088,.117,.933));B=V((-.294,.133,1.253))
rod(A,B,.076,hide,.096)
rod(B,B+V((-.014,0,.026)),.101,gold)
def feather(c,d):
 u=d.normalized();v=V((u.z,0,-u.x))
 for i in [-1,1]:mesh('Fletching',[c,c+u*.135,c+u*.108+v*.036*i,c+u*.015+v*.028*i],[(0,1,2,3)],sun,False,.006)
for i in range(3):
 c=B+V((-.137+.078*i,0,.222+.043*(i%2)));rod(B+V((i*.045-.045,0,0)),c,.008,hide);feather(c,c-B)
slot='Forearm.L'
u=(L-R).normalized();v=V((-u.z,0,u.x)).normalized()
for i in [-1,1]:
 path=[L+v*(i*h)+u*w for h,w in [(0,0),(.14,.019),(.276,.074),(.436,.011),(.626,-.104),(.723,-.072)]]
 line('Recurve',path,.019,hide,smooth=True)
 line('Gilt spine',[p+u*.016 for p in path],.008,gold,smooth=True)
 for j in [1,2,4]:rod(path[j],path[j+1],.037,gold,.009)
 line('String',[path[-1],R],.0037,edge)
rod(R,L+u*.268,.008,ray);rod(L+u*.192,L+u*.302,.035,ray,0,k=5);feather(R,u)
start(5,'05 Astral',2.949,.324,.015,arc,(-.625,-.125,1.56),(.625,-.125,1.56))
pose('Thigh.L',(.78,-.38,-.67));pose('Shin.L',(-.47,.51,-.66));pose('Foot.L',(0,-.44,-1))
slot='Spine'
for i in [-1,1]:
 for j in [0,1]:
  panel('Split cloak',[(.079*i,-.065,1.457),(.05*i,-.106,1.108),((.687-.147*j)*i,.093,.982),((.484-.243*j)*i,.174,.676-.19*j)],[.073,.123,.202,.002],purple,silver if not j else None,.049,(1,0,i*.48))
mantle(purple,silver)
back_drape(False)
gem((0,-.164,1.443),.042,.073,violet,silver)
slot='Root'
for i in [-1,1]:
 aura(V((.54*i,-.105,-.193)),(.51,.023,1),10)
 aura(V((.47*i,-.12,1.834)),(.5,.019,1),6)
def link(c,u,v,m):
 line('Chain link',[c+u*.049*cos(a)+v*.022*sin(a) for a in angles(16)],.008,m,True)
def crystal(c,h):
 rows=[ring(c+V((0,0,h*z)),w*h,k=5) for z,w in [(-1,.001),(0,.464),(.22,.444),(1,.001)]]
 grid('Shard',rows,violet,caps=True,soft=False)
 for k in [0,2,4]:line('Facet',[r[k] for r in rows],.0019,arc)
for i in [-1,1]:
 def path(t):return V((i*(.506+.17*sin(t*3.45*pi+1.1)),.185*cos(t*3*pi)-.077,-.234+t*1.994))
 for k in range(46):
  t=k/45;u=(path(t+.001)-path(t-.001)).normalized();v=u.cross(V((0,1,0))).normalized()
  link(path(t),u,v if k%2 else u.cross(v)*.9+v*.435,arc if k%2 else violet)
 for x,y,z,h in [(.447,-.09,1.92,.151),(.696,.051,1.718,.064),(.614,-.184,.477,.105),(.33,-.147,.247,.063),(.493,-.281,-.185,.079)]:
  crystal(V((x*i,y,z)),h)
for k,a in enumerate(angles(64)):
 link(V((.659*cos(a),.659*sin(a),-.257)),V((-sin(a),cos(a),0)),V((0,0,1)) if k%2 else V((cos(a),sin(a),0)),arc if k%2 else violet)
crystal(V((0,-.652,-.23)),.094)
for o in (src,base):b.data.objects.remove(o,do_unlink=True)
slot=None;col=b.data.collections.new('Studio');s.collection.children.link(col)
grid('Cyclorama',[[(-15,y,z),(15,y,z)] for y,z in [(-10,-.004),(2,-.004),(3,.16),(4,1),(4.5,3),(4.5,10)]],mat('Mist','74788e'),False)
def aim(o,c,target):
 o.location=c;o.rotation_euler=(V(target)-V(c)).to_track_quat('-Z','Y').to_euler()
cam=obj('Portrait',b.data.cameras.new('Portrait'));s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=7.72
aim(cam,(-0,-14,2.87),(-0,0,1.184))
for c,p,w,color in [((-3,-4,6),415,4,(1,.85,.74)),((4,-3,4),230,4,(.73,.83,1)),((0,2.4,4),610,4,(.96,.87,1))]:
 d=b.data.lights.new('Softbox','AREA');d.energy=p;d.shape='DISK';d.size=w;d.color=color
 aim(obj('Softbox',d),c,(0,0,1))
s.world=b.data.worlds.new('Ambient');s.world.color=(.235,.235,.32)
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=24;s.cycles.use_denoising=True;s.cycles.max_bounces=4
s.render.resolution_x=2600;s.render.resolution_y=1040;s.render.resolution_percentage=100
s.render.film_transparent=False;s.render.image_settings.file_format='PNG';s.render.filepath=str(out/'Heroes.png')
s.view_settings.view_transform='AgX';s.view_settings.look='AgX - Medium High Contrast';s.view_settings.exposure=0
tree=b.data.node_groups.new('Bloom','CompositorNodeTree');s.compositing_node_group=tree
tree.interface.new_socket(name='Image',in_out='OUTPUT',socket_type='NodeSocketColor')
a=tree.nodes.new('CompositorNodeRLayers');g=tree.nodes.new('CompositorNodeGlare');g.inputs['Type'].default_value='Fog Glow';g.inputs['Size'].default_value=.56;g.inputs['Threshold'].default_value=1.1
z=tree.nodes.new('NodeGroupOutput');tree.links.new(a.outputs[0],g.inputs[0]);tree.links.new(g.outputs[0],z.inputs[0])
for area in b.context.screen.areas:
 if area.type=='VIEW_3D':
  v=area.spaces.active;v.overlay.show_overlays=False;v.region_3d.view_perspective='CAMERA';v.region_3d.view_camera_zoom=10;v.shading.type='SOLID';v.shading.color_type='MATERIAL'
b.context.preferences.filepaths.save_version=0
if 'draft' in __import__('sys').argv:
 s.render.resolution_percentage=50;s.cycles.samples=3;s.render.filepath=str(out/'draft.png')
else:b.ops.wm.save_as_mainfile(filepath=str(out/'Heroes.blend'))
if 'model_only' not in __import__('sys').argv:b.ops.render.render(write_still=True)


