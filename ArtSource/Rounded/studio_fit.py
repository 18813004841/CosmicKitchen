# Source mesh from Blender Studio, see StudioArm.md. Fit the existing quad loops
# to the shoulder, elbow, wrist and finger pivots without remeshing the hand.
import json
donor=json.loads((here/'StudioArm.json').read_text())
src=np.asarray(donor['positions'])
loops=donor['rings']
centers=np.array([src[r].mean(axis=0) for r in loops])
stations=np.r_[0,np.cumsum(np.linalg.norm(np.diff(centers,axis=0),axis=1))]
armpoints={}
for j,r in enumerate(loops):
    x=np.interp(stations[j],stations[[0,13,29]],[56,150,218])
    # Rotate each oblique transverse loop into the T-pose. Retain elbow relief.
    delta=src[r]-centers[j]
    normal=np.linalg.svd(delta,full_matrices=False)[2][-1]
    if normal[2]<0:normal=-normal
    up=np.cross([0,1,0],normal);up/=np.linalg.norm(up)
    across=np.cross(normal,up)
    for i,p in zip(r,delta):
        armpoints[i]=(x-.48*np.dot(p,normal),np.dot(p,across)*np.interp(j,[0,13,20,29],[.553,.57,.574,.672]),
             349.5-np.dot(p,up)*np.interp(j,[0,13,20,29],[.593,.542,.566,.745]))
ordered=sorted(loops[0],key=lambda i:atan2(349.5-armpoints[i][2],armpoints[i][1])%tau)
idx=min(range(22),key=lambda k:abs(armpoints[ordered[k]][2]-349.5) if armpoints[ordered[k]][1]>0 else 999)
ordered=ordered[idx:]+ordered[:idx]
sets={}
neighbors=[set() for _ in src]
for face,g in donor['faces']:
    sets.setdefault(g,set()).update(face)
    for i,k in zip(face,face[1:]+face[:1]):neighbors[i].add(k)
# Original sculpt face sets identify all three segments of each digit.
phalanges=[(281,286,276),(280,274,275),(277,279,272),(278,283,282),(359,285,284)]
def palm_coords(p):
    x,y,z=p
    u=890.5-z
    return np.array([218+.469*u,(y+16.6-.041*u)*.765,350-(x-328.2-.183*u)*.745])
fitted=np.array([armpoints.get(i,palm_coords(p)) for i,p in enumerate(src)])
digit_map={}
for k,segments in enumerate(phalanges):
    joint=[src[list(sets[a]&sets[b])].mean(0) for a,b in zip((273,*segments),segments)]
    end=src[list(sets[segments[-1]])]
    joint.append(end[end[:,2].argsort()[:4]].mean(0))
    joint=np.array(joint)
    if k==4:
        # Preserve the thumb pad. Only the distal two segments follow the thumb axis.
        joint[0]=[328,-29,873]
        goal=np.array([thumb_at(t) for t in [0,.44,.735,1]])
    else:
        label,root,length,y,fan,width=finger_specs[k]
        goal=np.array([(root+t*length,y+t*fan,351+2*t*t) for t in [0,.44,.735,1]])
    for i in set.union(*(sets[g] for g in segments)):
        x,y,z=src[i]
        if k==4:
            if i in sets[273]:continue
            axis=np.array([0,-.64,-.768])
        else:axis=np.array([0,0,-1])
        t=np.interp(src[i]@axis,joint@axis,[0,.44,.735,1])
        p=np.array([np.interp(t,[0,.44,.735,1],col) for col in joint.T])
        q=np.array([np.interp(t,[0,.44,.735,1],col) for col in goal.T])
        delta=src[i]-p
        fitted_digit=q+np.array([-delta[2]*.51,delta[1]*.778,-delta[0]*.767])
        if k==4:
            alpha=min(1,t*2.1)
            fitted_digit=(1-alpha)*fitted[i]+alpha*fitted_digit
        fitted[i]=fitted_digit
        digit_map[i]=(k,t)
# Relax only the transition between the metacarpals and finger bases.
for _ in range(3):
    tmp=fitted.copy()
    for i in sets[273]|sets[359]:
        if i not in armpoints:
            tmp[i]=.61*fitted[i]+.39*fitted[list(neighbors[i])].mean(0)
    fitted=tmp

def attach_arm(d,a,socket):
    names=[name+'.'+a for name in ('Clavicle','Arm','Forearm','Twist','Hand')]
    weights0=[]
    labels=['Little','Ring','Middle','Index','Thumb']
    for i,(x,y,z) in enumerate(fitted):
        w={names[-1]:1}
        if i in armpoints:
            for j,(c,span) in enumerate([(61,20),(150,24),(194,22),(221,13)]):
                if x<c+span:
                    w=mix(names[j],names[j+1],.5+(x-c)/(2*span));break
        if i in digit_map:
            k,t=digit_map[i]
            chain=[names[-1]]+joints(labels[k],a)
            w={chain[-1]:1}
            for j,(c,span) in enumerate(((0,.18),(.44,.13),(.735,.13))):
                if t<c+span:
                    w=mix(chain[j],chain[j+1],.5+(t-c)/(2*span));break
        weights0.append(w)
    lookup=[]
    for i,(x,y,z) in enumerate(fitted):
        blended={}
        for v in neighbors[i]|{i}:
            factor=.64 if v==i else .36/len(neighbors[i])
            for name,val in weights0[v].items():
                blended[name]=blended.get(name,0)+val*factor
        w=dict(sorted(blended.items(),key=lambda kv:-kv[1])[:4])
        total=sum(w.values())
        lookup.append(point(d*x,y,z,{k:value/total for k,value in w.items()}))
    for face,g in donor['faces']:quad(*(lookup[i] for i in face))
    for i,j in donor['seams']:cut(lookup[i],lookup[j])
    bridge(socket,[lookup[i] for i in ordered])
    split(socket)

