"""Local motion preview. Original GLSL effects over immutable photographic environment plates."""
import pathlib, math, sys, time, subprocess
import moderngl as gl
import imageio_ffmpeg
from PIL import Image
root=pathlib.Path(__file__).parent
out=root.parent.parent/'build'/'scenes'
plates=root
media=out/'masters'
media.mkdir(parents=True,exist_ok=True)
ff=imageio_ffmpeg.get_ffmpeg_exe()
ctx=gl.create_standalone_context(require=330)
vert="""#version 330
out vec2 uv;
void main(){
    vec2 v=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    uv=v; gl_Position=vec4((v*2.-1.),0.,1.);
}"""
W,H=1848,840
fps=60 if '--60' in sys.argv else 24 if '--24' in sys.argv else 30
frames=16*fps
if fps!=30:
    media=out/('masters'+str(fps))
    media.mkdir(parents=True,exist_ok=True)
fbo=ctx.simple_framebuffer((W,H),components=4)
fbo.use()
particles=ctx.program(vertex_shader=(root/'weather.vert').read_text(),fragment_shader=(root/'weather.frag').read_text())
billboards=ctx.vertex_array(particles,[])
ctx.blend_func=gl.SRC_ALPHA,gl.ONE
weather={'neon':(0,5400),'relay':(2,5350),'foundry':(3,710)}
for scene in ('neon','leo','relay','foundry'):
    frag=(root/'lens.glsl').read_text() + '\n' + (root/(scene+'.glsl')).read_text()
    prog=ctx.program(vertex_shader=vert,fragment_shader=frag)
    mesh=ctx.vertex_array(prog,[])
    with Image.open(plates/(scene+'.png')) as im:
        tex=ctx.texture(im.size,3,im.convert('RGB').tobytes(),alignment=1)
    tex.repeat_x=tex.repeat_y=False
    tex.filter=(gl.LINEAR,gl.LINEAR)
    tex.use(0)
    if 'plate' in prog:prog['plate'].value=0
    start=time.perf_counter()
    if '--stills' not in sys.argv:
        movie=media/(scene+'.mp4')
        args=[ff,'-hide_banner','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba','-s',f'{W}x{H}','-r',str(fps),'-i','-','-an','-vf','scale=out_color_matrix=bt709:out_range=tv,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:v','libx264','-preset','veryfast','-threads','6','-crf','15','-maxrate','23500k' if fps==60 else '13500k','-bufsize','29000k' if fps==60 else '19200k','-g','60','-movflags','+faststart',str(movie)]
        proc=subprocess.Popen(args,stdin=subprocess.PIPE)
        ids=range(frames)
    else:ids=[0,97,253,398,frames]
    for i in ids:
        prog['u'].value=i/frames
        mesh.render(vertices=3)
        if scene in weather:
            typ,num=weather[scene]
            particles['effect'].value=typ
            particles['u'].value=i/frames
            ctx.enable(gl.BLEND)
            billboards.render(mode=gl.TRIANGLE_STRIP,vertices=4,instances=num)
            ctx.disable(gl.BLEND)
        rgba=fbo.read(components=4)
        if '--stills' not in sys.argv:
            proc.stdin.write(rgba)
            if i%120==119: print(scene,i+1,round(time.perf_counter()-start,1),flush=True)
        else:
            subprocess.run([ff,'-hide_banner','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba','-s',f'{W}x{H}','-i','-','-frames:v','1','-q:v','1',str(out/f'{scene}-{i}.jpg')],input=rgba,check=True)
    if '--stills' not in sys.argv:
        proc.stdin.close()
        if proc.wait():raise RuntimeError('encoder failed')
        subprocess.run([ff,'-hide_banner','-loglevel','error','-y','-i',str(movie),'-frames:v','1','-q:v','1',str(media/(scene+'.jpg'))],check=True)
        print(scene,movie.stat().st_size,flush=True)
    tex.release()
    mesh.release()
    prog.release()
