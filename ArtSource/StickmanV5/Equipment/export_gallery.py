"""Run with Blender -b Heroes.blend -P export_gallery.py before rebuilding the scene."""
import bpy, struct
from pathlib import Path
from mathutils import Vector
ctx=bpy.context
for o in ctx.scene.objects:
    if o.type=='CURVE':
        o.data.bevel_resolution=1
        o.data.resolution_u=6
    elif o.type=='MESH' and o.modifiers.get('Fabric') and len(o.data.vertices)>500:
        mod=o.modifiers.new('Preview','DECIMATE')
        mod.ratio=.28
        o.modifiers.move(len(o.modifiers)-1,0)
dg=ctx.evaluated_depsgraph_get()
slots=['Root','Hips','Spine','Head','Forearm.R','Forearm.L']
def export(col,body,out):
    rig=next(o for o in col.objects if o.type=='ARMATURE')
    vertices={}
    indices=[]
    for o in col.objects:
        if o.type not in ('MESH','CURVE') or o.name.endswith(' Body')!=body: continue
        ev=o.evaluated_get(dg)
        socket=0 if body else 8 if o.get('back_drape') else slots.index(o.parent_bone)
        mesh=ev.to_mesh()
        mesh.calc_loop_triangles()
        transform=ev.matrix_world.copy()
        transform.translation-=Vector((rig.location.x,0,0))
        normal=transform.to_3x3().inverted().transposed()
        points=[transform@v.co for v in mesh.vertices]
        colors=[]
        for i,m in enumerate(mesh.materials):
            if body: colors.append((255*i,0,0,255))
            else:
                node=m.node_tree.nodes.get('Principled BSDF').inputs
                emission=node['Emission Strength'].default_value
                metal=node['Metallic'].default_value
                colors.append(tuple(round(255*c**(1/2.2)) for c in m.diffuse_color[:3])+(255 if emission>1 else round(180*metal),))
        normals=mesh.corner_normals
        for tri in mesh.loop_triangles:
            color=colors[tri.material_index]
            for j in reversed(tri.loops):
                x,y,z=points[mesh.loops[j].vertex_index]
                a,b,c=(normal@normals[j].vector).normalized()
                key=struct.pack('<6f5B',-x,z,-y,-a,c,-b,*color,socket)
                indices.append(vertices.setdefault(key,len(vertices)))
        ev.to_mesh_clear()
    print(col.name,body,len(vertices),len(indices)//3)
    out.write(struct.pack('<II',len(vertices),len(indices)))
    if not body:
        for name in slots:
            bone=rig.pose.bones[name]
            x,y,z=bone.tail if name.startswith('Forearm') else bone.head
            out.write(struct.pack('<3f',-x,z+(0 if name=='Root' else rig.location.z),-y))
    out.writelines(vertices)
    out.write(struct.pack('<%dI'%len(indices),*indices))
with (Path(__file__).resolve().parents[3]/'Assets/Art/StickmanV5/Equipment/Heroes.wardrobe').open('wb') as out:
    out.write(b'WDR2')
    for col in sorted((c for c in ctx.scene.collection.children if c.name[0].isdigit()),key=lambda c:c.name):
        for body in [True,False]: export(col,body,out)

