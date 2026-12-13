import {writeFileSync} from 'node:fs';
const bones=[],slots=[],attachments={};
function bone(name,parent,x=0,y=0){bones.push({name,parent,x,y})}
function part(bone,image,width,height,x=0,y=0){
 slots.push({name:bone,bone,attachment:image});
 attachments[bone]={[image]:{width,height,x,y}};
}
bone('base',undefined);bone('belt','base');bone('neck','belt',0,30);
bone('cap','neck',-6,70);bone('light','neck',17,59);
for(const s of [-1,1]){
 const k=s<0?'L':'R';
 bone('foot'+k,'base',s*22,-38);part('foot'+k,s<0?'shoe':'boot',44,55,s*8,-29);
 bone('arm'+k,'belt',s*45,10);bone('hand'+k,'arm'+k,-s*18,-34);
}
part('belt','body',111,97,0,-7);
part('neck','head',160,110,0,21);
part('cap','hat',77,61,0,21);part('light','lure',78,58,34,20);
bone('pan','handR');bone('food','pan',-61,-11);bone('tool','handL');
part('pan','wok',112,58,-46,-20);
part('food','veg',45,37);
part('tool','paddle',48,52,15,-11);
part('armL','left',65,66,10,-21);part('armR','right',65,66,-10,-21);
function action(duration,walk){
 const tracks={};
 function key(bone,type,fn){
 const count=48;
 (tracks[bone]??={})[type]=Array.from({length:count+1},(_,i)=>{
 const t=i/count,a=t*2*Math.PI, v=fn(t,a);
 const round=n=>+n.toFixed(4);
 return {time:round(duration*t),...(Array.isArray(v)?{x:round(v[0]),y:round(v[1])}:{value:round(v)})};
 });
 }
 const rot=(b,f)=>key(b,'rotate',f),move=(b,f)=>key(b,'translate',f),size=(b,f)=>key(b,'scale',f);
 const sin=Math.sin,cos=Math.cos;
 for(const prop of ['tool','pan'])size(prop,()=>walk?[0,0]:[1,1]);
 if(walk){
 move('base',(t,a)=>[4*sin(a),2-3*cos(2*a)]);
 rot('belt',(t,a)=>4*sin(a));rot('neck',(t,a)=>-6*sin(a-.38));
 rot('cap',(t,a)=>4*sin(a-.85));rot('light',(t,a)=>9*sin(2*a-1));
 for(const [k,s] of [['L',-1],['R',1]]){
 move('foot'+k,(t,a)=>[-4*sin(a)+s*2*cos(a),-2+3*cos(2*a)+13*Math.max(0,s*sin(a))]);
 size('foot'+k,(t,a)=>[1+s*.13*cos(a),1+s*.085*cos(a)]);
 rot('foot'+k,(t,a)=>s*12*Math.max(0,s*sin(a)));
 rot('arm'+k,(t,a)=>s*27-22*cos(a-.3));
 size('arm'+k,(t,a)=>[1-s*.14*cos(a),1-s*.13*cos(a)]);
 }
 rot('pan',()=>0);rot('tool',()=>0);move('food',()=>[0,0]);rot('food',()=>0);
 }else{
 const pulse=(t,c,w)=>Math.abs(t-c)<w?(1+cos(Math.PI*(t-c)/w))/2:0;
 const lift=t=>pulse(t,.62,.14),dip=t=>pulse(t,.47,.10)+.6*pulse(t,.86,.09);
 const arc=t=>Math.max(0,1-((t-.72)/.145)**2);
 const stir=t=>t<.5?sin(t*8*Math.PI)*sin(t*2*Math.PI):0;
 move('base',(t,a)=>[0,0]);move('belt',(t,a)=>[2*sin(a),-3*dip(t)+6*lift(t)]);
 rot('belt',(t,a)=>-2*sin(a));rot('neck',(t,a)=>2*sin(a)+5*lift(t)-4*dip(t));
 rot('cap',(t,a)=>-6*lift(t-.05)+3*sin(2*a));rot('light',(t,a)=>5*sin(2*a)+11*lift(t-.08)-7*dip(t));
 rot('armR',t=>20+2*dip(t)-15*lift(t));
 rot('pan',t=>-20+2*dip(t)-5*lift(t));
 rot('armL',t=>-8+16*stir(t)-32*lift(t));
 rot('tool',t=>16-34*stir(t)+106*lift(t));
 move('food',t=>[9*stir(t)+10*arc(t),-3+3*Math.abs(stir(t))+48*arc(t)]);
 rot('food',t=>-26*arc(t)+8*stir(t));
 for(const k of ['L','R']){
 move('foot'+k,()=>[0,0]);size('foot'+k,()=>[1,1]);rot('foot'+k,()=>0);size('arm'+k,()=>[1,1]);
 }
 }
 return {bones:tracks};
}
writeFileSync(new URL('../Assets/KitchenRigs/AnglerChef/source.json',import.meta.url),JSON.stringify({bones,slots,skins:[{name:'default',attachments}],animations:{Cook:action(1.8,false),Walk:action(.8,true)}},null,2));

