import bpy as b,bmesh
from mathutils.bvhtree import BVHTree
from mathutils import Vector as V
from pathlib import Path
out=Path(__file__).parent;s=b.context.scene
print('atlas',[(i.name,bool(i.packed_file)) for i in b.data.images if i.type=='IMAGE'])
head=b.data.objects['Zombie Head'];body=b.data.objects['Stickman Body'];cam=s.camera
print('actions',len(b.data.actions),[t.name for t in b.data.objects['Stickman'].animation_data.nla_tracks])
bad=[]
for f in range(209):
 s.frame_set(f);dg=b.context.evaluated_depsgraph_get()
 if not BVHTree.FromObject(body,dg).overlap(BVHTree.FromObject(head,dg)):bad.append(f)
print('gaps',bad)
s.frame_set(1)

