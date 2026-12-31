# Control cage in reference pixels. Origin at the midpoint of the soles.
# Longitudinal stations are measured in the three orthographic views.
def point(x,y,z,w):
    idx=len(verts)
    verts.append((x/297,y/297,(734-z)/297))
    weights.append({w:1} if isinstance(w,str) else w);inks.append(0)
    return idx

def quad(a,b,c,d):
    faces.append((a,b,c,d))
    uv.append([(.02,.03),(.126,.03),(.126,.225),(.02,.225)])

def bridge(a,b,omit=()):
    assert len(a)==len(b)
    for i in range(len(a)):
        if i not in omit:quad(a[i],a[(i+1)%len(a)],b[(i+1)%len(b)],b[i])

def cap(loop,w,sag=0):
    # Four-sided Coons patch, avoiding high-valence poles at the crown and soles.
    m=len(loop)//4
    P={}
    for i in range(m+1):
        P[i,0]=loop[i];P[m,i]=loop[m+i];P[i,m]=loop[3*m-i];P[0,i]=loop[-i]
    def at(x,y):return V(verts[P[x,y]])
    for i in range(1,m):
        for j in range(1,m):
            u=i/m;v=j/m
            p=at(i,0).lerp(at(i,m),v)+at(0,j).lerp(at(m,j),u)
            p-=at(0,0).lerp(at(m,0),u).lerp(at(0,m).lerp(at(m,m),u),v)
            z=734-p.z*297
            if sag:z=232-92.25*sqrt(max(0,1-(p.x*297/90.1)**2-((p.y*297+4)/91.4)**2))
            P[i,j]=point(p.x*297,p.y*297,z,w)
    for i in range(m):
        for j in range(m):quad(P[i,j],P[i+1,j],P[i+1,j+1],P[i,j+1])

def opening(rows,col,halfwidth,halfheight):
    # Start at the center of the right boundary, travel counter-clockwise.
    w=halfwidth;h=halfheight
    def at(x,y):return rows[h+y][(col+x)%len(rows[0])]
    return ([at(w,y) for y in range(h)]+[at(x,h) for x in range(w,-w,-1)]
            +[at(-w,y) for y in range(h,-h,-1)]+[at(x,-h) for x in range(-w,w)]
            +[at(w,y) for y in range(-h,0)])

def shape(t,power):return copysign(abs(t)**power,t)
start()
seams=set()
def cut(a,b):seams.add(tuple(sorted((a,b))))
def split(r):
    for a,b in zip(r,r[1:]+r[:1]):cut(a,b)
# Fingerless silhouette. The end is a hemisphere continuous with the forearm.
def attach_arm(d,a,socket):
    C,A,F=[name+'.'+a for name in ('Clavicle','Arm','Forearm')]
    # Straight tube concentric with the rest bones. Allow for subdivision shrinkage.
    tip_length=19.7
    radius=tip_length*arm_width
    stations=[elbow_x(j/2)*297 for j in range(2*elbow_steps+1)]
    profile=[(x,radius) for x in (56,62,70,82,92,*stations,210,224,238,250,259)]
    profile.extend((259+tip_length*sin(t),radius*cos(t)) for t in angles(32)[1:8])
    def ease_weight(t):
        t=min(1,max(0,t))
        return t*t*(3-2*t)
    split(socket)
    prev=socket
    for x,r in profile:
        # Preserve the existing socket and blend into the larger shaft.
        r-=(radius-tip_length)*ease_weight((78-x)/22)
        row=[]
        for t in angles(22):
            # Carry the shoulder crown along with the arm, hold the armpit to the chest.
            if x<90:
                medial=max(0,-sin(t))**3
                anchor=ease_weight((x-54)/10)*ease_weight((86-x)/16)
                w=mix(C,A,ease_weight((x-39+6*sin(t))/44)+.11*medial*anchor)
            else:
                q=(x/297-elbow_x(0))*elbow_steps/(2*elbow_half)
                j=min(elbow_steps-1,max(0,floor(q)))
                w=mix(elbow_name(j,a),elbow_name(j+1,a),q-j)
            if x<132:
                # Transfer the medial share only, leaving the shoulder cap untouched.
                falloff=ease_weight((x-76)/39)*ease_weight((132-x)/36)
                share=w.get(A,0)*max(0,-sin(t))**1.5*falloff
                if share>0:
                    w[A]-=share
                    w['Axilla.'+a]=share
            # Drop only the underside of the socket; fade out before the straight shaft.
            drop=15*max(0,-sin(t))**2*ease_weight((82-x)/26)
            row.append(point(d*x,r*cos(t),350.87-r*sin(t)+drop,w))
        bridge(prev,row)
        cut(prev[0],row[0])
        if x==259:split(row)
        prev=row
    pole=point(d*(259+tip_length),0,350.87,F)
    for i in range(0,22,2):
        quad(prev[i],prev[i+1],prev[(i+2)%22],pole)

trunk=[]
# row, half width, anterior and posterior side silhouettes
stations=[(525,75,57,46.5),(511,76,66,55.5),(494,77.5,73,61),(475,78.9,76,63),
 (453,75.6,74,58),(431,69.4,70,52),(409,63.4,64,46),(389,58,58,44),
 (378,55,54,43),(371,54,52,42),(362,53,50,41),(350,52,46,39),
 (338,51,40,36),(329,47,35,32),(326,37,31,30),(325,26,26,26),(322,20,23,22)]
for j,(z,r,f,h) in enumerate(stations):
    row=[]
    for i,t in enumerate(angles(32)):
        x=r*cos(t);y=(h-f)/2+(h+f)*sin(t)/2
        w=mix('Hips','Spine',(472-z)/66)
        if z>=475:
            w=mix('Pelvis.'+('L' if x>0 else 'R') if abs(x)>12 else 'Hips','Thigh.'+('L' if x>0 else 'R'),max(0,(z-471)/89)*min(1,abs(x)/42))
        if z<=409:w=mix('Spine','Chest',(409-z)/45)
        if z<=338:w=mix('Chest','Neck',(338-z)/14)
        if 9<j<13 and (min(i,abs(i-16),32-i)<3 or i in (3,13)):
            row.append(None);continue
        if 9<=j<=13 and abs(x)>34:
            w=mix('Chest','Clavicle.'+('L' if x>0 else 'R'),(abs(x)-34)/24)
        if j==0:
            z0=z-10*abs(cos(t))**2
        else:z0=z
        if j in (7,8,9,10):
            if j==7:x-=copysign(.9*max(0,1-(y/27)**2)**2,x)
            z0+={7:5,8:11,9:15,10:5}[j]*max(0,1-(y/31)**2)**2
        row.append(point(x,y,z0,w))
    if trunk:bridge(trunk[-1],row,{*range(29,32),*range(0,4),*range(12,19)} if 10<=j<=13 else ())
    if trunk:cut(trunk[-1][8],row[8])
    trunk.append(row)
split(trunk[-1])
# The neck and skull share a small recessed annulus.
last=trunk[-1]
for z,r,cy,ry in [(323.7,24,-4,25),(320.5,30,-4,31)]+[
    (232+93.2*sin(t),90.1*cos(t),-5+5*cos(t),91.4*cos(t))
    for t in np.linspace(1.112,-1.334,22)]:
    row=[point(r*cos(t),cy+ry*sin(t),z,'Crown' if z<232 else 'Head') for t in angles(32)]
    for i in (0,16):cut(last[i],row[i])
    bridge(last,row);last=row
split(last)
cap(last,'Crown',2.7)
# Common perineum, from the center front to the center back.
crotch=[trunk[0][24]]+[point(0,y,z,'Hips') for y,z in [(-32,541),(-4,546),(23,541)]]+[trunk[0][8]]
for a,d in sides:
    A,F,H,T,K,P,C=[q+'.'+a for q in ['Arm','Forearm','Hand','Thigh','Shin','Foot','Clavicle']]
    last=[trunk[0][(i if d==1 else 16-i)%32] for i in range(-8,9)]+crotch[-2:0:-1]
    split(last)
    for z,center,r,front,back in [(533,37.8,35.7,42,38),(546,39.1,33.6,40,38),
        (560,39.9,32.4,39,37),(578,40.7,31.6,37,37),(590,40.7,31.4,35,38),
        (597,40.6,31.1,34,38),(603,40.6,30.9,33.6,38),(610,40.5,30.7,33,38.6),
        (618,40.5,30.6,32,39),(640,40.5,30.3,29,41),(659,40.4,30.1,27,42),
        (670,40.5,30,27,43.6),(676,41,30.7,29,43),(681,41.4,31.6,45,43.5),
        (687,42.8,33.5,61,44),(697,44.3,37.6,70.7,45.3),(711,45.9,40.4,74.3,46.5),
        (722,46.6,39,74,45.5),(729,46.8,35.2,70,41.2),(733.7,46,29,63,35),(734,46,25,56,29)]:
        row=[]
        for i in range(-8,12):
            t=i*pi/10
            # Ease the upper leg loop into the crotch. More room on the knee extensor side.
            q=max(0,(560-z)/27)
            off=11*q*cos(t)
            y=(back-front)/2+(back+front)*.5*shape(sin(t),.84 if z>=687 else 1)
            w=mix('Hips',T,((z-off-471)/89)*min(1,(center+r*cos(t))/37+max(0,(z-533)/28)))
            if z>=578:w=mix(T,K,(z-576)/54)
            if z>=640:w=mix(K,P,(z-650)/40)
            row.append(point(d*(center+r*shape(cos(t),.86 if z>=691 else 1)),y,z-off,w))
        cut(last[18],row[18])
        if z==729:split(row)
        bridge(last,row);last=row
    cap(last,P)
    # Seven columns by four rows give the arm's original 22-edge shoulder.
    def shoulder(x,z):return trunk[11+z][(x if d==1 else 16-x)%32]
    socket=([shoulder(4,j) for j in range(2)]+[shoulder(j,2) for j in range(4,-3,-1)]
          +[shoulder(-3,j) for j in range(2,-2,-1)]+[shoulder(j,-2) for j in range(-3,4)]
          +[shoulder(4,j) for j in range(-2,0)])
    attach_arm(d,a,socket)

skin_count=len(verts)
for a,d in sides:
    eye=[]
    for t in [0,.013,.04,.1,.18,.26,.34,.42,.5,.58,.66,.74,.82,.9,.96,.99,1]:
        x=16.6+46*t
        z=238.7-20.7*t
        eye.append([(x*d/297,(-1-91*sqrt(1-(x/89.5)**2-((h-232)/93)**2))/297,(734-h)/297)
             for h in (z-3.4*sin(pi*t)**.68,z+min(17*t,8.2,23*(1-t))+.5)])
    grid(eye,1,'Head',False,False)
finish('Body')
body_obj=meshes[0]
body_obj.modifiers.new('Surface','SUBSURF').levels=1
body_obj.modifiers['Surface'].render_levels=1

# Mark cuts on the continuous cage, unwrap the white surface, keep dark eye islands in their tile.
b.ops.object.select_all(action='DESELECT')
b.context.view_layer.objects.active=body_obj
body_obj.select_set(True)
mesh=body_obj.data
for e in mesh.edges:e.use_seam=e.key in seams
b.ops.object.mode_set(mode='EDIT')
b.ops.mesh.select_all(action='SELECT')
b.ops.uv.unwrap(method='ANGLE_BASED',margin=.004)
b.ops.object.mode_set(mode='OBJECT')
for l in mesh.loops:
    tc=mesh.uv_layers.active.data[l.index]
    tc.uv=(.015+tc.uv.x*.135+(.166 if l.vertex_index>=skin_count else 0),.018+tc.uv.y*.21)
