import sys,time,subprocess
from pathlib import Path
import numpy as np
from orbit import Renderer,ff
dest=Path('out').resolve()
dest.mkdir(exist_ok=True)
seconds=24
fps=60
total=seconds*fps
def output(wide):
    width=3840
    height=(1080 if wide else 2160)
    name='Horizon-Panorama-3840x1080-60.mp4' if wide else 'Horizon-4K-3840x2160-60.mp4'
    scene=Renderer(width,height,wide,13.50 if wide else 13.42,.066 if wide else .082,.091)
    cmd=[str(ff),'-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba','-framerate',str(fps),'-s',f'{width}x{height}','-i','-','-an','-vf','vflip,scale=in_range=full:out_range=tv:out_color_matrix=bt709:flags=accurate_rnd+full_chroma_int,format=yuv420p','-filter_threads','3','-c:v','libx264','-threads','8','-preset','veryfast','-crf',('11' if wide else '12'),'-x264-params','aq-mode=3:aq-strength=.74:ipratio=1.03:pbratio=1.08','-profile:v','high','-g','240','-keyint_min','60','-color_primaries','bt709','-colorspace','bt709','-color_trc','bt709','-movflags','+faststart','-metadata','title=TaktDex / Horizon','-metadata','comment=Original seamless orbit, 24 seconds at 60 fps',str(Path(name))]
    with open(name+'.log','w',encoding='utf8') as log:
        enc=subprocess.Popen(cmd,stdin=subprocess.PIPE,stderr=log,creationflags=0x08004000 if sys.platform == 'win32' else 0)
        start=time.perf_counter()
        scene.render(0.)
        first=np.frombuffer(scene.raw(),np.uint8)
        scene.render(1.)
        wrap=np.frombuffer(scene.raw(),np.uint8)
        print(name,'end/first mean error',np.abs(wrap[::8].astype('i2')-first[::8]).mean(),flush=True)
        for i in range(total):
            scene.render(i/total)
            enc.stdin.write(scene.raw())
            if i%120==0:
                dt=time.perf_counter()-start
                print(f'{name} {i+1}/{total} {dt:.1f} s, {(i+1)/dt:.2f} fps',flush=True)
        enc.stdin.close()
        if enc.wait():raise RuntimeError('ffmpeg failed')
        Path(name).replace(dest/name)
        print('Finished',name,(dest/name).stat().st_size,flush=True)
        scene.ctx.release()
output(True)
output(False)
