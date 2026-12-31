import bpy as b
from pathlib import Path
from mathutils.bvhtree import BVHTree
from collections import Counter
for name in ['Ape','Round','Scout','Titan']:
 b.ops.wm.open_mainfile(filepath=str(Path(__file__).parent/'Variants'/(name+'.blend')))
 sc=b.context.scene;o=b.data.objects['Stickman Body'];vs=o.data.vertices
 labels=[o.vertex_groups[max(v.groups,key=lambda g:g.weight).group].name for v in vs]
 faces=[tuple(p.vertices) for p in o.data.polygons if labels[p.vertices[0]]!='Head']
 fail=Counter()
 for f in range(209):
  sc.frame_set(f)
  mesh=o.evaluated_get(b.context.evaluated_depsgraph_get()).data
  tree=BVHTree.FromPolygons([p.co.copy() for p in mesh.vertices],faces,all_triangles=True)
  hits=set()
  for x,y in tree.overlap(tree):
   if x<y and set(faces[x]).isdisjoint(faces[y]):hits.add(tuple(sorted((labels[faces[x][0]],labels[faces[y][0]]))))
  fail.update(hits)
 print(name,len(vs),fail)
 
