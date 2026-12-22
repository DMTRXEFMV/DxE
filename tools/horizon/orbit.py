import os,math,sys,subprocess,time,argparse
from pathlib import Path
import numpy as np
import moderngl as gl
import geodesic
geodesic.build()
ff=os.environ.get('FFMPEG', 'ffmpeg')
vertex='''#version 330
out vec2 uv;
void main(){
 uv=vec2( gl_VertexID==1?2.:0.,gl_VertexID==2?2.:0. );
 gl_Position=vec4(uv*2.-1.,0.,1.);
}'''
class Renderer:
 def __init__(self,width,height,pan=False,span=13.45,turn=.059,incl=.102,cx=None,cy=.517):
    self.w=width;self.h=height
    self.ctx=ctx=gl.create_standalone_context(require=330)
    self.size=(width,height)
    self.pan=pan
    self.programs={}
    self.consts=dict(size=(width,height),center=((.705 if pan else .50) if cx is None else cx,cy),turn=turn,span=span,incl=incl)
    def target(w,h,ch=4,typ='f2'):
        t=ctx.texture((w,h),ch,dtype=typ)
        t.repeat_x=t.repeat_y=False
        return ctx.framebuffer([t])
    self.noise=ctx.texture((512,512),1,np.random.default_rng(1284).integers(0,256,(512,512),dtype=np.uint8).tobytes())
    self.mat=target(4096,2048,2,'f1')
    self.draw('plasma',self.mat)
    atlas=self.mat.color_attachments[0]
    atlas.repeat_x=True
    atlas.build_mipmaps()
    lens=ctx.texture((6144,2560),1,Path('lens.dat').read_bytes(),dtype='f4')
    sky=ctx.texture((6144,1),1,Path('infinity.dat').read_bytes(),dtype='f4')
    lens.repeat_x=lens.repeat_y=sky.repeat_x=False
    self.table=ctx.framebuffer([ctx.texture(self.size,4,dtype='f4'),ctx.texture(self.size,4,dtype='f2')])
    self.draw('trace',self.table,dict(lens=lens,skyAngle=sky))
    self.lens=lens;sky.release()
    self.hdr=target(*self.size)
    self.out=target(*self.size,4,'f1')
    self.blurs=[]
    for i in range(6):
        w,h=max(8,round(width/2**(i+1))),max(6,round(height/2**(i+1)))
        self.blurs.append((target(w,h),target(w,h)))
    self.core=dict(lens=self.lens,galaxy=self.table.color_attachments[1],material=atlas)
    self.final={'hdr':self.hdr.color_attachments[0],**{'b'+str(i):p[1].color_attachments[0] for i,p in enumerate(self.blurs)}}
 def draw(self,name,target,textures={},**kwargs):
    if name not in self.programs:
        source='#version 330\n'+Path("common.glsl").read_text()+'\n'+Path(name+'.glsl').read_text()
        p=self.ctx.program(vertex_shader=vertex,fragment_shader=source)
        self.programs[name]=(p,self.ctx.vertex_array(p,[]))
    p,v=self.programs[name]
    target.use()
    for k,x in {**self.consts,**kwargs}.items():
        if k in p:p[k].value=x
    for i,(k,t) in enumerate({'seedTex':self.noise,**textures}.items()):
        if k in p:t.use(i);p[k].value=i
    v.render(gl.TRIANGLES,vertices=3)
 def render(self,phase):
    self.draw('light',self.hdr,self.core,phase=phase)
    last=self.hdr
    for i,(t,b) in enumerate(self.blurs):
        self.draw('bloom',t,dict(src=last.color_attachments[0]),axis=(1.,.0))
        self.draw('bloom',b,dict(src=t.color_attachments[0]),axis=(.0,1.))
        last=b
    self.draw('finish',self.out,self.final,phase=phase)
 def raw(self):
    return self.out.read(components=4,alignment=4)
 def save(self,name,phase):
    self.render(phase)
    subprocess.run([str(ff),'-v','error','-y','-f','rawvideo','-pix_fmt','rgba','-s',f'{self.w}x{self.h}','-i','-','-vf','vflip','-frames:v','1',str(name)],input=self.raw(),check=True)
if __name__=='__main__':
 p=argparse.ArgumentParser()
 p.add_argument('file',nargs='?',default='test.png')
 p.add_argument('--size',type=int,nargs=2,default=(1600,900))
 p.add_argument('--params',type=float,nargs=3,default=(13.45,.059,.102))
 p.add_argument('--center',type=float,nargs=2)
 p.add_argument('--phase',type=float,default=0.)
 p.add_argument('--bench',type=int,default=1)
 p.add_argument('--pan',action='store_true')
 a=p.parse_args()
 t=time.perf_counter()
 scene=Renderer(*a.size,a.pan,*a.params,*(a.center or []))
 scene.save(a.file,a.phase)
 print(f'First {time.perf_counter()-t:.2f} s',flush=True)
 if a.bench>1:
    t=time.perf_counter()
    for i in range(a.bench):
        scene.render(i*.004)
        scene.raw()
    print('fps',a.bench/(time.perf_counter()-t))
