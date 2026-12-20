"""Use YodelPopV3.py --v4 to audition alternate leads over the same backing."""
from functools import lru_cache
from pathlib import Path
import base64,json,lameenc
import numpy as np
import soundfile as sf
from scipy import signal

S=48000
@lru_cache(None)
def lead(k,m,d,sy):
    f=440*2**((m-69)/12)
    t=np.arange(int(d*S))/S
    sin=lambda u:np.sin(2*np.pi*u)
    decay=lambda rate:np.exp(-rate*t)
    z=np.random.default_rng(m+int(d*S)).normal(size=len(t))
    breath=signal.sosfilt(signal.butter(2,[900,4200],fs=S,btype='band',output='sos'),z)
    q=t*f
    if k==0:
        # Rounded mallet, tuned resonator, short inharmonic wood modes.
        q+=.024*(1-decay(85))
        x=sin(q+.075*decay(29)*sin(q*2))*decay(3.5)
        x+=.24*sin(q*3.986)*decay(38)+.092*sin(q*9.22)*decay(68)
        x+=.11*breath*decay(112)+.14*sin(q*1.004)*decay(6)
        attack=.0028
    elif k==1:
        # Breath-driven vessel flute with a light scoop and vibrato.
        q+=np.cumsum(f/S*(-.057*decay(61)+.007*sin(5.9*t)*np.minimum(1,t/.17)))
        x=sin(q)+.105*sin(2*q)+.053*sin(3*q)+breath*(.084+.38*decay(40))
        x*=1+.05*sin(5.9*t)
        attack=.014
    else:
        # Plucked nylon, modelled string stiffness and bridge resonance.
        q+=.049*(1-decay(55))
        x=sum(sin(q*n*(1+.000045*n*n))*np.sinc(.21*n)*decay(3+n*1.95)/n**.74 for n in range(1,12))
        x+=.14*breath*decay(84)+.12*sin(278*t)*decay(28)
        attack=.0035
    x*=np.minimum(1,t/attack)*np.minimum(1,(d-t)/min(d*.29,.041))
    return x*(.366 if k==1 else .35)/np.sqrt(np.mean(x*x))

def package(bus,out,master,ogg):
    backing=bus[1]+bus[2]
    stem=out/'YodelPop-v4'
    def mp3(audio,path):
        enc=lameenc.Encoder()
        enc.set_bit_rate(320)
        enc.set_in_sample_rate(S)
        enc.set_channels(2)
        enc.set_quality(2)
        path.write_bytes(enc.encode((audio*32767).astype('<i2').tobytes())+enc.flush())
    for k,name in enumerate(['Marimba','Ocarina','Nylon']):
        mix=master(backing+bus[k+3])
        mp3(mix,out/f'YodelPop-v4-{name}.mp3')
        if k==0:
            sf.write(stem.with_suffix('.wav'),mix,S,subtype='PCM_24')
            (out/'YodelPop-v4-Loop.ogg').write_bytes(ogg(mix))
    tracks=[base64.b64encode(ogg(x*.8)).decode() for x in bus]
    html=Path(__file__).with_name('YodelLeads.template.html').read_text(encoding='utf8')
    stem.with_suffix('.html').write_text(html.replace('TRACK_DATA',json.dumps(tracks)),encoding='utf8')
