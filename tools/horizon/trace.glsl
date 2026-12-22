uniform sampler2D lens,skyAngle;
layout(location=0) out vec4 hit;
layout(location=1) out vec4 space;
// Apparent angle is modified by deflection, stars stay fixed during an orbit.
vec3 stars(vec2 ang,float freq,float radius,float seed,float amp){
 vec2 p=ang*freq+vec2(seed);
 vec2 k=floor(p);
 vec3 h=hash(k+seed);
 vec2 q=fract(p)-(.12+.76*h.xy);
 float mag=pow(h.z,12.);
 float color=fract(h.x*845.+h.y*377.);
 vec3 tint=mix(vec3(.57,.74,1.),vec3(1.,.693,.465),smoothstep(.15,.83,color));
 float e=dot(q,q)/(radius*radius);
 float flux=mag*(.056+pow(fract(h.z*671.),5.5));
 float core=exp(-e*1.54)+.041*exp(-e*.17)+.003*exp(-e*.046);
 return tint*amp*flux*core;
}
vec3 sky(vec3 d,vec2 p){
 vec2 v=vec2(atan(d.x,-d.z),asin(clamp(d.y,-.999,.999)));
 float j=v.y-.255*v.x-.024*sin(v.x*12.)-.36;
 vec2 p1=v*vec2(9.,14.)+vec2(-20.2,33.);
 float t=fb(p1);
 float w=fb(p1*1.76+vec2(.52,-1.)*t+1.6);
 float u=fb(p1*3.1+w);
 float fil=exp(-abs(j+.11*(w-.54))*12.);
 float lane=exp(-abs(j+.063*(u-.56)+.012)*79.);
 float thin=pow(sat(.12+1.33*w-u*.42),3.);
 float fog=fil*thin*(1.-.94*lane)*(.35+u*1.3);
 vec3 c=vec3(.00006,.000099,.000205)+vec3(.003,.00352,.0048)*1.12*fog;
 float levels=.18+w*.49+(fog*2.7+.35*fil);
 vec3 s=stars(v,58.,.029,43.72,1.26)+stars(v,155.,.063,57.13,.14)+stars(v,349.,.132,33.48,.022)+stars(v,854.,.29,53.01,.0036);
 return c+s*levels*2.35*(.33+.94*smoothstep(.22,.74,t+.06));
}
float iq(float b){
 float q=b<bc?.32-.32*pow(max(0.,1.-b/bc),1./1.5):.32+.68*pow(max(0.,(b-bc)/26.),1./1.72);
 return (q*6143.+.5)/6144.;
}
float sampleOrbit(float x,float a){
 return textureLod(lens,vec2(x,(.5+2559.*a/(3.1*PI))/2560.),0.).x;
}
void main(){
 vec2 p=at(uv);float b=length(p); vec2 d=p/max(b,.000001);
 float x=iq(b),q=atan(sin(incl),-d.y*cos(incl));
 float u=sampleOrbit(x,q),v=sampleOrbit(x,q+PI),w=sampleOrbit(x,q+2.*PI);
 float theta=atan(cos(q)/cos(incl),sin(q)*d.x)/TAU;
 hit=vec4(u,v,theta,w);
 float inf=textureLod(skyAngle,vec2(x,.5),0.).x;
 float defl=inf-PI;
 float bend=defl-atan(b*.066);
 vec3 dir=vec3(-d*sin(bend),-cos(bend));
 vec3 c=b>bc?sky(dir,p):vec3(0);
 c*=smoothstep(bc,bc+.92,b);
 // Isolated bright stars and spikes at the edges of the star field.
 float dist=length(p*vec2(.055,.078));
 c*=1.-.21*sat(dist);
 space=vec4(c,1.);
}
