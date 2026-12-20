"""Render Yodel Pop. Python with numpy, scipy, soundfile, lameenc."""
import numpy as np, soundfile as sf, lameenc, base64
from scipy import signal as s
from pathlib import Path
from functools import lru_cache
import io, sys
alternate = '--v4' in sys.argv
if alternate:
    from YodelLeads import lead, package
out=Path(__file__).resolve().parents[4]/'Builds/OneStroke'
S=48000
N=S*120
rng=np.random.default_rng(42)
pi=np.pi
bus=np.zeros((6 if alternate else 3,N,2),'f')
def sec(i):return (i+.128*(i%2==1))*60/512
def hz(m):return 440*2**((m-69)/12)
def sine(x):return np.sin(2*pi*x)
def env(t,d,a=.005,r=.028):return np.minimum(1,t/a)*np.minimum(1,(d-t)/r)
def filt(x,f,k='low'):return s.sosfilt(s.butter(2,f,k,fs=S,output='sos'),x)
def put(b,i,x,v,p=0,dt=0):
    j=round((sec(i)+dt)*S)%N
    y=x[:,None]*v*np.sqrt([1-p,1+p])
    n=min(N-j,len(y))
    bus[b,j:j+n]+=y[:n]
    if n<len(y):bus[b,:len(y)-n]+=y[n:]
# Vowel trajectories from consonant release into chest or head register
vowels={'o':[510,920,2540],'i':[310,2590,3320],'a':[850,1420,2760],'e':[560,2100,3020],'u':[345,835,2380],'l':[360,1420,2800],'m':[260,1030,2240]}
@lru_cache(None)
def sing(m,d,sy,small):
    t=np.arange(int(d*S))/S
    c,w=sy
    high=m>=72
    f=hz(m)*2**((-(1.2 if high else 2.3)*np.exp(-t/.016)+.23*np.exp(-((t-.06)/.03)**2)+.21*sine(t*5.7)*np.minimum(1,t/.23)-.75*(t/d)**8)/12)
    ph=f.cumsum()/S
    src=vowels[{'y':'i','b':'m','d':'e','h':w}.get(c,c)]
    move=np.clip((t-.022)/(.068 if c in 'yl' else .021),0,1)
    form=(np.array(src)[:,None]+np.subtract(vowels[w],src)[:,None]*move)*(1.11 if small else 1)
    x=0
    for k in range(1,min(28,int(7400/hz(m)))+1):
        amp=.009+.58*(k==1)
        for center,width,g in zip(form,[103,165,230],[1.58,.81,.33]):
            amp+=g/(1+((k*f-center)/width)**2)
        x+=sine(k*ph)*amp/k**(1.06 if high else .83)
    noise=filt(rng.normal(size=len(t)),[1200,6200],'band')
    x=x/(np.mean(x*x)**.5)*.36+noise*(.069+(.86 if c=='h' else .34)*np.exp(-t/.039))
    if c=='b': x+=.55*sine(265*t)*np.exp(-((t-.024)/.013)**2)
    # Preserve the syllable attack while easing upper harmonics on sustained vowels.
    tone=np.tanh(x*1.55)
    tone=.34*tone+.69*filt(tone,3450)
    return tone*env(t,d,.009,.038)*(.18+.82*move if c in 'bd' else 1)
@lru_cache(None)
def inst(name,m=60,d=.24):
    t=np.arange(int(d*S))/S
    q=t*hz(m)
    z=rng.normal(size=len(t))
    E=lambda a:np.exp(-a*t)
    if name=='kick':x=(sine(49*t+2.85*(1-E(42)))+.18*E(20)*sine(98*t)+.26*z*E(280))*E(9)
    if name=='clap':x=filt(z,[890,8700],'band')*(E(20)+sum(np.exp(-abs(t-h)*330) for h in [.009,.021,.032]))+.26*sine(191*t)*E(26)
    if name=='hat':x=filt(z,7400,'high')*E(10/d)
    if name=='wood':x=(sine(q)+.47*sine(q*2.64)+z*.25)*E(48)
    if name=='pop':x=sine(q*(1-.52*E(45)))*E(22)
    if name=='bass':
        q+=.082*(1-E(68))
        x=np.tanh(1.6*(sine(q)+.39*sine(2*q)+.2*sine(3*q)+.22*E(24)*sine(5*q)))*E(2.5)
    if name=='reed':
        air=1-.12*E(34)+.032*sine(5*t)
        x=sum((sine(k*q)+.66*sine(k*(q*1.004+.006*sine(4*t))))*g*(.82+.18*E(5*k))
              for k,g in enumerate([0,.61,.226,.126,.048,.028,.012]))*air*env(t,d,.024,.052)
        x+=.033*filt(z,[800,3500],'band')*env(t,d,.02,.05)
    if name=='uke':
        # Pluck position, string stiffness and a short body resonance.
        x=sum(sine(k*q*(1+.000031*k*k)+.025*k*(1-E(90)))*E(5.8+k*2.8)
              *np.sinc(.19*k)/k**.72 for k in range(1,13))
        x=1.12*x+.19*filt(z,5000)*E(100)+.088*sine(248*t)*E(35)
    if name=='bell':x=(sine(q)+.21*sine(2.004*q)*E(10)+.145*sine(3.98*q)*E(26)+.062*sine(1.003*q)*E(3))*E(3.6)
    if name=='whistle':x=sine(q+.035*sine(t*6)-.3*(1-E(62)))+.09*sine(2*q)
    return x*env(t,d,.001 if name in ('kick','clap','hat','wood') else .006,min(.04,d*.24))
# offset, pitch, sixteenth length, syllable
A='0:65:2:yo 2:77:2:li 4:72:1:de 5:69:1:la 6:65:2:yo 9:69:1:lu 10:72:2:li 12:77:3:hi'
B='0:70:2:yo 2:79:2:li 4:76:2:le 6:72:3:yo 10:67:2:bo 13:67:1:bo 14:69:2:ba'
C='0:65:2:yo 2:77:2:li 4:72:1:de 5:69:1:la 6:65:2:yo 8:70:2:la 10:74:2:le 12:79:3:hi'
D='0:76:2:li 2:72:1:da 3:70:1:la 4:69:3:yo 8:65:2:bu 11:60:1:ba 12:65:3:bo'
E='0:62:2:bu 3:65:1:da 4:69:2:ba 7:72:2:du 10:69:2:ba 12:74:3:li'
F='0:70:2:la 2:74:2:li 4:77:3:ha 9:74:1:di 10:70:2:la 12:65:3:lo'
G='0:69:2:yo 2:72:2:le 4:77:4:hi 10:72:2:du 12:69:2:da 14:65:2:du'
H='0:67:2:yo 2:79:2:li 4:76:2:le 6:72:2:yo 10:72:2:ha 12:76:2:ha 14:79:2:hi'
J='0:65:3:bo 4:60:2:bu 6:65:2:ba 10:69:2:lu 12:72:3:la'
K='0:67:2:du 3:67:1:du 4:70:3:ba 8:72:2:yo 10:79:2:li 12:76:3:he'
ch={'f':(41,[60,65,69,72]),'c':(36,[58,64,67,72]),'b':(34,[58,62,65,70]),'d':(38,[57,62,65,69]),'g':(31,[58,62,65,67])}
for b in range(64):
    block,r=divmod(b,8)
    pat=[0,1,0,2,3,1,0,0][block]
    lyric=[[A,B,C,D,A,B,C,H],[E,F,G,H,E,F,K,H],[J,K,J,D,F,G,K,H],[F,G,E,H,F,G,K,H]][pat][r]
    key=['fcfcfcfc','dbfcdbgc','fcfcbfgc','bfdcbfgc'][pat][r]
    if lyric==D:key='f'
    root,notes=ch[key]
    base=b*16
    light=b in (0,15,31,32,33,34,35,47,63)
    big=block in (2,6,7)
    def hit(i,name,v,m=60,d=.24,p=0,dt=0):
        put(2 if name in ['kick','hat','clap','wood'] else 1,base+i,inst(name,m,d),v,p,dt)
    for i in range(16):
        if light and i>=8 and b not in (32,33,34):break
        if i%4==0 and (not light or i%8==0):hit(i,'kick',.49,d=.39)
        if i in (4,12):
            hit(i,'clap',.19,p=-.14,dt=.009)
            hit(i,'clap',.115,p=.33,dt=.022)
        if i%2==0 or (big and i%4==3):hit(i,'hat',[.042,.027,.096,.031][i%4],d=.27 if i%4==2 else .10,p=.32*(-1)**(i//2))
        if i in (3,7,10,14) and (i==7 or r%2):hit(i,'wood',.086,80 if i==7 else 74,p=-.55)
        if i in (0,6,8,14) or i==3 and r%2:
            hit(i,'bass',.32 if i%8==0 else .21,root+[0,12,7,7,12][[0,3,6,8,14].index(i)],.328 if i%8==0 else .156)
        if i%4==2:
            for j,m in enumerate(notes):
                hit(i,'uke',.083,m,.24,-.52,.005*j)
                if not light:hit(i,'reed',.059,m,.18 if i!=14 else .145,.45,.005*j)
    if r in (3,7):
        for j in range(3): hit(12+j,'pop',.135,[77,81,84][j],.15,.62-j*.62)
    if r==7 and not light:
        for j in range(4):hit(12+j,'clap',.056+j*.021,p=j*.28-.42)
    for note in lyric.split():
        i,m,l,sy=note.split(':');i,m,l=map(int,(i,m,l))
        d=round(sec(i+l)-sec(i)+.012,4)
        if block in (3,4) and r%2==0 or block==1 and r<4:
            hit(i,'whistle' if block!=4 else 'reed',.14,m,d,.15)
            hit(i,'bell',.087,m+12,.46,-.32)
        else:
            small=sy[0]=='b' or block==5
            put(0,base+i,sing(m,d,sy,small),.32 if m<74 else .273,.12 if small else -.07)
            if alternate:
                for k in range(3):
                    tone=sing(m,d,sy,small) if sy[0]=='b' else lead(k,m,d,sy)
                    put(3+k,base+i,tone,.32 if m<74 else .273,.12 if small else -.07)
            if big and (l>=3 or block==7 and i%4==0):
                h=min(notes+[x+12 for x in notes],key=lambda x:abs(x-(m-4 if m>=70 else m+4)))
                put(0,base+i,sing(h,d,sy,True),.119,.47,.016)
                if alternate:
                    for k in range(3):
                        put(3+k,base+i,sing(h,d,sy,True),.119,.47,.016)
            if i in (2,12) and not light:hit(i,'bell',.075,m+12,.63,-.47)
    if b in (0,16,48,56):
        for j,m in enumerate([77,81,84,89]): hit(j,'bell',.09,m,.77,j*.38-.6)
# Circular room returns and tempo-synced echo
for k in range(len(bus)):
    if k==0: room_state=rng.bit_generator.state
    if k>=3: rng.bit_generator.state=room_state
    dry=bus[k].copy()
    for j in range(2):
        t=np.arange(S)/S
        ir=filt(rng.normal(size=S),[450,6500],'band')*np.exp(-8*t)*(t>.021)
        ir/=np.linalg.norm(ir)
        wet=s.oaconvolve(dry.mean(axis=1),ir)
        wet[:S-1]+=wet[N:]
        bus[k,:,j]+=wet[:N]*[.16,.108,.068][min(k,2) if k<3 else 0]
    if k==0 or k>=3:
        for j in [1,2]:bus[k]+=np.roll(dry,8438*j,axis=0)*(.125**j)
    if k==1:bus[k]*=np.tile(1-.31*np.exp(-np.arange(22500)/3600),256)[:,None]
def master(x):return .94*np.tanh(1.48*x)
mix=master(bus[:3].sum(axis=0))
print('rms',np.sqrt(np.mean(mix**2)), 'peak',abs(mix).max(),flush=True)
def ogg(x):
    buf=io.BytesIO()
    with sf.SoundFile(buf,'w',S,2,format='OGG',subtype='VORBIS',compression_level=.06) as f:
        for j in range(0,len(x),8192):f.write(x[j:j+8192])
    return buf.getvalue()
if alternate:
    package(bus,out,master,ogg)
    sys.exit()
(out/'YodelPop-v3-Loop.ogg').write_bytes(ogg(mix))
enc=lameenc.Encoder()
enc.set_bit_rate(320)
enc.set_in_sample_rate(S)
enc.set_channels(2)
enc.set_quality(2)
(out/'YodelPop-v3.mp3').write_bytes(enc.encode((mix*32767).astype('<i2').tobytes())+enc.flush())
sf.write(out/'YodelPop-v3.wav',mix,S,subtype='PCM_24')
import json
tracks=[base64.b64encode(ogg(x*.8)).decode() for x in bus]
html=Path(__file__).with_name('YodelPop.template.html').read_text(encoding='utf8')
(out/'YodelPop-v3.html').write_text(html.replace('TRACK_DATA',json.dumps(tracks)),encoding='utf8')
