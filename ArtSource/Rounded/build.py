import bpy as b, bmesh, numpy as np
from pathlib import Path
from math import *
from mathutils import Vector as V, Matrix as M
here=Path(__file__).resolve().parent
out=here.parents[1]/'Assets/Art/Rounded'
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
s.render.fps=30
b.context.preferences.filepaths.save_version=0
# Shared swatch atlas. Local patch coordinates reuse the same woven/metal finishes.
colors='f9faff 151427 ffb436 ffe597 d52337 94233a 613629 adbcdc 2248b8 132778 34baff 70e7ff 28ae8e 86ebbd fff5de 14d779 ffa514 ffd449 59269a 321965 b255fa e0aaff ff6420 657299'.split()
img=b.data.images.new('HeroAtlas',512,512,alpha=False)
pixels=np.ones((512,512,4),dtype=np.float32)
y,x=np.mgrid[0:128,0:128]/127
for i,h in enumerate(colors):
    j,k=divmod(i,6)
    tone=.88+.12*y+.03*np.sin(x*pi)
    if i in (2,3,7,23):tone=.76+.24*y+.18*np.exp(-((y-.67)*9)**2)
    if i in (0,1):tone=np.ones_like(y)
    pixels[j*128:(j+1)*128,k*85:(k+1)*85,:3]=(np.array(list(bytes.fromhex(h)))/255)**2.2*tone[:,:85,None]
img.pixels.foreach_set(pixels.ravel())
img.filepath_raw=str(out/'HeroAtlas.png'); img.file_format='PNG'; img.save();img.pack()
mat=b.data.materials.new('HeroAtlas');mat.use_nodes=True
tree=mat.node_tree;t=tree.nodes.new('ShaderNodeTexImage');t.image=img;t.location=(-520,200)
tree.links.new(t.outputs[0],tree.nodes['Principled BSDF'].inputs[0])
arm=b.data.armatures.new('Sanctuary')
rig=b.data.objects.new('Heroes',arm);s.collection.objects.link(rig)
b.context.view_layer.objects.active=rig;rig.select_set(True)
b.ops.object.mode_set(mode='EDIT')
def bone(n,a,d,p=None):
    q=arm.edit_bones.new(n);q.head=a;q.tail=d
    if p:q.parent=arm.edit_bones[p]
sides=[('L',1),('R',-1)]
bone('Root',(0,0,0),(0,0,.15))
bone('Hips',(0,0,.884),(0,0,1),'Root')
bone('Spine',(0,0,1),(0,0,1.15),'Hips')
bone('Chest',(0,0,1.15),(0,0,1.29),'Spine')
bone('Neck',(0,0,1.29),(0,0,1.37),'Chest')
bone('Head',(0,0,1.37),(0,0,1.69),'Neck')
bone('Crown',(0,0,1.69),(0,0,1.99),'Head')
bone('Cape',(0,.13,1.32),(0,.25,.68),'Spine')
# Name, knuckle station, length, lateral station, spread and thickness in sheet pixels.
finger_specs=[('Little',257,35,23.25,6.8,7.05),('Ring',261,39,7.75,2.5,7.7),
              ('Middle',261,43,-7.75,-1.4,7.95),('Index',260,41,-23.25,-6.4,7.8)]
def thumb_at(t):
    return (220+12*t+26*t*t,-15.5-47*t+13*t*t,352+29*t-14*t*t+5.6*sin(pi*t))
def digit_point(d,coords):
    x,y,z=coords
    return V((d*x/297,y/297,(734-z)/297))
def joints(label,a):return [label+str(j)+'.'+a for j in range(1,4)]
def finger_bones(label,a,d,fn):
    parent='Hand.'+a
    for n,u,v in zip(joints(label,a),(0,.44,.735),(.44,.735,1)):
        bone(n,digit_point(d,fn(u)),digit_point(d,fn(v)),parent)
        parent=n
arm_width=1.15
elbow_half=.18
elbow_steps=12
def elbow_name(j,a):
    return ('Arm' if j==0 else 'Forearm' if j==elbow_steps else f'Bend{j:02d}')+'.'+a
def elbow_x(j):
    return .505+elbow_half*(2*j/elbow_steps-1)
for a,d in sides:
    bone('Clavicle.'+a,(0,0,1.29),(d*.165,0,1.29),'Chest')
    bone('Arm.'+a,(d*.165,0,1.29),(d*.505,0,1.29),'Clavicle.'+a)
    bone('Axilla.'+a,(d*.255,0,1.24),(d*.295,0,1.24),'Arm.'+a)
    for j in range(1,elbow_steps):
        x=elbow_x(j)
        bone(elbow_name(j,a),(d*x,0,1.29),(d*(x+.02),0,1.29),'Arm.'+a)
    bone('Forearm.'+a,(d*.505,0,1.29),(d*.785,0,1.29),'Arm.'+a)
    bone('Twist.'+a,(d*.602,0,1.29),(d*.785,0,1.29),'Forearm.'+a)
    bone('Hand.'+a,(d*.785,0,1.29),(d*.875,0,1.29),'Forearm.'+a)
    for label,root,length,y,fan,width in finger_specs:
        finger_bones(label,a,d,lambda t:(root+length*t,y+fan*t,351+1.7*t*t))
    finger_bones('Thumb',a,d,thumb_at)
    bone('Grip.'+a,(d*.91,0,1.29),(d*.91,0,1.42),'Hand.'+a)
    bone('Pelvis.'+a,(0,0,.884),(d*.136,0,.81),'Hips')
    bone('Thigh.'+a,(d*.136,0,.81),(d*.136,0,.442),'Pelvis.'+a)
    bone('Shin.'+a,(d*.136,0,.442),(d*.136,0,.13),'Thigh.'+a)
    bone('Foot.'+a,(d*.136,0,.13),(d*.136,-.22,.065),'Shin.'+a)
bone('Blade',(-.91,0,1.29),(-.91,0,1.45),'Grip.R')
bone('String',(.91,0,1.29),(.91,0,1.39),'Grip.L')
bone('Arrow',(.91,.097,1.29),(.91,-.55,1.29),'String')
bone('Focus',(0,-.42,1.14),(0,-.42,1.29),'Spine')
b.ops.object.mode_set(mode='OBJECT')
rig.show_in_front=False
meshes=[]
def start():
    global verts,faces,uv,weights,inks
    verts=[];faces=[];uv=[];weights=[];inks=[]
def finish(name):
    me=b.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    ob=b.data.objects.new(name,me);s.collection.objects.link(ob);ob.parent=rig
    me.materials.append(mat)
    tex=me.uv_layers.new(name='Atlas')
    mask=me.color_attributes.new(name='Mask',type='BYTE_COLOR',domain='POINT')
    for idx,ink in enumerate(inks):mask.data[idx].color=(float(ink==1),0,0,1)
    for p,coords in zip(me.polygons,uv):
        p.use_smooth=True
        for l,c in zip(p.loop_indices,coords):tex.data[l].uv=c
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    for i,w in enumerate(weights):
        assert abs(sum(w.values())-1)<1e-5 and len(w)<=4
        for n,f in w.items():
            assert n in arm.bones
            if f>0:(ob.vertex_groups.get(n) or ob.vertex_groups.new(name=n)).add([i],f,'REPLACE')
    ob.modifiers.new('Skin','ARMATURE').object=rig
    meshes.append(ob);print(name,len(verts),len(faces))
def grid(rows,c,w,wrap=True,caps=True):
    base=len(verts);m=len(rows);n=len(rows[0]);N=n if wrap else n-1
    for j,row in enumerate(rows):
        for p in row:
            verts.append(tuple(p));inks.append(c)
            weights.append({w:1} if isinstance(w,str) else w(j,V(p)))
    def face(indices,coords):
        faces.append(indices);uv.append([((c%6*85+8+69*u)/512,(c//6*128+9+110*v)/512) for u,v in coords])
    for j in range(m-1):
        for i in range(N):
            a=base+j*n+i;z=base+j*n+(i+1)%n
            face([a,z,z+n,a+n],[(u/N,v/(m-1)) for u,v in [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]])
    if caps:
        for j in (0,m-1):face([base+j*n+i for i in range(n)],[(.5+.49*cos(t),.5+.49*sin(t)) for t in angles(n)])
def angles(n):return [tau*i/n for i in range(n)]
def ring(x,y,z,r,h,n=20):return [V((x+r*cos(t),y+h*sin(t),z)) for t in angles(n)]
def loft(rows,c,w,n=20):grid([ring(*row,n) for row in rows],c,w)
def ball(p,r,c,w,n=14,m=9):
    if type(r)!=tuple:r=(r,)*3
    x,y,z=p;a,h,k=r
    loft([(x,y,z+k*sin(t),a*cos(t),h*cos(t)) for t in np.linspace(-1.55,1.55,m)],c,w,n)
def tube(path,r,c,w,n=8):
    path=list(map(V,path));rows=[];v=None
    for i,p in enumerate(path):
        u=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
        if v is None:v=u.orthogonal()
        v=(v-u*v.dot(u)).normalized();z=u.cross(v)
        rows.append([p+(v*cos(t)+z*sin(t))*(r[i] if isinstance(r,list) else r) for t in angles(n)])
    grid(rows,c,w)
def loop(path,r,c,w):tube(path+[path[0]],r,c,w)
def mix(a,b,t):
    t=min(1,max(0,t));return {a:1-t,b:t}
exec((here/'cage.py').read_text(encoding='utf-8-sig'))
head='Head';sp='Spine';cape='Cape';R='Grip.R';L='Grip.L';focus='Focus'
def collar(c,j):
    loft([(0,0,1.238,.322,.184),(0,0,1.27,.304,.186),(0,0,1.345,.225,.16),(0,0,1.396,.128,.127)],c,sp,32)
    for z,r,h in [(1.238,.322,.184),(1.396,.128,.127)]:loop(ring(0,0,z,r,h,32),.009,2,sp)
    ball((0,-.185,1.297),(.066,.034,.067),2,sp)
    ball((0,-.212,1.298),(.045,.023,.046),j,sp)
def cloak(c,length,split=0):
    rows=[]
    for t in np.linspace(0,1,12):
        rows.append([V((x*(.208+.244*t),.076+.245*t+(.075-.15*abs(x))+.024*cos(x*pi*4)*t,1.338-length*t+split*t**3*(1-abs(x))+.035*x*x)) for x in np.linspace(-1,1,25)])
    grid(rows,c,cape,False,False)
    tube([r[0] for r in rows]+rows[-1][1:]+[r[-1] for r in rows[-2::-1]],.011,2,cape)
def waist(j,p):
    return mix('Hips','Spine',(p.z-.882)/.222)
def belt():
    loft([(0,-.022,.905,.277,.25),(0,-.023,.927,.274,.247),(0,-.031,1.006,.256,.228)],6,waist,32)
    loop([(-.068,-.278,.914),(.068,-.278,.914),(.068,-.264,1),(-.068,-.264,1)],.014,2,waist)
    tube([(0,-.278,.959),(.069,-.278,.959)],.009,2,waist)
def cuffs():
    for a,d in sides:
        for x1,x2,r,c in [(.597,.699,.079,6),(.591,.613,.083,2),(.69,.712,.074,2)]:
            # Keep the rigid cuff on the straight part beyond the bend.
            shift=elbow_x(elbow_steps)-.591
            tube([(d*(x1+shift),0,1.29),(d*(x2+shift),0,1.29)],r*arm_width,c,'Forearm.'+a,16)
def jewel(x,y,z,r,c,w):
    loft([(x,y,z-r*1.6,.002,.002),(x,y,z,r,r),(x,y,z+r*1.45,.002,.002)],c,w,6)
def star(x,y,z,r,w):
    path=[(x+sin(t)*k,y,z+cos(t)*k) for i,t in enumerate(angles(10)) for k in [r if i%2==0 else r*.46]]
    grid([path,[(x+(u-x)*.01,y-.026,z+(v-z)*.01) for u,_,v in path]],2,w,True,False)
start()
belt();cuffs()
loft([(0,0,z,r,r) for z,r in [(1.749,.305),(1.757,.312),(1.81,.296),(1.843,.277),(1.85,.267)]],4,head,36)
ball((.268,.099,1.799),.064,4,head)
for d in [1,-1]:
    rows=[[(.261+.44*t,.11+.046*sin(pi*t),1.795+d*t*.123+.045*sin(t*6)+h*(.046-.018*t)) for h in [-1,1]] for t in np.linspace(0,1,15)]
    grid(rows,4,head,False,False);tube([r[0] for r in rows],.005,2,head)
loft([(.217,0,z,r,r) for z,r in [(1.226,.169),(1.292,.17),(1.358,.139),(1.404,.087),(1.426,.015)]],4,sp)
loop(ring(.217,0,1.23,.174,.174),.018,2,sp);star(.217,-.17,1.301,.053,sp)
def grip(x):return lambda u,v,z:(x+u,v,1.29+z)
p=grip(-.91)
R='Blade'
tube([p(0,0,-.37),p(0,0,.138)],.026,6,R)
ball(p(0,0,-.367),.048,2,R)
tube([p(-.19,0,.213),p(-.132,0,.153),p(0,0,.137),p(.132,0,.153),p(.19,0,.213)],.041,2,R,10)
jewel(-.91,-.051,1.44,.048,4,R)
grid([[p(u*r,v*r,z) for u,v in [(-1,0),(-.72,-.22),(0,-.32),(.72,-.22),(1,0),(.72,.22),(0,.32),(-.72,.22)]] for z,r in [(.156,.096),(.256,.133),(.954,.115),(1.172,.002)]],7,R)
for d in [-1,1]:
    tube([p(0,d*h,z) for h,z in [(.036,.185),(.044,.26),(.039,.94),(.012,1.1)]],[.014,.023,.019,.002],22,R)
finish('Warrior');R='Grip.R'
start()
cloak(8,.59);collar(8,10)
loft([(0,0,1.844,.278,.278),(0,0,1.834,.412,.393),(0,0,1.823,.488,.446),(0,0,1.839,.492,.45),(0,0,1.882,.33,.31),(0,0,1.928,.265,.263)],8,head,36)
loop(ring(0,0,1.831,.493,.451,40),.012,2,head)
tube([(0,0,1.857),(0,0,1.96),(.042,0,2.072),(.13,0,2.188),(.232,0,2.238),(.321,0,2.205),(.373,0,2.131),(.438,0,2.127),(.474,0,2.166)],[.292,.257,.206,.146,.082,.048,.034,.018,.002],8,head,28)
loop(ring(0,0,1.915,.277,.274,32),.019,2,head)
star(.038,-.288,1.944,.099,head)
ball((-.91,0,1.526),.103,10,R,22,14)
tube([(-.91,0,1.56),(-.924,0,1.641),(-.875,0,1.71),(-.894,0,1.759)],[.081,.062,.031,.002],11,R,14)
for d in [-1,1]:loop([(-.91+.178*cos(t),.148*sin(t),1.524+.065*d*cos(t)) for t in angles(32)],.008,2,R)
finish('Mage')
start()
cloak(12,.518,.123);collar(13,15)
loop(ring(0,0,2.095,.239,.239,40),.022,2,head)
for d in [-1,1]:
    tube([(0,-.18,1.258),(.112*d,-.2,1.166),(.232*d,-.151,1.082)],[.038,.055,.005],14,sp,12)
tube([p(0,0,-.564),p(0,0,.572)],.026,2,R,12)
jewel(-.91,0,.73,.037,2,R)
for z,r in [(.51,.054),(.584,.079),(-.51,.039)]:ball(p(0,0,z),(r,r,r*.65),2,R)
for t in angles(7):
    tube([p(k*cos(t),k*sin(t),z) for k,z in [(.02,.56),(.079,.62),(.127,.702),(.154,.747)]],[.031,.054,.043,.002],14,R,10)
jewel(-.91,0,2.067,.077,15,R)
finish('Healer')
start()
belt();cuffs();cloak(16,.611,.17)
# Hood surrounds the face with an open, gold-piped rim.
rows=[]
for t in np.linspace(-.7,1.55,21):
    rows.append([(.391*cos(t)*cos(u),.413*sin(t)+.026,.0+1.698+.369*cos(t)*sin(u)+.075*max(sin(u),0)**6*cos(t)) for u in angles(36)])
grid(rows,16,head,True,False);loop(rows[0],.016,2,head)
tube([(-.198,-.188,.982),(-.133,-.222,1.049),(-.048,-.222,1.131),(.048,-.186,1.219),(.14,-.138,1.304),(.19,-.042,1.354),(.192,.067,1.34)],.03,6,waist,12)
tube([(-.072,.331,.855),(.298,.329,1.499)],.102,6,sp,16)
tube([(.286,.329,1.478),(.308,.329,1.523)],.113,2,sp,16)
for i in range(3):
    x=.281+.066*i
    tube([(x-.079,.333,1.44),(x+.072,.333,1.688+i*.043)],.012,6,sp)
    tube([(x,.333,1.585+i*.043),(x+.072,.333,1.708+i*.043)],.033,14,sp)
for d in [-1,1]:
    path=[(.91,y,1.29+d*z) for y,z in [(0,.112),(-.015,.157),(-.094,.265),(-.06,.389),(.065,.565),(.097,.55),(.046,.609)]]
    tube(path,[.027,.042,.043,.028,.018,.025,.006],2,L,12)
    tube([path[-2],(.91,.097,1.29)],.005,3,lambda j,p:{L if j==0 else 'String':1},6)
tube([(.91,0,1.17),(.91,0,1.41)],.026,6,L)
tube([(.91,.097,1.29),(.91,-.841,1.29)],.009,3,'Arrow')
tube([(.91,-.785,1.29),(.91,-.937,1.29)],[.046,.002],2,'Arrow',6)
tube([(.91,.012,1.29),(.91,-.093,1.29)],[.02,.009],14,'Arrow',6)
finish('Archer')
start()
cloak(18,.875,.324);collar(18,20);cuffs()
for d in [-1,1]:
    rows=[[(d*(.064+.345*t),-.178+.208*t,1.304+.28*t), (d*(.098+.311*t),.134,1.304+.28*t)] for t in np.linspace(0,1,9)]
    grid(rows,19,sp,False,False);tube([r[0] for r in rows],.012,2,sp)
    for z,c in [(1.045,18),(1.066,3),(1.09,14)]:
        grid([[(0,y,z),(.224*d,y,z+.064)] for y in [-.557,-.292]],c,focus,False,False)
    for y in [-.557,-.292]:tube([(0,y,1.045),(.23*d,y,1.109)],.012,2,focus)
    tube([(.23*d,-.557,1.109),(.23*d,-.292,1.109)],.012,2,focus)
    for i in range(6):loop([((.038+.061*i+.039*cos(t))*d,-.43+.017*sin(t)*(i%2),1.016-.072*sin(i*pi/5)+.019*sin(t)) for t in angles(12)],.007,20,focus)
jewel(0,-.42,1.338,.085,20,focus)
loop(ring(0,-.42,1.338,.137,.137,24),.006,21,focus)
finish('Warlock')

def rot(axis,deg):return M.Rotation(radians(deg),3,axis)
def X(d):return rot('X',d)
def Y(d):return rot('Y',d)
def Z(d):return rot('Z',d)
def align(a,v):return V(a).rotation_difference(V(v)).to_matrix()
def animate(name,end,wind=0,release=0,mode=""):
    action=b.data.actions.new(mode+name);action.use_fake_user=True
    rig.animation_data_create().action=action
    for f in range(end+1):
        # All matrices below are armature-space transforms from the straight bind pose.
        poses={}
        def setbone(n,q,pt=None):
            bone=arm.bones[n]
            if pt is None:pt=poses[bone.parent.name]@bone.head_local if bone.parent else bone.head_local
            poses[n]=M.Translation(pt)@q.to_4x4()@M.Translation(-bone.head_local)
        phase=tau*f/end
        walk=name=='Walk';run=name=='Run';moving=walk or run
        step=cos(phase) if moving else 0
        breath=(1-cos(phase))*.5 if not moving else 0
        def ease(u):return .5-.5*cos(pi*max(0,min(u,1)))
        load=ease(f/wind)*(1-ease((f-wind)/(release-wind))) if wind else 0
        hit=ease((f-wind)/(release-wind))*(1-ease((f-release)/(end-release))) if wind else 0
        power=load+hit
        lean=(18 if run else 5 if walk else 2*breath)+load*7+hit*(15 if name in ('Punch','Slash','Fireball') else -6)
        twist=(load-hit)*(-26 if name in ('Slash','Punch','Fireball') else 12)
        upper=X(lean)@Z(twist+step*7)
        setbone('Root',X(0));setbone('Hips',Z(-step*4),(0,0,.884+.012*breath-.043*power))
        setbone('Spine',upper);setbone('Chest',upper)
        setbone('Neck',X(.64*lean)@Z(twist*.62))
        for side,sign in sides:setbone('Clavicle.'+side,upper)
        setbone('Head',X(.23*lean)@Z(twist*.23))
        setbone('Crown',X(.23*lean)@Z(twist*.23))
        for side,sign in sides:setbone('Pelvis.'+side,Z(-step*4))
        setbone('Cape',X((34 if run else 15 if walk else 4)+6*step+8*power))
        setbone('Focus',X(-12*hit), (0,-.5-.086*hit,1.055+.019*breath+.12*hit))
        hands={}
        for a,d in reversed(sides):
            T,K,P,A,F,H,G=[q+'.'+a for q in ('Thigh','Shin','Foot','Arm','Forearm','Hand','Grip')]
            stride=(41 if run else 25)*step*d
            bend=(max(0,-sin(phase)*d) if moving else 0)*(81 if run else 42)
            thigh=-stride-bend*.44-5+power*(d*-24-12)
            shin=thigh+9+bend+power*23
            setbone(T,Y(-d*(3+power*10))@X(thigh))
            setbone(K,Y(-d*(3+power*10))@X(shin))
            setbone(P,X(-min(0,stride)*.57-max(0,stride)*.25+bend*.6+max(0,shin-14)*power*.64))
            swing=step*d*(41 if run else 24)
            u=V((.49*d,.08+radians(swing),-1))
            v=V((.21*d,-.86+radians(swing),-.61))
            if not moving and d<0:v=V((-.27,-1,-.22))
            if run:v=V((.19*d,-1,-radians(swing)+.24))
            def target(pair):
                nonlocal u,v
                u=u.normalized().lerp(V(pair[0]).normalized(),pair[2])
                v=v.normalized().lerp(V(pair[1]).normalized(),pair[2])
            if name in ('Punch','Slash','Fireball'):
                if d<0:
                    target(((-.75,.57,.35 if name=='Slash' else -.43),(-.18,-.7,.92),load))
                    target(((-.06,-1,.02),(.34,-1,.09),hit))
                elif name=='Slash':
                    target(((.32,-.73,.22),(-.92,-.12,.96),load))
                    target(((-.46,-1,-.12),(-.54,-1,.29),hit))
                else:
                    target(((.5,-.68,-.3),(.13,-1,.5),load))
                    target(((.64,.76,-.54),(.46,-.46,-.61),hit))
            elif name=='Shoot':
                if d>0:target(((.12,-1,.14),(-.22,-1,.05),power))
                else:
                    target(((-.92,.08,.13),(.69,-1,.19),load))
                    target(((-.98,.36,.02),(.4,-.78,.35),hit))
            elif name in ('Heal','Bless'):
                target(((d*.67,-.3,-.83),(-d*.47,-.93,.4),load))
                target(((d*.8,-.36,.22),(d*.45,-.57,.87),hit))
            if name=='Slash' and d>0:
                shoulder=poses['Spine']@arm.bones[A].head_local
                goal=hands[-1]+Z(6)@X(12-64*load+60*hit)@Y(-19)@Z(52*hit)@V((0,0,-.222))
                diff=goal-shoulder
                length=min(.724,max(.09,diff.length));axis=diff.normalized()
                along=(length**2+.34**2-.385**2)/(2*length)
                pole=V((1,0,-1));pole=(pole-axis*axis.dot(pole)).normalized()
                elbow=axis*along+pole*sqrt(max(0,.34**2-along**2))
                target((elbow,axis*length-elbow,power))
            grip=(d<0 and (mode=='Right' or name in ('Heal','Slash'))) or (d>0 and (mode=='Bow' or name=='Shoot'))
            if name=='Shoot' and d>0:
                v=v.lerp(V((.18,-1,-.16)),1-power)
            if grip and moving:
                # Keep the wrist forward of the elbow while armed.
                u.y*=.42;v=V((.18*d,-1,-.18+.22*swing/40))
            if grip and not power and not moving:v=V((.19*d,-1,-.16))
            # Keep both shafts straight. Only the short fillet around the pivot
            # bends; reserve a small clearance above the skin radius.
            u=u.normalized();v=v.normalized()
            down=max(0,-u.dot(upper@V((0,0,1))))
            upper_q=align((d,0,0),u)
            setbone(A,upper_q)
            poses[A].translation+=upper@V((d*(.049+.0654*(arm_width-1))*down**2,0,0))
            # Correct only the medial surface as the arm closes against the ribs.
            poses['Axilla.'+a]=M.Translation(upper@V((d*.022*down**2,0,-.029*down)))@poses[A]
            axis=u.cross(v)
            angle=atan2(axis.length,u.dot(v))
            if axis.length<1e-6:axis=u.orthogonal()
            axis.normalize()
            armq=M.Rotation(angle,3,axis)@upper_q
            setbone(F,armq)
            elbow=poses[A]@arm.bones[F].head_local
            normal=axis.cross(u)
            reach=min(elbow_half,max(.041,.073*arm_width*tan(angle/2)))
            for j in range(1,elbow_steps):
                offset=elbow_x(j)-.505
                if offset<=-reach or angle<1e-5:
                    phi=0
                    pt=elbow+u*offset
                elif offset>=reach:
                    phi=angle
                    pt=elbow+v*offset
                else:
                    phi=angle*(.5+.5*offset/reach)
                    radius=reach/tan(angle/2)
                    pt=elbow+u*(radius*sin(phi)-reach)+normal*(radius*(1-cos(phi)))
                # A small outer elbow landmark during flexion, fading to zero
                # on both shafts and at full extension. Keep ring radii intact.
                crown=max(0,1-abs(offset)/.072)**2
                pt+=(u-v)*(.007*crown)
                setbone(elbow_name(j,a),M.Rotation(phi,3,axis)@upper_q,pt)
            weapon=Y(-14 if d<0 and (mode=='Right' or name=='Heal') else 0)@X(12+power*8 if d<0 and name=='Heal' else 0)@Z(0 if name=='Shoot' or d<0 else 45)
            blade=Z(6)@X(12-64*load+60*hit)@Y(-19)@Z(52*hit)
            palm=armq@X(-54)
            if grip:
                axis=(blade if name=='Slash' else weapon)@V((0,0,1))
                forward=v.normalized()
                projected=forward-axis*axis.dot(forward)
                if projected.length<.01:projected=axis.orthogonal()
                forward=forward.lerp(projected.normalized(),.96).normalized()
                lateral=-(axis-forward*axis.dot(forward)).normalized()
                palm=M((forward*d,lateral,(forward*d).cross(lateral))).transposed()
            elif name=='Punch':palm=armq@X(-50+43*power)
            elif name in ('Fireball','Heal','Bless'):palm=armq@X(-54-81*power)
            elif name=='Shoot':palm=armq@X(-82)
            # Distribute only axial roll along the forearm. Flexion stays at the wrist.
            roll=(armq.transposed()@palm).to_quaternion().to_swing_twist('X')[1]
            setbone('Twist.'+a,armq@X(degrees(roll)*.54))
            setbone(H,palm)
            draw=ease(f/10)*(1-ease((f-12)/3)) if name=='Shoot' else 0
            for k,(label,root,length,y,fan,width) in enumerate(finger_specs):
                relaxed=V((18-3*k,24-4*k,12-2*k))
                spread=0
                if grip:
                    angles3=V((56-1.5*k,63+1*k,53))
                elif name in ('Punch','Slash'):
                    angles3=relaxed.lerp(V((78,85,55)),power)
                elif name=='Shoot':
                    angles3=relaxed.lerp(V((52,76,44)) if k<3 else V((30,62,41)),draw)
                elif name in ('Fireball','Heal','Bless'):
                    angles3=relaxed.lerp(V((2-k*2,9-k,6)),power);spread=(1.5-k)*power*4
                else:angles3=relaxed*(1+.4*run+.07*breath)
                cumulative=0
                for n,angle in zip(joints(label,a),angles3):
                    cumulative+=angle
                    straighten=1 if grip else power if name in ('Punch','Slash') else draw
                    setbone(n,palm@Z(d*spread)@Y(d*cumulative)@Z(-d*degrees(atan2(fan,length))*straighten))
            close=1 if grip else (power if name in ('Punch','Slash') else draw if name=='Shoot' else .1)
            for j,n in enumerate(joints('Thumb',a)):
                rest=arm.bones[n]
                ray=rest.tail_local-rest.head_local
                to=V(((.54,.93,.60)[j]*d,(-.29,.39,.81)[j],(-.82,-.34,.04)[j]))
                dest=ray.normalized().lerp(to.normalized(),close)
                setbone(n,palm@align(ray,dest))
            handle=poses[F]@V((.89*d,0,1.29)) if grip else None
            setbone(G,weapon,handle)
            hands[d]=poses[G]@arm.bones[G].head_local
        setbone('Blade',blade if name=='Slash' else Y(-14))
        draw=ease(f/11)*(1-ease((f-12)/2)) if name=='Shoot' else 0
        nock=(poses['Grip.L']@V((.91,.097,1.29))).lerp(poses['Forearm.R']@V((-.907,0,1.29)),draw)
        setbone('String',X(0),nock)
        direction=(hands[1]-nock+V((-.074,0,.12))).normalized()
        setbone('Arrow',align((0,-1,0),direction),nock)
        def sole(side,d):
            return min((poses['Foot.'+side]@V((d*.136,y,z))).z for y,z in [(-.188,0),(.096,0),(-.228,.017),(.138,.025),(-.247,.072),(.152,.067)])
        if power:
            # Solve trailing knee flexion against the planted lead foot.
            lead=sole('L',1)
            lo,hi=0,72
            for _ in range(12):
                back=(lo+hi)*.5
                setbone('Shin.R',Y(3+power*10)@X(back))
                setbone('Foot.R',X(16*power))
                if sole('R',-1)<lead:lo=back
                else:hi=back
        floor=min(sole(a,d) for a,d in sides)
        lift=.074*max(0,-cos(phase*2)) if run else 0
        for n in poses:
            if n!='Root':poses[n].translation.z+=lift-floor
        for q in rig.pose.bones:
            bone=q.bone
            world=poses[q.name]@bone.matrix_local
            parent=poses[q.parent.name] if q.parent else M.Identity(4)
            local=(parent@bone.matrix_local).inverted()@world
            rotq=local.to_quaternion()
            if f and q.rotation_quaternion.dot(rotq)<0:rotq.negate()
            q.rotation_quaternion=rotq;q.location=local.translation
            if q.name=='Arrow':
                amount=max(.0001,ease((f-4)/4)*(1-ease((f-12)/1))) if name=='Shoot' else .0001
                q.scale=(amount,)*3
                q.keyframe_insert('scale',frame=f,group=q.name)
            q.keyframe_insert('rotation_quaternion',frame=f,group=q.name)
            q.keyframe_insert('location',frame=f,group=q.name)
    return action
idle=animate('Idle',60)
animate('Walk',24);animate('Run',16)
for args in [('Punch',18,5,8),('Slash',26,9,13),('Shoot',22,11,13),('Fireball',23,8,12),('Heal',30,10,16),('Bless',32,12,18)]:animate(*args)
for mode in ['Right','Bow']:
    for gait,end in [('Idle',60),('Walk',24),('Run',16)]:animate(gait,end,mode=mode)
rig.animation_data.action=idle
s.frame_start=0;s.frame_end=60;s.frame_set(0)
if '--hands' in __import__('sys').argv:
    exec((here/'hands.py').read_text(encoding='utf-8-sig'))
    raise SystemExit(0)
if '--draft' in __import__('sys').argv:
    exec((here/'inspect_mesh.py').read_text(encoding='utf-8-sig'))
    raise SystemExit(0)
# Export the neutral skeleton, independent of the action at frame zero.
# The FBX exporter bakes all saved actions separately.
def neutral_pose():
    rig.animation_data.action=None
    for pb in rig.pose.bones:
        pb.matrix_basis=M.Identity(4)
    b.context.view_layer.update()
neutral_pose()
# Generic importers may sample the first take to initialize the node transforms.
# Keep this reference take outside the gameplay controller.
rest_action=b.data.actions.new('00_Rest')
rest_action.use_fake_user=True
rig.animation_data.action=rest_action
for pb in rig.pose.bones:
    for frame in (0,1):
        for channel in ('location','rotation_quaternion','scale'):
            pb.keyframe_insert(channel,frame=frame,group=pb.name)
neutral_pose()
b.ops.export_scene.fbx(filepath=str(out/'Heroes.fbx'),object_types={'ARMATURE','MESH'},add_leaf_bones=False,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=True,bake_anim_simplify_factor=.1,mesh_smooth_type='FACE',path_mode='STRIP')
neutral_pose()
for ob in meshes[1:]:ob.hide_set(True);ob.hide_render=True
arm.pose_position='REST'
rig.hide_set(True)
b.context.view_layer.objects.active=body_obj
for label,axis in [('Front',0),('Side',pi/2),('Back',pi)]:
    data=b.data.cameras.new(label)
    data.type='ORTHO';data.ortho_scale=2.33
    camera=b.data.objects.new(label,data);s.collection.objects.link(camera)
    camera.location=(10*sin(axis),-10*cos(axis),1)
    camera.rotation_euler=(pi/2,0,axis)
    camera.hide_set(True)
    if label=='Front':s.camera=camera
s.render.resolution_x=s.render.resolution_y=1200
s.world=b.data.worlds.new('Daylight')
s.world.color=(.87,.92,1)
s.render.engine='CYCLES';s.cycles.samples=12
for area in b.context.screen.areas:
    if area.type=='VIEW_3D':
        space=area.spaces.active
        space.shading.color_type='TEXTURE'
        space.overlay.show_floor=False
        space.region_3d.view_distance=3.45
        space.region_3d.view_location=V((0,0,1))
        space.region_3d.view_rotation=X(90).to_quaternion()
        space.region_3d.view_perspective='ORTHO'

b.ops.wm.save_as_mainfile(filepath=str(here/'Heroes.blend'))
arm.pose_position='POSE'
rig.hide_set(False)

# Render real evaluated poses, not the concept art.
for ob in meshes:ob.hide_render=True
for row,clips in enumerate([['Idle']*6,['Punch','Slash','Fireball','Heal','Shoot','Bless']]):
    for i,name in enumerate(clips):
        if not row:name={1:'RightIdle',3:'RightIdle',4:'BowIdle'}.get(i,name)
        rig.animation_data.action=b.data.actions[name]
        s.frame_set(([8,13,12,16,11,18][i] if row else 6))
        b.context.view_layer.update()
        for ob in [meshes[0]]+([meshes[i]] if i else []):
            ev=ob.evaluated_get(b.context.evaluated_depsgraph_get())
            copy=b.data.objects.new('Sample',b.data.meshes.new_from_object(ev));s.collection.objects.link(copy)
            copy.location=((i-2.5)*1.85,0,.12-row*2.78);copy.rotation_euler.z=.27 if not row else .86
s.world=b.data.worlds.new('Sky');s.world.use_nodes=True;s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.38,.62,.94,1)
b.ops.object.camera_add(location=(0,-15,-.14),rotation=(pi/2,0,0))
cam=s.camera=b.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=11.65
for pos,power in [((-4,-5,6),900),((4,-4,3),510),((2,2,5),720)]:
    b.ops.object.light_add(type='AREA',location=pos)
    light=b.context.object;light.data.energy=power;light.data.shape='DISK';light.data.size=6
    light.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
s.render.engine='CYCLES';s.cycles.samples=5;s.cycles.use_denoising=True
s.render.resolution_x=1664;s.render.resolution_y=828;s.render.resolution_percentage=100
s.render.filepath=str(here/'Preview.png')
b.ops.render.render(write_still=True)
