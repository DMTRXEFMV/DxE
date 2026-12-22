import numpy as np
from orbit import ff
from pathlib import Path
import subprocess as sp,re
dest=Path('out').resolve()
if len(list(dest.glob('Horizon-*.mp4'))) != 2: raise FileNotFoundError('Expected both Horizon MP4s in out/')
for f in sorted(dest.glob('Horizon-*.mp4')):
    w=640;h=360 if '4K' in f.name else 180
    p=sp.Popen([str(ff),'-v','error','-xerror','-threads','4','-i',str(f),'-vf',f'scale={w}:{h}:flags=area,format=gray','-an','-f','rawvideo','-'],stdout=sp.PIPE)
    first=last=None;dif=[];mins=[];n=0
    while True:
        d=p.stdout.read(w*h)
        if not d:break
        x=np.frombuffer(d,np.uint8).reshape((h,w)).astype(np.int16)
        mins.append(np.mean(x))
        if last is None:first=x
        else:dif.append(np.mean(abs(x-last)))
        last=x;n+=1
    assert not p.wait() and n==1440 and min(mins)>2 and min(dif)>0
    seam=np.mean(abs(first-last))
    print(f.name,'frames',n,'min/avg/max movement',np.round([min(dif),np.mean(dif),max(dif)],3),'seam',round(seam,3),'ratio',round(seam/np.median(dif),2),'min luminance',round(min(mins),1),flush=True)
    print('neighbors',np.round([*dif[-5:],seam,*dif[:5]],3),'other GOP starts',np.round(dif[239::240],3),flush=True)
