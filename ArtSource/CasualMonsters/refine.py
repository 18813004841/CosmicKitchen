"""Silhouette changes in bind space; keep source armatures and vertex weights."""
from math import cos,pi,exp
from mathutils import Quaternion
import bpy

def clamp(x):
    return max(0,min(1,x))

def soften(kind,obj):
    mesh=obj.data
    # RGB materials identify face islands before the exporter packs the UV atlas.
    groups={}
    for f in mesh.polygons:
        groups.setdefault(mesh.materials[f.material_index].name.split('.')[0],set()).update(f.vertices)
    if kind in ('Ghost','Golem'):
        eye=groups['Eye_Black']
        white=groups['Eye_White']
        for v in mesh.vertices:
            p=v.co
            sign=1 if p.x>0 else -1
            if v.index in white or v.index in eye:
                center=.0035 if kind=='Ghost' else .0044
                height=.0207 if kind=='Ghost' else .02425
                if abs(p.x)<.007 and abs(p.y+height)<.0026:
                    dx=abs(p.x)-center
                    if v.index in eye:
                        p.y+=.00068*(dx/.0016)**2-.00038
                        p.z-=.00015
                    if kind=='Golem':
                        p.x+=sign*dx*.15
                        p.y+=(p.y+height)*.13
                if kind=='Ghost' and v.index in white and p.y>-.0181:
                    p.z-=.00027
            if kind=='Ghost':
                p.x*=1+.10*exp(-((p.y+.023)/.006)**2)
                if p.y>-.011:
                    p.x+=.0019*clamp((p.y+.011)/.008)**2
            elif v.index in groups['Gold']:
                p.x=(p.x-.001)*1.12+.001
                p.y-=.0003
    if kind=='Slime':
        for v in mesh.vertices:
            p=v.co
            if v.index in groups['Eyes']:
                p.y=(1 if p.y>0 else -1)*(.71+(abs(p.y)-.725)*1.14)
                p.x=.38+(p.x-.38)*1.16
                p.z=1.43+(p.z-1.475)*1.14
            else:
                p.z+=.09*clamp(p.z/1.9)**3
    if 'Bat' in kind:
        plum=kind=='RoundBat'
        for v in mesh.vertices:
            p=v.co
            if obj.name=='Eyes':
                sign=1 if p.x>0 else -1
                dx=abs(p.x)-.266
                p.x=sign*(.29+dx*1.28)
                p.z=p.z*(1.32 if plum else 1.05)+(0 if plum else dx*.49)
                p.y=p.y*1.1-.025
            else:
                # Inflate the cheeks but keep the root of the wing anchored.
                t=clamp((.38-p.y)*2)*clamp((p.z+.18)*3)
                p.x*=1+.13*t
                p.z+=t*(p.z-.48)*(.42 if plum else .23)
                if p.z<.03:
                    w=clamp((.45-p.y)*2)*clamp(-p.z*3)
                    p.x*=1+w*(.18 if plum else .04)
                    p.y*=1+w*.12

def spread_wings(rig,scene):
    # Reduce the rear sweep through the upstroke, leaving the outer wing joints free.
    action=bpy.data.actions['Flying']
    rig.animation_data.action=action
    start,end=map(int,action.frame_range)
    keys=[]
    for frame in range(start,end+1):
        scene.frame_set(frame)
        for sign,side in [(1,'L'),(-1,'R')]:
            bone=rig.pose.bones['Wing1.'+side]
            pose=bone.matrix.copy()
            phase=4*pi*(frame-start)/(end-start)
            sweep=.78+.24*cos(phase)
            world=rig.matrix_world.to_quaternion()
            turn=Quaternion((0,1,0),-sign*.13)@Quaternion((0,0,1),-sign*sweep)
            pose=(world.inverted()@turn@world).to_matrix().to_4x4()@pose
            pose.translation=bone.head.copy()
            local=rig.convert_space(pose_bone=bone,matrix=pose,from_space='POSE',to_space='LOCAL')
            keys.append((frame,bone,local.to_quaternion()))
    previous={}
    for frame,bone,q in keys:
        if bone.name in previous:q.make_compatible(previous[bone.name])
        previous[bone.name]=q.copy()
        bone.rotation_quaternion=q
        bone.keyframe_insert('rotation_quaternion',frame=frame)
    rig.animation_data.action=None
    scene.frame_set(1)

