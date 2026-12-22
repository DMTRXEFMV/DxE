uniform sampler2D lens,galaxy,material;
layout(location=0) out vec4 color;
float noiseBand(float a,float l,float u,float lod){
 float speed=1.13*pow(3.35*u,1.53);
 float t=fract(phase+.5)-.5,f=fract(phase)-.5,ct=cos(TAU*phase)*.5+.5;
 // Keplerian differential rotation with periodic advection, no jump at the loop boundary.
 vec2 q=vec2(a-l*.209-.02*sin(l*9.),.039+l*.34);
 vec2 p1=textureLod(material,q+vec2(speed*t,.016*t),lod).xy;
 vec2 p2=textureLod(material,q+vec2(.31+speed*f,.016*f),lod).yx;
 vec2 tex=(mix(p2,p1,ct)-.5)*inversesqrt(ct*ct+(1.-ct)*(1.-ct));
 return tex.g*.48+tex.r*1.6;
}
vec4 emit(float u,float a,float b,float px,int order,float lod){
 float r=1./max(.0001,u);
 if(r>26.||r<2.19)return vec4(0);
 float l=log(r/2.77);
 float turb=noiseBand(a,l,u,lod);
 vec2 stir=vec2(cos(a*TAU),sin(a*TAU))*(3.3+l*3.);
 float wave1=rnoise(stir*1.35+vec2(cos(phase*TAU),sin(phase*TAU)));
 float wave2=rnoise(stir*3.4-vec2(cos(phase*TAU),sin(phase*TAU)));
 turb+=(wave1-.5)*.49+(wave2-.5)*.24;
 float g=exp2(turb*4.37);
 float inner=smoothstep(2.93,3.55,r+turb*.25);
 float fade=1.-smoothstep(15.,25.,r);
 float edge=inner*fade;
 float beams=pow(max(.1,1.-px*u*sqrt(.41*u)),2.12);
 float shift=sqrt(max(.0,1.-1.46*u))/max(.43,1.+px*u*sqrt(.43*u));
 float heat=pow(3.85*u,.76)*(.85+.3*shift);
 float v=smoothstep(.22,1.17,heat+turb*.11);
 vec3 tint=mix(vec3(1.,.076,.021),vec3(1.,.39,.11),smoothstep(.2,.8,heat+turb*.21));
 tint=mix(tint,vec3(1.,.735,.56),v*v);
 float E=edge*pow(3.88*u,3.86)*beams*(.028+.84*g);
 E*=.14+.96*smoothstep(3.21,4.95,r);
 E+=0.33*exp(-abs(r-3.23-.05*turb)*16.)*beams;
 float innerLight=.21*exp(-abs(r-2.85)*4.1)*pow(g,.84);
 E+=innerLight*beams*smoothstep(2.2,2.77,r);
 if(order==1)E*=.44;
 if(order==2)E*=.78;
 float opacity=edge*(.98+.016*sat(g))*(1.-smoothstep(6.7,20.,r));
 return vec4(tint*E,opacity);
}
vec3 shade(vec2 atPixel,float clockOffset){
 float tilt=incl+.012*sin(TAU*(phase+clockOffset)-.36);
 vec2 p=at(atPixel);float b=length(p);
 float roll=.018*cos(TAU*phase+.3);
 p=mat2(cos(roll),-sin(roll),sin(roll),cos(roll))*p;
 vec2 d=p/max(b,.00001);
 float x=b<bc?.32-.32*pow(max(0.,1.-b/bc),1./1.5):.32+.68*pow(max(0.,(b-bc)/26.),1./1.72);
 x=(x*6143.+.5)/6144.;
 float q=atan(sin(tilt),-d.y*cos(tilt));
 float y=(.5+2559.*q/(3.1*PI))/2560.;
 float di=2559./(3.1*2560.);
 vec4 m=vec4(textureLod(lens,vec2(x,y),0.).x,textureLod(lens,vec2(x,y+di),0.).x,atan(cos(q)/cos(tilt),sin(q)*d.x)/TAU,textureLod(lens,vec2(x,y+di*2.),0.).x);
 vec3 bg=texture(galaxy,uv).rgb;

 float ld=log2(1700./size.y);
 vec2 k=vec2(865.,880.)*vec2(fwidth(m.x)/max(.00001,m.x),fwidth(m.y)/max(.00001,m.y));
 vec4 a=emit(m.x,m.z,b,p.x,0,max(.0,log2(max(k.x*.44,.2))));
 vec4 c=emit(m.y,m.z+.5,b,p.x,1,max(.0,log2(max(k.y*.42,.2))));
 vec4 e=emit(m.w,m.z,b,p.x,2,max(.65,ld+.8));
 float photon=exp(-abs(b-bc)*158.)+.149*exp(-abs(b-bc)*21.);
 vec3 ring=(.55+.09*sin(phase*TAU*2.+m.z*37.69))*photon*vec3(1.,.75,.43)*(1.-p.x*.15);
 vec3 scene=a.rgb+(1.-a.a)*(c.rgb+(1.-c.a)*(e.rgb+bg+ring));
 return min(scene,vec3(30.));
}
void main(){
 vec2 d=vec2(.132,.34)/size;
 vec2 k=vec2(.367,-.16)/size;
 vec3 result=shade(uv+d,-.0001)+shade(uv-d,.0001)+shade(uv+k,-.00005)+shade(uv-k,.00005);
 color=vec4(result*.25,1.);
}
