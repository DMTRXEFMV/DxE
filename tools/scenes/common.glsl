#version 330
in vec2 uv;
out vec4 frag;
uniform float ratio,t;
#define S smoothstep
#define sat(x) clamp(x,0.,1.)
const float PI=3.14159265;
vec2 spin(float a){return vec2(cos(a),sin(a));}
mat2 turn(float a){vec2 q=spin(a);return mat2(q.x,q.y,-q.y,q.x);}
float rnd(vec2 p){
    vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float noise(vec2 p){
    vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f);
    return mix(mix(rnd(i),rnd(i+vec2(1,0)),f.x),mix(rnd(i+vec2(0,1)),rnd(i+1.),f.x),f.y);
}
float fb(vec2 p){
    float a=.50,v=0.;
    for(int i=0;i<6;i++){ v+=noise(p)*a; p=mat2(1.63,-1.23,1.23,1.63)*p+5.;a*=.5;}
    return v;
}
float stars(vec2 p,float sc){
    vec2 cell=floor(p*sc),f=fract(p*sc)-.5;
    float n=rnd(cell);
    f-=.34*spin(n*94.);
    float d=length(f);
    return S(.84,1.,n)*(.82+.18*cos(t*3.+71.*n))*(.5*exp(-18.*d)+exp(-640.*d*d)+.35*exp(-6.*d));
}
void finish(vec3 c){
    c*=1.-.77*dot(uv-.5,uv-.5);
    c+=(rnd(gl_FragCoord.xy)-.5)*.006;
    frag=vec4(c,1.);
}
