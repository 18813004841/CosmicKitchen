import bpy as b
from mathutils.bvhtree import BVHTree
sc=b.context.scene
body=b.data.objects['Stickman Body']
for frame in range(209):
 sc.frame_set(frame)
 me=body.evaluated_get(b.context.evaluated_depsgraph_get()).data
 coords=[v.co.copy() for v in me.vertices];faces=[tuple(p.vertices) for p in me.polygons if not any(body.vertex_groups[g.group].name=='Head' for g in me.vertices[p.vertices[0]].groups)]
 tree=BVHTree.FromPolygons(coords,faces,all_triangles=True)
 hits=[(i,j) for i,j in tree.overlap(tree) if i<j and set(faces[i]).isdisjoint(faces[j])]
 if hits:print('hit',frame,len(hits),coords[faces[hits[0][0]][0]])
 if frame in [77,124,159]:
  sc.cycles.samples=4;sc.render.resolution_x=360;sc.render.resolution_y=420;sc.render.filepath='//Mobile%d.png'%frame;b.ops.render.render(write_still=True)

