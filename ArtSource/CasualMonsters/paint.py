"""Bake the five default diffuse maps and their UVs in Blender. Preserve Skin vertex colors."""
import bpy as b
import numpy as np
from math import hypot
import struct, zlib

# Body occupies the lower 5/8, detail strips share the remaining 192 rows.
def project(kind,obj,rig):
    mesh=obj.data
    for old in list(mesh.uv_layers): mesh.uv_layers.remove(old)
    uv=mesh.uv_layers.new(name='Paint')
    rig.animation_data.action=b.data.actions["Idle" if kind=="Slime" else "Flying" if "Bat" in kind else "Flying_Idle"]
    b.context.scene.frame_set(1)
    ev=obj.evaluated_get(b.context.evaluated_depsgraph_get())
    points=[ev.matrix_world@v.co for v in ev.data.vertices]
    rig.animation_data.action=None
    assert len(points)==len(mesh.vertices)
    def assign(loop,u,v):
        uv.data[loop].uv=(u/512,v/512)
    for face in mesh.polygons:
        tag=mesh.materials[face.material_index].name.split('.')[0]
        side=sum(points[v].y for v in face.vertices)/len(face.vertices)
        for loop in face.loop_indices:
            index=mesh.loops[loop].vertex_index
            x,y,z=points[index]
            local=mesh.vertices[index].co
            if kind=='Slime':
                u=256+150*y if x>=-.2 else 8
                v=20+146*z
                if tag=='Eyes': u,v=128+300*(abs(y)-.725),415+235*(z-1.475)
            elif kind=='Ghost':
                u,v=256+163*x,151+96*(z-1.8)
                if side>.06:u=6
                if tag=='Eye_White':u,v=(406 if local.y>-.0181 else 65),400
                if tag=='Eye_Black':u,v=(195 if z>1.97 else 325),400
            elif kind=='Golem':
                u,v=256+106*x,160+117*(z-2.5)
                if side>.5 and abs(x)<.78:u=6
                if tag=='Gold':u,v=75+(x-.098)*144,413+250*(z-3.26)
                if tag=='Eye_White':u,v=190,400
                if tag=='Eye_Black':u,v=245,400
                if tag=='Goleling_Teeth':u,v=310,400
                if tag=='Goleling_Secondary':
                    u,v=370+50*abs(x),413+80*(z-2.2)
                    if abs(x)<.65 and z<2.18:u,v=349,400+100*(z-1.65)
            else:
                # Unfold the swept wings along their radial distance from the torso.
                u,v=256+65*x,15+65*z
                if tag=='Belly':u,v=92+136*x,414+111*(z-1.74)
                if tag=='Nose':u,v=205,405
                if obj.name=="Eyes":
                    u,v=244+150*(abs(local.x)-.29),409+310*local.z
                if obj.name=="Bat" and (tag=="Black" or local.y>.45):
                    u,v=286+68*hypot(local.x,local.y),414+50*local.z
            assign(loop,u,v)

def color(hexcode):
    return np.array(list(bytes.fromhex(hexcode)),dtype=np.float32)

def mix(a,b,t):
    return a+(b-a)*np.clip(t,0,1)[...,None]

def texture(kind,path):
    y,x=np.mgrid[:512,:512].astype(np.float32)+.5
    d=np.abs(x-256)
    def gradient(a,b,t):return mix(color(a),color(b),t)
    def paint(rgb,weight):
        nonlocal pix
        pix=mix(pix,color(rgb) if isinstance(rgb,str) else rgb,weight)
    def oval(X,Y,w,h):
        return np.clip((1-(X/w)**2-(Y/h)**2)*min(w,h)*.7+.5,0,1)
    def spot(X,Y,w,h):
        return np.exp(-((X/w)**2+(Y/h)**2))
    if kind=='Slime':
        pix=gradient('27ffdf','0184dc',(y-22)/108)
        paint('36d7ff',(y-122)/160)
        paint('08ffe8',spot(d,y-53,180,14)*.37)
        for i,j,r in [(327,123,22),(362,103,13),(316,91,8)]:
            paint('baffff',oval(x-i,y-j,r,r))
            paint(gradient('4cfff5','138bce',(y-j+r)/(r*2)),oval(x-i,y-j,r-1.6,r-1.6))
            paint('efffff',oval(x-i+r*.33,y-j-r*.37,r*.22,r*.15))
        paint('ff78b1',oval(d-111,y-176,17,6))
        paint('dcffff',oval(x-215,y-279-.13*(x-215),29,6))
        paint(gradient('10205c','060d31',(y-338)/133),y>320)
        paint('ffffff',oval(x-114,y-445,16,17))
        paint('16c9ff',oval(x-125,y-399,13,13))
    elif kind=='Ghost':
        pix=gradient('3df9fa','a5baff',(y-12)/98)
        paint('e3e5ff',(y-94)/112)
        paint('66f4ff',spot(d-208,y-114,54,44))
        diamond=abs(x-256)/13+abs(y-210)/11
        paint(gradient('008fdf','52ffff',(y-199)/22),np.clip((1-diamond)*13+.5,0,1))
        paint('bbffff',(diamond<1)&(x<256)&(y>=210))
        for h,w in [(170,12),(160,8)]:
            paint('13cdde',oval(d-71,y-h+.3*(d-71),w,3.5))
        paint('161a46',y>320)
        paint('79ffff',(y>320)&(x>128)&(x<256))
        paint('301948',(y>320)&(x>256))
        paint('fff3de',(y>320)&(x>384))
    elif kind=='Golem':
        pix=gradient('2d214d','43407c',y/270)
        paint(gradient('d367ff','4b258c',(y-80)/92),(d>81)&(y<184))
        curve=90+43*np.sin((d-80)*.025)
        paint('cc81ff',(d>85)*np.clip(6-abs(y-curve),0,1))
        for h in [146,158]:
            paint('ad6afb',oval(d-58,y-h-.34*(d-58),10,3.2))
        paint('371138',spot(d,y-66,42,28))
        paint('fb49ad',spot(d,y-60,24,12))
        paint(gradient('ff9135','fff087',(y-344)/120),y>320)
        paint('c2631f',np.clip((1-abs(x-75)/14-abs(y-400)/24)*12,0,1))
        paint('141b45',(y>320)&(x>155))
        paint('86ffff',(y>320)&(x>220))
        paint('fff0d4',(y>320)&(x>280))
        paint(gradient('ac50de','533686',(y-340)/162),(y>320)&(x>360))
        paint('3e0c37',(x>333)&(x<364)&(y>320))
        paint('e63987',spot(x-349,y-381,12,18))
        scallop=401+32*np.sin((x-410)*.041)
        paint('ca83ff',(x>405)*(y>326)*np.clip(7-abs(y-scallop),0,1))
    else:
        plum=kind=='RoundBat'
        pix=gradient('682397','d34edb',y/280) if plum else gradient('17234e','3565a6',y/280)
        paint('fb78b4' if plum else 'b84292',spot(d-40,y-264,20,24))
        paint(gradient('ff9d35','fff396',(y-330)/157) if plum else gradient('28b7d3','affffa',(y-330)/157),y>320)
        if plum:
            a=(x-92)/29
            h=(y-419)/29
            paint('fff9dc',np.clip(.5-((a*a+h*h-1)**3-a*a*h**3)*26,0,1))
        paint('ff7cab',(y>320)&(x>180))
        paint('130d3c',(y>320)&(x>213))
        pupil=oval(x-241,y-408,12,32)
        paint(gradient('27fbff','01a6d9',(y-366)/85),pupil)
        if not plum:paint('092146',oval(x-236,y-420,6,27))
        paint('eeffff',oval(x-239,y-430,5,10))
        paint(gradient('e34eff','461778',(y-390)/70) if plum else gradient('268de0','192356',(y-385)/70),(y>320)&(x>274))
        wave=np.abs(((x-305)/77)%1-.5)*2
        ridge=401+19*((1-wave**2) if plum else (1-wave))
        paint('ff99ff' if plum else '51f4ff',(x>280)*np.clip(5-abs(y-ridge),0,1))
        paint('fa62ae',(x>280)&(y>460))
        if not plum:
            paint('24b9c3',(x<165)*(y>320)*oval(x-92,y-427-abs(x-92)*.64,41,9))
        else:
            paint('290839',oval(x-256,y-190,13,13))
            paint('ff57a8',oval(x-256,y-184,7,4))
    # PNG rows use the opposite vertical axis from UV space.
    raw=b''.join(b'\0'+row.tobytes() for row in np.clip(pix,0,255).astype('uint8')[::-1])
    def chunk(tag,data):
        return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',512,512,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))



