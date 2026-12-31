import bpy as b, bmesh
from mathutils import Vector as V, Matrix as M
from math import *
from pathlib import Path
s=b.context.scene;rig=b.data.objects['Heroes'];body=b.data.objects['Body']
rig.hide_set(False);rig.data.pose_position='POSE'
for ob in s.objects:ob.hide_render=True
def detail(name,frame,a,x,z,gear=None,angle=0,tilt=0):
    d=1 if a=='L' else -1
    rig.data.pose_position='POSE' if name else 'REST'
    if name:rig.animation_data.action=b.data.actions[name]
    s.frame_set(frame);b.context.view_layer.update()
    wrist=rig.pose.bones['Forearm.'+a].matrix@rig.data.bones['Forearm.'+a].matrix_local.inverted()
    shift=V((d*.819,0,1.29))
    mat=M.Translation((x,0,z))@M.Rotation(radians(tilt),4,'X')@M.Rotation(radians(angle),4,'Z')@M.Translation(-shift)@wrist.inverted()
    for o in [body]+([b.data.objects[gear]] if gear else []):
        o.hide_set(False);b.context.view_layer.update()
        m=b.data.meshes.new_from_object(o.evaluated_get(b.context.evaluated_depsgraph_get()))
        keep=set()
        for group in o.vertex_groups:
            if (group.name.endswith('.'+a) and not group.name.startswith(('Thigh','Shin','Foot','Pelvis','Clavicle','Arm.'))) or (gear=='Warrior' and group.name=='Blade') or (gear=='Archer' and group.name in ('Arrow','String')):
                keep.add(group.index)
        drop={v.index for v in m.vertices if not any(g.group in keep for g in v.groups)}
        m.transform(mat)
        bm=bmesh.new();bm.from_mesh(m)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.index in drop],context='VERTS')
        for axis,r in enumerate((.28,.31,.204)):
            for sign in (-1,1):
                normal=V((0,0,0));normal[axis]=sign
                bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=V((x,0,z))+r*normal,plane_no=normal,clear_outer=True)
        bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
        bm.to_mesh(m);bm.free()
        copy=b.data.objects.new('Detail',m);s.collection.objects.link(copy)
detail(None,0,'L',-.61,.23,None,-9,66)
detail('Bless',18,'L',0,.23,None,15,-50)
detail('Punch',8,'R',.61,.23,None,-22,-56)
detail('Slash',13,'R',-.61,-.23,'Warrior',-15,-104)
detail('Shoot',11,'L',0,-.23,'Archer',-18,-111)
detail('Shoot',11,'R',.61,-.23,'Archer',-30,-67)
b.ops.object.camera_add(location=(0,-6,0),rotation=(pi/2,0,0))
cam=s.camera=b.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=1.86
s.render.resolution_x=1440;s.render.resolution_y=720;s.render.resolution_percentage=100
s.render.engine='CYCLES';s.cycles.samples=3;s.cycles.use_denoising=True
s.world=b.data.worlds.new('Studio');s.world.use_nodes=True;s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.31,.52,.85,1)
for pos,power in [((-1,-1,2),60),((1,-1,1),25),((0,1,2),65)]:
    b.ops.object.light_add(type='AREA',location=pos)
    l=b.context.object;l.data.energy=power;l.data.size=1.6
    l.rotation_euler=(-V(pos)).to_track_quat('-Z','Y').to_euler()
s.render.filepath=str(Path(__file__).resolve().parent/'Hands.png')
b.ops.render.render(write_still=True)
