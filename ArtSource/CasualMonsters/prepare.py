"""Blender 5.3 background export. Pass the target asset directory after --."""
import bpy as b, sys, bmesh
from pathlib import Path
folder = Path(__file__).parent
out = Path(sys.argv[-1])
sys.path.insert(0,str(folder))
import paint, refine
for kind, src in [('Golem','Golem.glb'),('Ghost','Ghost.glb'),('Slime','Slime.fbx'),('RoundBat','Bat.fbx'),('CaveBat','Bat.fbx')]:
    b.ops.wm.read_factory_settings(use_empty=True)
    if src.endswith('.glb'):
        b.ops.import_scene.gltf(filepath=str((folder/src).resolve()))
    else:
        b.ops.import_scene.fbx(filepath=str((folder/src).resolve()))
    scene=b.context.scene
    rig=next(o for o in scene.objects if o.type=='ARMATURE')
    rig.animation_data.action=None
    for track in list(rig.animation_data.nla_tracks):
        rig.animation_data.nla_tracks.remove(track)
    for a in list(b.data.actions):
        a.use_fake_user=True
        a.name=a.name.split('|')[-1].replace('Slime_','').replace('Bat_','')
    if "Bat" in kind:refine.spread_wings(rig,scene)
    palette={
        'Ghost_Main':'bbc8ff','Eye_White':'253056','Eye_Black':'74faff',
        'Goleling_Main':'31334f','Goleling_Secondary':'55587f','Gold':'f2b558','Goleling_Teeth':'f8efe0',
        'Body':'1dacf4','Eyes':'84faff' if kind!='Slime' else '102854',
        'Main':'884eac' if kind=='RoundBat' else '314771',
        'Black':'352449','Nose':'fa8297','Belly':'ffc684' if kind=='RoundBat' else '77d5f5'}
    b.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for obj in list(scene.objects):
        if obj.type!='MESH' or not obj.data.materials: continue
        obj.select_set(True)
        mesh=obj.data
        if src.endswith('.glb'):
            bm=bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
            bm.to_mesh(mesh)
            bm.free()
        if kind=="RoundBat" and obj.name=="Bat":
            for v in mesh.vertices:
                if v.co.z>1.0:v.co.z=1.0+(v.co.z-1.0)*.60
                if v.co.y<.06 and v.co.z<.24:
                    v.co.x*=1.24
                    v.co.y*=1.15
        if mesh.has_custom_normals:
            b.context.view_layer.objects.active=obj
            b.ops.mesh.customdata_custom_splitnormals_clear()
        for edge in mesh.edges:edge.use_edge_sharp=False
        if kind in ("RoundBat","Slime","CaveBat"):
            mod=obj.modifiers.new("Soften","SUBSURF")
            mod.levels=1
            b.context.view_layer.objects.active=obj
            while obj.modifiers.find(mod.name)>0:
                b.ops.object.modifier_move_up(modifier=mod.name)
            b.ops.object.modifier_apply(modifier=mod.name)
        refine.soften(kind,obj)
        mesh.update()
        for attr in list(mesh.color_attributes):mesh.color_attributes.remove(attr)
        colors=mesh.color_attributes.new(name='Skin',type='BYTE_COLOR',domain='CORNER')
        for poly in mesh.polygons:
            tag=mesh.materials[poly.material_index].name.split('.')[0]
            rgb=bytes.fromhex(palette[tag])
            alpha=1 if tag=='Eye_Black' or (tag=='Eyes' and kind!='Slime') else (.75 if tag in ['Belly','Gold','Goleling_Teeth','Eye_White','Nose','Eyes','Black'] else .25)
            if kind=='Ghost' and tag=='Eye_Black' and poly.center.y>-.018:
                rgb=bytes.fromhex('252441')
                alpha=.78
            poly.use_smooth=True
            for index in poly.loop_indices:
                colors.data[index].color_srgb=(*(v/255 for v in rgb),alpha)
        for ind,mat in enumerate(mesh.materials):
            vs=[mesh.vertices[v].co for p in mesh.polygons if p.material_index==ind for v in p.vertices]
            if vs:print("EXT",kind,mat.name,[(round(min(v[i] for v in vs),3),round(max(v[i] for v in vs),3)) for i in range(3)])
        paint.project(kind,obj,rig)
        mesh.materials.clear()
    paint.texture(kind,out/(kind+'Paint.png'))
    print('EXPORT',kind,[a.name for a in b.data.actions])
    b.context.view_layer.objects.active=rig
    b.ops.export_scene.fbx(filepath=str(out/(kind+'.fbx')),use_selection=True,
        object_types={'MESH','ARMATURE'},add_leaf_bones=False,bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,bake_anim_simplify_factor=.25,use_mesh_modifiers=False,
        apply_scale_options='FBX_SCALE_UNITS',colors_type='SRGB')






