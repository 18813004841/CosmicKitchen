from pathlib import Path
import struct,sys
target=Path(sys.argv[-1])
src=(Path(__file__).parent/'study.py').read_text(encoding='utf-8-sig')
src=src.replace('segments=64,ring_count=40','segments=28 if scale[0]>.2 else 12,ring_count=18 if scale[0]>.2 else 8').replace('data.bevel_resolution=3','data.bevel_resolution=0').replace(')*6)',')*3)').replace('range(7)','range(4)').replace('j/6','j/3').replace('i*6+j','i*3+j')
src=src.replace('range(129)','range(33)').replace('pi*i/128','pi*i/32').replace('range(8)','range(4)').replace('j/7','j/3').replace('i*8+j','i*4+j').replace('k-9,k-1,k,k-8','k-5,k-1,k,k-4').replace("mod=o.modifiers.new('edge','BEVEL');mod.width=.0014;mod.segments=2",'')
src=src.replace("for glb in sorted(out.glob('*.glb')):", "for glb in sorted(out.glob('*.glb')):\n if glb.stem not in ('JoBvxIUpZP','TX8r9WBXpe','VGtSTNRf2O'):continue")
src=src.replace("head(ink)", "head(ink)\ncap=b.context.object;cap.data.materials.append(shade)\nfor poly in cap.data.polygons:poly.material_index=int(abs(poly.center.z)>.56)").replace('.244+i*.00185','.246+i*.0021')
exec(src[:src.index('def render(name)')])
import numpy as np
textures={}
def rgb(mat,uv):
 for node in mat.node_tree.nodes:
  if node.type=='TEX_IMAGE' and node.image:
   im=node.image
   if im.name not in textures:
    w,h=im.size;data=np.empty(w*h*4,'f');im.pixels.foreach_get(data)
    textures[im.name]=data.reshape(h,w,4)
   a=textures[im.name];h,w,_=a.shape
   return a[int(uv.y*h)%h,int(uv.x*w)%w,:3]
 return mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value[:3]
def render(name):
 key={'JoBvxIUpZP':'Block','TX8r9WBXpe':'Hollow','VGtSTNRf2O':'Fang'}.get(name,name)
 b.context.view_layer.update()
 dg=b.context.evaluated_depsgraph_get()
 pts={};indices=[]
 for ob in sorted(b.data.objects,key=lambda q:q.name):
  if ob.hide_render or ob.type not in ('MESH','CURVE') or ob==body or ob.name=='Studio sweep':continue
  ev=ob.evaluated_get(dg);me=ev.to_mesh()
  me.transform(ob.matrix_world);me.update()
  for tri in me.loop_triangles:
   if ob.name.startswith('wrap') and tri.normal.dot(me.polygons[tri.polygon_index].center-V((0,0,1.773)))<-.12:continue
   mat=me.materials[tri.material_index];uv=me.uv_layers.active
   coord=sum((uv.data[i].uv for i in tri.loops),V((0,0)))/3 if uv else None
   color=rgb(mat,coord)
   alpha=255 if mat.name in ('Ice','Ember','Mist') else (135 if mat.name in ('Ivory','Ink') or max(color)<.032 else 0)
   rgb8=[round(255*min(1,max(.001,float(x))**(1/2.2))) for x in color]
   # Alpha 64 keeps the block eyes, teeth and cyan linen eyes in the default skin.
   if (key=='Block' and rgb8 in ([140,138,130],[226,214,178])) or (key=='Linen' and rgb8[2]>rgb8[0]):alpha=64
   for i in reversed(tri.loops[:]):
    v=me.vertices[me.loops[i].vertex_index];x,y,z=v.co
    nx,ny,nz=me.corner_normals[i].vector
    data=struct.pack('<6f4B',-x,z-1.773,-y,-nx,nz,-ny,*rgb8,alpha)
    assert max(abs(x),abs(z-1.773),abs(y))<.38,ob.name
    indices.append(pts.setdefault(data,len(pts)))
  ev.to_mesh_clear()
 print('RESULT',key,len(pts),len(indices)//3,flush=True)
 with (target/(key+'.bin')).open('wb') as fp:
  fp.write(struct.pack('<ii',len(pts),len(indices)));fp.write(b''.join(pts));fp.write(np.asarray(indices,dtype='<u2').tobytes())
exec(src[src.index('for id,objs in models.items():'):])

