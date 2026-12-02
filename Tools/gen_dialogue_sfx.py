# 대사 효과음(Assets/Resources/Audio/dialogue.wav) 생성 스크립트
# 사용법: python3 gen_dialogue_sfx.py dialogue.wav   (numpy 필요)
import numpy as np, wave, sys
sr=44100; dur=0.45; n=int(sr*dur); t=np.arange(n)/sr
rng=np.random.default_rng(7)

def env(t0,a,d):  # attack/decay envelope starting at t0
    x=t-t0; e=np.where(x<0,0,np.where(x<a,(np.clip(x,0,None)/a)**1.5,np.exp(-(x-a)/d)))
    return e

def chirp(f0,f1,t0,length):
    x=np.clip(t-t0,0,None); k=np.clip(x/length,0,1)
    f=f0*(f1/f0)**k   # exponential sweep up
    ph=2*np.pi*np.cumsum(f)/sr
    return np.sin(ph)+0.25*np.sin(2*ph)+0.1*np.sin(3*ph)

def bandnoise(lo,hi):
    N=1<<int(np.ceil(np.log2(n))); X=np.fft.rfft(rng.standard_normal(N)); f=np.fft.rfftfreq(N,1/sr)
    X*=np.exp(-0.5*((np.log(f+1)-np.log(np.sqrt(lo*hi)))/(np.log(hi/lo)/2))**2)
    y=np.fft.irfft(X,N)[:n]; return y/np.abs(y).max()

# 두 번의 짧은 상승음 "뿅-뿅" (원본: ~25ms, ~45ms 두 피크, 1.3k→2.4k 상승)
tone = 0.55*chirp(1250,1900,0.008,0.03)*env(0.008,0.012,0.010) \
     + 0.75*chirp(1700,2600,0.034,0.03)*env(0.034,0.008,0.014)
air  = bandnoise(2500,9000)*(0.45*env(0.012,0.010,0.012)+0.55*env(0.036,0.006,0.012))
body = 0.12*np.sin(2*np.pi*480*t)*env(0.04,0.004,0.03)
y = tone+air+body
# 아주 옅은 잔향 꼬리
tail=np.zeros(n)
for dl,g in [(0.07,0.10),(0.13,0.06),(0.21,0.04),(0.32,0.025)]:
    k=int(dl*sr); tail[k:]+=g*y[:n-k]
y=y+tail
fade=np.ones(n); fl=int(0.05*sr); fade[-fl:]=np.linspace(1,0,fl)**2; y*=fade
r=np.sqrt((y[:int(0.06*sr)]**2).mean()); y=y*(0.072/r)
s=(y*32767).astype(np.int16); st=np.repeat(s[:,None],2,1)
out=sys.argv[1]
w=wave.open(out,'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(sr); w.writeframes(st.tobytes()); w.close()
print('wrote',out)
