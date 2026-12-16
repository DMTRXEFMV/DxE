#version 330
uniform sampler2D plate;
uniform float u;
in vec2 uv;
out vec4 frag;
const float TAU=6.28318530718;
const float R=2.2;
#define t (TAU*u)
#define S smoothstep
#define sat(x) clamp(x,0.,1.)
vec2 rot(float ph){return vec2(cos(ph),sin(ph));}
vec2 iso(vec2 v){return vec2(v.x*R,v.y);}
float sq(vec2 x){return dot(x,x);}
float sq(float x){return x*x;}
float rnd(vec2 p){
 vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
 q+=dot(q,q.yzx+33.33);
 return fract((q.x+q.y)*q.z);
}
float n2(vec2 p){
 vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f);
 return mix(mix(rnd(i),rnd(i+vec2(1,0)),f.x),mix(rnd(i+vec2(0,1)),rnd(i+1.),f.x),f.y);
}
float fb(vec2 p){
 float v=0.,a=.54;
 for(int k=0;k<5;k++) {v+=a*n2(p);p=mat2(1.63,-1.23,1.23,1.63)*p+5.;a*=.47;}
 return v;
}
// periodic transport of a 2D section of the density field
float flux(vec2 p,vec2 speed,float cyc,float seed){
 float a=fract(u*cyc+seed),b=fract(a+.5);
 return mix(fb(p-speed*(a-.5)+seed), fb(p-speed*(b-.5)+seed+16.), .5+.5*cos(TAU*a));
}
float hot(vec2 p,vec2 center,vec2 size){return exp(-sq((p-center)/size));}
float cone(vec2 p,vec2 center,vec2 size){return exp(-length((p-center)/size));}
vec3 src(vec2 p){return texture(plate,p).rgb;}
void finish(vec3 c){
 frag=vec4(clamp(c+(rnd(gl_FragCoord.xy)-.5)*.003,0.,1.),1.);
}
