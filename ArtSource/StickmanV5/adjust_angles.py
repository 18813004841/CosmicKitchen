from pathlib import Path
out=Path(__file__).parent
raw=(out/'round_design.py').read_text(encoding='utf-8-sig')
exec(raw[:raw.index("model('Standard'")])
exec(raw[raw.index('for o in (body,face,rig)'):raw.index("for o in [ob,head]")])
import math
from math import sin,cos,pi
pairs={'Round':(ob,head)}
def simple(name,*args):
 model(name,0,*args,0)
 pairs[name]=(b.data.objects[name+' Body'],b.data.objects[name+' Head'])
simple('Standard',1,1,1,1,1,1,1,1,1,.107)
simple('Scout',.52,.62,1.03,1.10,1.04,1.02,.61,.96,.91,.065)
simple('Titan',1.51,1.73,1.24,2.57,3.08,2.39,1.76,2.36,1.89,.144)
simple('Lean',1.36,1.37,.91,.84,1.02,.86,1.44,1.03,.94,.155)
simple('Brain',.58,.67,1.86,1.14,1.27,1.05,.74,1.12,1,.063)
simple('Reach',1.04,1.15,.95,.96,1.38,1.02,1.98,1.16,1,.09)
def tube(points):
 start=len(vs);n=24
 for j,(*p,r) in enumerate(points):
  axis=(V(points[min(j+1,len(points)-1)][:3])-V(points[max(0,j-1)][:3])).normalized()
  U=axis.cross(V((0,1,0))).normalized();W=axis.cross(U)
  for k in range(n):
   t=k*2*pi/n
   vs.append(V(p)+r*(U*cos(t)+W*sin(t)))
   if j:
    i=start+j*n+k;h=start+j*n+(k+1)%n
    fs.append((i-n,h-n,h,i))
 fs.extend([tuple(reversed(range(start,start+n))),tuple(range(len(vs)-n,len(vs)))])
 for x,y,z,r in [points[0],points[-1]]:
  loft([(x,y,z+r*sin(i*pi/16),r*cos(i*pi/16),r*cos(i*pi/16)) for i in range(-8,9)],24)
def build(name,spine,arms,legs,foot,H,angle,second=None):
 vs.clear();fs.clear()
 loft([(0,y,z,w,d) for z,y,w,d in spine],80)
 for s in [-1,1]:
  for pts in [second if second and s==1 else arms,legs]:
   tube([(s*x,y,z,r) for x,y,z,r in pts])
  x,y=legs[-1][:2]
  loft([(s*x,y+dy*foot,z*foot,r*foot,d*foot) for z,dy,r,d in [(-.004,-.08,.114,.156),(.018,-.08,.119,.162),(.059,-.077,.111,.157),(.105,-.064,.093,.124),(.139,-.037,.062,.081),(.154,-.026,.021,.027)]])
 me=b.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
 o=b.data.objects.new(name+' Body',me);sc.collection.objects.link(o)
 b.ops.object.select_all(action='DESELECT');o.select_set(True);b.context.view_layer.objects.active=o
 me.remesh_voxel_size=.008;b.ops.object.voxel_remesh()
 o.data.materials.append(body.data.materials[0])
 for p in o.data.polygons:p.use_smooth=True
 m=o.modifiers.new('Smooth','SMOOTH');m.factor=.92;m.iterations=19
 m=o.modifiers.new('Finish','SUBSURF');m.render_levels=1
 h=head.copy();sc.collection.objects.link(h);h.name=name+' Head'
 y,z,size=H;h.scale=(size,)*3;h.location=(0,y,z-833/470*size)
 pairs[name]=(o,h)
angles={'Round':-.48,'Titan':-.13,'Standard':.08,'Scout':.14,'Lean':-.14,'Reach':.15,'Brain':-.12,'Ape':-.37,'Hunch':-.92,'Agile':.48,'Power':-.2,'Pear':-.28,'Orb':.34,'Mutant':.16}
power=[(.83,0,.06,.06),(.92,0,.14,.1),(1.08,0,.112,.086),(1.27,0,.235,.137),(1.42,0,.304,.165),(1.51,0,.254,.135),(1.56,0,.106,.068),(1.59,0,.054,.05),(1.72,0,.046,.047)]
arms=[(.233,0,1.43,.098),(.315,.01,1.34,.092),(.391,.035,1.123,.066),(.439,-.017,.992,.079),(.494,-.088,.795,.059)]
legs=[(.074,0,.92,.073),(.145,-.04,.555,.052),(.219,0,.123,.056)]
build('Power',power,arms,legs,1.14,(0,1.87,.99),0)
build('Agile',[(1.06,0,.05,.05),(1.15,0,.098,.075),(1.25,-.025,.058,.059),(1.39,-.063,.12,.089),(1.49,-.097,.163,.09),(1.56,-.12,.046,.042),(1.66,-.14,.033,.032)],[(.112,-.094,1.478,.045),(.196,.085,1.213,.034),(.243,-.115,1.005,.033)],[(.044,0,1.133,.054),(.161,-.126,.604,.036),(.249,.032,.113,.044)],.94,(-.169,1.768,.85),0)
build('Ape',[(.52,.05,.06,.06),(.64,.05,.185,.153),(.86,.02,.226,.19),(1.13,-.042,.415,.266),(1.28,-.082,.396,.238),(1.38,-.11,.197,.166),(1.42,-.22,.114,.14)],[(.302,-.073,1.187,.157),(.463,-.123,1.03,.145),(.568,-.213,.638,.107),(.577,-.306,.438,.131),(.563,-.381,.205,.099)],[(.109,.044,.63,.095),(.24,-.109,.38,.075),(.28,.006,.114,.073)],1.3,(-.287,1.489,1.02),0)
build('Hunch',[(.694,.088,.035,.044),(.77,.09,.113,.084),(.966,.126,.082,.094),(1.212,.095,.13,.148),(1.36,-.005,.186,.211),(1.452,-.119,.164,.184),(1.49,-.16,.087,.102),(1.52,-.18,.02,.02)],[(.13,-.085,1.321,.058),(.196,-.129,.956,.042),(.229,-.336,.597,.035)],[(.055,.084,.775,.06),(.131,-.135,.446,.043),(.183,.068,.112,.05)],1.01,(-.332,1.389,.965),0)
build('Mutant',power,[(.228,0,1.431,.07),(.298,0,1.16,.043),(.367,-.074,.795,.042)],legs,1.17,(0,1.87,1),0,[(.254,0,1.412,.16),(.38,-.013,1.207,.14),(.463,-.06,.959,.121),(.508,-.126,.728,.19),(.502,-.216,.452,.143)])
build('Pear',[(.59,0,.083,.086),(.666,0,.255,.17),(.836,0,.308,.209),(.98,0,.237,.168),(1.24,0,.097,.092),(1.386,0,.151,.092),(1.45,0,.047,.045),(1.56,0,.042,.04)],[(.117,0,1.358,.049),(.272,.02,1.135,.04),(.38,-.045,.81,.039)],[(.151,0,.743,.133),(.219,0,.45,.103),(.248,0,.138,.084)],1.34,(0,1.752,1),0)
build('Orb',[(.292,0,.088,.076),(.331,0,.255,.236),(.47,0,.391,.369),(.697,0,.443,.433),(.911,0,.379,.353),(1.066,0,.242,.218),(1.114,0,.056,.074),(1.19,0,.048,.05)],[(.287,0,.948,.066),(.454,0,.799,.05),(.52,-.057,.598,.049)],[(.167,0,.423,.069),(.211,0,.119,.062)],1.02,(-.039,1.342,1.115),0)
cam=sc.camera
sc.render.resolution_x=540;sc.render.resolution_y=600;sc.render.resolution_percentage=100;sc.cycles.samples=6
sc.render.use_persistent_data=True
for name,(o,h) in pairs.items():
 for p in [o,h]:p.hide_render=True;p.rotation_euler.z=angles[name];p.location=Q((0,0,1),angles[name])@p.location
for name in ['Hunch','Ape','Agile','Orb']:
 o,h=pairs[name]
 for p in (o,h):p.hide_render=False
 top=max(v.co.z for v in h.data.vertices)*h.scale.z+h.location.z
 center=V((-.115 if name=='Hunch' else 0,0,top*.50));cam.location=center+V((0,-16,.93));cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
 cam.data.ortho_scale=top*1.16
 sc.render.filepath=str(out/'Figures'/(name+'.png'));b.ops.render.render(write_still=True)
 for p in (o,h):p.hide_render=True

