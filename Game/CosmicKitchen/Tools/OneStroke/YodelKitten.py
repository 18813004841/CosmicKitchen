"""Add a pitched kitten response to the existing V4 marimba master."""
from pathlib import Path
import numpy as np
from scipy import signal
import soundfile as sf
import lameenc
import sys

soft='--soft' in sys.argv
suffix='-Soft' if soft else ''

out=Path(__file__).resolve().parents[4]/'Builds/OneStroke'
music,S=sf.read(out/'YodelPop-v4.wav',dtype='float32')
cats=np.zeros_like(music)
rng=np.random.default_rng(572)
def beat(i):return (i+.128*(i%2==1))*60/512
def meow(bar,i,m,length,pan,gain):
    d=length*60/512
    t=np.arange(round(S*d))/S
    u=t/d
    def curve(values):
        return np.interp(u,[0,.105,.24,.37,.54,.72,.88,1],values)
    bend=curve([-5,-2,.25,.64,0,-.48,-2.7,-5.6])
    if soft:
        bend+=.13*np.sin(t*38+1.3)
    else:
        bend+=.24*np.sin(t*42+1.3)+.07*np.sin(t*193)+.047*np.sin(t*317)
    pitch=440*2**((m-69+bend+rng.uniform(-.11,.11))/12)
    ph=2*np.pi*np.cumsum(pitch)/S
    # Closed nasal onset, opening into a bright vowel then rounding off.
    f1=curve([490,590,780,1120,1250,960,680,460])
    f2=curve([1980,2620,2970,2740,2240,1600,1160,940])
    x=0
    for h in range(1,12):
        f=h*pitch
        a=.1+.54*(h==1)+1.12/(1+((f-f1)/259)**2)+.92/(1+((f-f2)/325)**2)+.39/(1+((f-3960)/420)**2)
        if soft:
            a*=1/np.sqrt(1+(f/3150)**8)
        x+=np.sin(h*ph+.12*h*h)*a/h**(.86 if soft else .68)
    air=signal.sosfilt(signal.butter(2,[1650,6500],fs=S,btype='band',output='sos'),rng.normal(size=len(t)))
    if soft:
        x=(x+.013*air)*curve([0,.32,.8,1,.97,.78,.29,0])
        x*=.398/np.sqrt(np.mean(x*x))
    else:
        x=(x+.083*air)*curve([0,.44,.84,1,.98,.81,.39,0])*(1+.047*np.sin(156*t))
        x=np.tanh(x*1.1)
    j=round((beat(bar*16+i)+.018)*S)
    cats[j:j+len(t)]+=x[:,None]*gain*np.sqrt([1-pan,1+pan])

phrases={
'A':[(10,72,1.9),(12,77,3.65)],
'B':[(2,79,3.5),(6,72,3.4)],
'C':[(12,79,3.8)],
'D':[(0,76,3.3),(4,69,3.7)],
'E':[(12,74,3.65)],
'F':[(0,70,1.94),(2,74,1.94),(4,77,3.8)],
'G':[(4,77,4.8)],
'H':[(10,72,1.93),(12,76,1.95),(14,79,1.8)],
'J':[(10,69,1.93),(12,72,3.6)],
'K':[(10,79,1.96),(12,76,3.6)]}
for block,pattern in enumerate(['A..D.BC.','..G.E.K.','A.CD.B.H','..J..G..','F..H.G..','..G.E.K.','AB.DA.CH','A.CDABCH']):
    for r,key in enumerate(pattern):
        if key=='.':continue
        for index,(i,m,d) in enumerate(phrases[key]):
            meow(block*8+r,i,m,d,(-1)**r*.14,.226 if d>2 else .205)
for shift,volume in [(1461,.085),(2294,.067),(8438,.097)]:
    cats+=np.roll(cats[:,::-1],shift,axis=0)*volume
mix=music+cats
amp=abs(mix)
mask=(amp>.84)&(cats!=0)
mix[mask]=np.sign(mix[mask])*(.84+.095*np.tanh((amp[mask]-.84)/.095))
mix*=.935
sf.write(out/f'YodelPop-Kitten{suffix}.wav',mix,S,subtype='PCM_24')
sf.write(out/f'YodelPop-Meows{suffix}.wav',cats,S,subtype='PCM_24')
enc=lameenc.Encoder()
enc.set_bit_rate(320)
enc.set_in_sample_rate(S)
enc.set_channels(2)
enc.set_quality(2)
(out/f'YodelPop-Kitten{suffix}.mp3').write_bytes(enc.encode((mix*32767).astype('<i2').tobytes())+enc.flush())
with sf.SoundFile(out/f'YodelPop-Kitten{suffix}-Loop.ogg','w',S,2,format='OGG',subtype='VORBIS',compression_level=.06) as f:
    for j in range(0,len(mix),8192):f.write(mix[j:j+8192])
