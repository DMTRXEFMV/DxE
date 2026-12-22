const float PI=3.14159265358979, TAU=6.28318530718, bc=2.59807621135;
uniform vec2 size;
uniform vec2 center;
uniform float span,turn,incl,phase;
uniform sampler2D seedTex;
in vec2 uv;
float n(vec2 p){return textureLod(seedTex,(p+.5)/512.,0.).x;}
float rnoise(vec2 p){vec2 f=fract(p);return n(floor(p)+f*f*(3.-2.*f));}
float fb(vec2 p){
 mat2 m=mat2(1.724,1.108,-1.108,1.724);
 float k=.0,a=.53;
 for(int i=0;i<6;i++){k+=a*rnoise(p);p=m*p+vec2(19.2,56.7);a*=.49;}
 return k;
}
float sat(float v){return clamp(v,0.,1.);}
vec3 hash(vec2 p){
 vec3 p3=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
 p3+=dot(p3,p3.yxz+33.33);
 return fract((p3.xxy+p3.yzz)*p3.zyx);
}
vec2 at(vec2 st){
 vec2 p=(st-center)*vec2(size.x/size.y,1.)*span;
 float c=cos(turn),s=sin(turn);
 return mat2(c,-s,s,c)*p;
}
