"""Offline renderer. Python 3.12, moderngl, Pillow, imageio-ffmpeg. See docs/ASSETS.md."""
import argparse
import hashlib
import pathlib
import subprocess
import time
import math
import moderngl
from PIL import Image
import imageio_ffmpeg

root = pathlib.Path(__file__).parent
parser = argparse.ArgumentParser()
parser.add_argument("out", type=pathlib.Path)
parser.add_argument("names", nargs="+", choices=["coast", "neon", "orbit", "north", "pulse"])
parser.add_argument("--full", action="store_true")
parser.add_argument("--sizes", default="wide,pad,mini")
args = parser.parse_args()
out = args.out
out.mkdir(exist_ok=True, parents=True)
ctx = moderngl.create_standalone_context(require=330)
vert = """#version 330
out vec2 uv;
void main(){
    vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    uv=vec2(p.x,1.-p.y);
    gl_Position=vec4(p*2.-1.,0.,1.);
}"""
common = (root / "common.glsl").read_text(encoding="utf-8")
for name in args.names:
    shader = ctx.program(vertex_shader=vert, fragment_shader=common + "\n" +
                         (root / (name + ".glsl")).read_text(encoding="utf-8"))
    mesh = ctx.vertex_array(shader, [])
    if name == "orbit":
        path = out / "earth.png"
        if hashlib.sha256(path.read_bytes()).hexdigest() != "ae6214b078ed0864c96f74bcb10ae3021f6eb116f8059797efe0fa9ea8b89d35":
            raise ValueError("Check NASA texture")
        with Image.open(path) as source:
            tex = ctx.texture(source.size, 3, source.convert("RGB").tobytes())
        tex.build_mipmaps()
        tex.use(0)
    for variant in args.sizes.split(","):
        width, height = {"wide": (1600, 720), "pad": (1920, 1200), "mini": (1280, 800)}[variant]
        fbo = ctx.simple_framebuffer((width, height), components=4)
        fbo.use()
        shader["ratio"].value = width / height
        stem = name + "-" + variant
        movie = out / (stem + ".mp4")
        if args.full:
            cmd = [imageio_ffmpeg.get_ffmpeg_exe(), "-hide_banner", "-loglevel", "error", "-y",
                   "-f", "rawvideo", "-pixel_format", "rgba", "-s", f"{width}x{height}", "-r", "24",
                   "-i", "-", "-an", "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
                   "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709",
                   "-vcodec", "libx264", "-threads", "5", "-preset", "veryfast", "-g", "48",
                   "-crf", "17", "-maxrate", "2400k" if variant == "mini" else "4500k", "-bufsize", "6000k", "-movflags", "+faststart", str(movie)]
            ff = subprocess.Popen(cmd, stdin=subprocess.PIPE)
        start = time.perf_counter()
        frames = 720 if args.full else 1
        for i in range(frames):
            shader["t"].value = math.tau*i/720
            mesh.render(vertices=3)
            buf = fbo.read(components=4)
            if args.full:
                ff.stdin.write(buf)
            else:
                Image.frombytes("RGBA", (width, height), buf).save(out / (stem + ".png"))
            if i % 240 == 239:
                print(stem, i+1, round(time.perf_counter()-start,1), flush=True)
        if args.full:
            ff.stdin.close()
            if ff.wait():
                raise RuntimeError(stem)
            print(stem, movie.stat().st_size, hashlib.sha256(movie.read_bytes()).hexdigest(), flush=True)
        fbo.release()
    mesh.release()
    shader.release()
