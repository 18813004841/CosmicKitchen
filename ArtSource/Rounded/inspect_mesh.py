arm.pose_position='REST'
b.context.view_layer.update()
bm=bmesh.new();bm.from_mesh(body_obj.data)
assert all(len(f.verts)==4 for f in bm.faces)
bad=[v.index for v in bm.verts if v.index<skin_count and not v.is_manifold]
print('cage',len(bm.verts),len(bm.faces),'non-manifold',bad[:20])
assert not bad
for ob in meshes:ob.hide_render=True
def snapshot(ob,x,z,angle,wire=False):
    ev=ob.evaluated_get(b.context.evaluated_depsgraph_get())
    mesh=b.data.meshes.new_from_object(ev)
    copy=b.data.objects.new('Sample',mesh);s.collection.objects.link(copy)
    copy.location=(x,0,z);copy.rotation_euler.z=angle
    if wire:
        lines=b.data.curves.new('Topology','CURVE');lines.dimensions='3D';lines.bevel_depth=.00165;lines.bevel_resolution=0
        lines.materials.append(ink)
        wire=b.data.objects.new('Edges',lines);s.collection.objects.link(wire)
        wire.matrix_basis=copy.matrix_basis
        for edge in mesh.edges:
            if max(edge.vertices)>=skin_count:continue
            line=lines.splines.new('POLY');line.points.add(1)
            for p,i in zip(line.points,edge.vertices):p.co=(*mesh.vertices[i].co,1)
    return mesh
ink=b.data.materials.new('Ink');ink.use_nodes=True;ink.node_tree.nodes.get('Principled BSDF').inputs[0].default_value=(.008,.018,.04,1);ink.diffuse_color=(.012,.027,.06,1)
ms=snapshot(body_obj,-1.77,0,0)
snapshot(body_obj,0,0,-pi/2)
snapshot(body_obj,1.77,0,pi)
b.ops.object.camera_add(location=(0,-10,1),rotation=(pi/2,0,0))
cam=s.camera=b.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=1774/297
s.render.resolution_x=1774;s.render.resolution_y=760;s.render.resolution_percentage=100
s.render.engine='CYCLES';s.cycles.samples=3;s.cycles.use_denoising=True
s.world=b.data.worlds.new('Studio');s.world.use_nodes=True;s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.46,.73,1.06,1)
for pos,power in [((-4,-4,6),825),((4,-3,4),455),((0,2,5),600)]:
    b.ops.object.light_add(type='AREA',location=pos)
    l=b.context.object;l.data.energy=power;l.data.size=5
    l.rotation_euler=(V((0,0,1))-V(pos)).to_track_quat('-Z','Y').to_euler()
# Evaluate silhouette edges in the exact pixel scale of 01-base.
mxyz=np.array([v.co[:] for v in ms.vertices])*297
indices=np.array([e.vertices[:] for e in ms.edges])
def cut_at(z,axis=2,coord=0):
    a,bv=mxyz[indices[:,0]],mxyz[indices[:,1]]
    sel=(a[:,axis]<z)!=(bv[:,axis]<z)
    if axis==0:
        # A vertical section near the shoulder also intersects the head and hips.
        sel &= (abs(a[:,2]-383.13)<38) & (abs(bv[:,2]-383.13)<38)
    a,bv=a[sel],bv[sel]
    x=a[:,coord]+(bv[:,coord]-a[:,coord])*(z-a[:,axis])/(bv[:,axis]-a[:,axis])
    return x.min(),x.max()
lines=['Landmark  |  target px  |  mesh px  |  absolute difference px']
def compare(label,expected,actual):
    lines.append(f'{label:24} {expected:7.1f} {actual:7.2f} {abs(expected-actual):7.2f}')
compare('Standing height',594,np.ptp(mxyz[:,2]))
compare('Rounded arm span',557.4,np.ptp(mxyz[:,0]))
for label,z,width,depth in [('Skull',230,178,181),('Chest',390,116,101),('Abdomen',480,155,136),('Hips',520,148,107),('Knees',610,142,71),('Ankles',670,140,70),('Feet',720,169,117)]:
    for i,v in enumerate((width,depth)):
        low,high=cut_at(734-z,2,i)
        compare(label+[' front',' side'][i],v,high-low)
for label,x,h in [('Upper arm',99,45),('Elbow',149,45),('Forearm',224,45)]:
    low,high=cut_at(x,0,2)
    compare(label,h,high-low)
for side in [-1,1]:
    # The lower socket now blends through ring 82. Sample beyond its subdivision support.
    sections=np.array([cut_at(side*x,0,2) for x in range(92,251)])
    lower=[cut_at(side*x,0,2)[0] for x in range(57,93)]
    # Measure against the original shaft so the socket height stays comparable.
    assert 12 < 383.13-38.87/2-lower[0] < 16 and np.min(np.diff(lower))>-.05
    lines.append(f'Axilla {side:+d} drop {lower[-1]-lower[0]:.2f} px')
    centers=sections.mean(axis=1)
    diameters=np.diff(sections,axis=1)
    assert np.max(abs(centers-383.13))<.05 and np.ptp(diameters)<.08
    lines.append(f'Arm {side:+d} center variation {np.ptp(centers):.5f} px, diameter variation {np.ptp(diameters):.5f} px')
for z,width in [(230,178),(390,116),(480,156),(520,148),(610,142),(670,140),(720,170)]:
    low,high=cut_at(734-z,2,0)
    compare('Back at row '+str(z),width,high-low)
lines.extend([f'Quad cage including eye surfaces: {len(bm.faces)} faces',f'Non-manifold body vertices excluding the two eye surfaces: {len(bad)}',f'Bones: {len(arm.bones)}'])
(here/'Measurements.txt').write_text('\n'.join(lines),encoding='utf8')
s.render.filepath=str(here/'Ortho.png')
b.ops.render.render(write_still=True)
for ob in s.objects:
    if ob.name.startswith('Sample'):ob.hide_render=True
body_obj.modifiers['Surface'].show_viewport=False
snapshot(body_obj,-1.77,0,0,True)
arm.pose_position='POSE'
for i,(name,frame) in enumerate([('Run',5),('Punch',8)]):
    rig.animation_data.action=b.data.actions[name];s.frame_set(frame)
    snapshot(body_obj,.09+i*1.8,0,1.09,True)
s.render.filepath=str(here/'Cage.png')
b.ops.render.render(write_still=True)

# Orthographic bone diagram. Project actual rest joints onto the front of the mesh.
for ob in s.objects:
    if ob.name.startswith(('Edges','Sample')):ob.hide_render=True
arm.pose_position='REST'
body_obj.modifiers['Surface'].show_viewport=True
b.context.view_layer.update()
snapshot(body_obj,-1.75,0,0)
body_obj.modifiers['Surface'].show_viewport=False
b.context.view_layer.update()
snapshot(body_obj,1.75,0,0,True)
snapshot(body_obj,0,0,-pi/2)
blue=b.data.materials.new('Rig');blue.diffuse_color=(.026,.16,.46,1)
gold=b.data.materials.new('Joint');gold.diffuse_color=(1,.34,.012,1)
for material in (blue,gold):
    material.use_nodes=True
    material.node_tree.nodes.get('Principled BSDF').inputs[0].default_value=material.diffuse_color
for n in arm.bones:
    if n.name.startswith(('Grip','Root','Cape','Focus','Blade','Arrow','String')):continue
    finger=n.name.startswith(('Little','Ring','Middle','Index','Thumb'))
    if finger:continue
    for side in (False,True):
        if side and (finger or n.name.endswith('.R') or n.name.startswith(('Twist','Clavicle','Arm','Hand','Forearm'))):continue
        def project(v):return V((v.y if side else v.x-1.75,-1,v.z))
        p,q=project(n.head_local),project(n.tail_local)
        if (q-p).length<.004:continue
        b.ops.mesh.primitive_cone_add(vertices=4,radius1=min(.043,(q-p).length*.15),radius2=.005,depth=(q-p).length,location=(p+q)*.5)
        o=b.context.object;o.rotation_euler=(q-p).to_track_quat('Z','Y').to_euler();o.data.materials.append(blue)
        b.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=8,radius=.006 if finger else .021,location=p+V((0,-.05,0)))
        b.context.object.data.materials.append(gold)
s.render.filepath=str(here/'Rig.png')
b.ops.render.render(write_still=True)
