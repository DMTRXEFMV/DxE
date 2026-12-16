#version 330
// Instanced projected streaks and defocused flakes; one shutter interval around the current time.
uniform float u;
uniform int effect;
out vec2 coords;
flat out vec4 paint;
flat out float tail;
const float TAU=6.28318530718;
float r(float n){uint a=uint(n+1);a=(a^(a>>16))*0x7feb352du;a=(a^(a>>15))*0x846ca68bu;a=a^(a>>16);return float(a)/4294967296.;}
void main(){
 float id=float(gl_InstanceID)*11.;
 float a=r(id),b=r(id+1.),c=r(id+2.),d=r(id+3.),e=r(id+4.),f=r(id+5.),g=r(id+6.),h=r(id+7.);
 float tau=TAU*u;
 float invz=.12+.88*pow(a,2.1);
 float z=1./invz;
 vec2 center,vel;
 float rad=1.;
 if(effect==3){
    float age=fract(u*(10.+floor(18.*a))+b);
    float sec=age*(.34+.76*e);
    float sx=(c-.5)*.8,sy=-.06-.7*d*d;
    float drag=exp(-.85*sec);
    vec3 path=vec3(sx*(1.-drag)/.85,sy*sec+.61*sec*sec,1.+(g-.5)*sec*.4);
    vec2 pos=path.xy/path.z;
    center=vec2(1396.+(h-.5)*53.,704.+(f-.5)*7.)+pos*840.;
    vel=vec2(sx*drag,sy+1.22*sec)*840./path.z;
    float life=smoothstep(.0,.038,age)*(1.-smoothstep(.42,.99,age))*(1.-smoothstep(704.,712.,center.y));
    rad=.63+1.43*f*f;
    paint=vec4(1.,.28+.5*(1.-age),.045+.37*(1.-age),life*(.28+e*.93));
 }else if(effect==2){
    float drift=floor(1.+invz*7.5+h);
    float fall=floor(1.0+invz*3.+d*1.9);
    float wind=.012*sin(4.*tau+6.*f)+.043*sin(2.*tau)+.009*sin(tau*7.+c*17.);
    float x=fract(b+u*drift+(.55+invz)*wind);
    float y=fract(c+u*fall+.027*sin(3.*tau+6.283*d)+.017*sin(6.*tau+b*21.));
    center=vec2(x*1910.-30.,y*900.-30.);
    float near=pow(invz,11.);
    vel=vec2(1910.*(drift+.4*cos(2.*tau)),900.*fall)/16.;
    rad=.86+(g*1.25+.48)*invz+5.*near;
    paint=vec4(.76,.83,.92,(.08+.5*f*f+.14*invz)*(1.-.81*near)*(.62+.19*cos(2.*tau+5.*b)+.19*sin(tau*7.+8.*e)));
 }else{
    float freq=floor(9.+46.*invz*(.74+.35*c));
    float slope=(effect==0?-.112:.48)+.055*(d-.5)+.024*sin(tau*3.);
    float y=fract(b+freq*u)*1000.-80.;
    float x=fract(e+slope*y/2050.)*2050.-101.;
    center=vec2(x,y);
    vel=vec2(slope,1.)*1000.*freq/16.;
    rad=.48+1.45*pow(invz,3.);
    vec3 tint=effect==0?mix(vec3(.48,.74,1.),vec3(.99,.48,.35),float((x<427. && x>123.)||(x>1350.&&y>370.))):vec3(.72,.79,.85);
    float v=.56+.44*sin(30.*g);
    float foreground=smoothstep(.18,.67,invz);
    float visible=effect==0?mix(1.-smoothstep(530.,785.,y)*.8,1.,foreground):.52;
    paint=vec4(tint,v*visible*(.085+.30*f*f)*(.59+.41*invz));
 }
 vec2 dir=normalize(vel);
 vec2 corner=vec2(float((gl_VertexID+1)%4<2),float(gl_VertexID>1))*2.-1.;
 tail=length(vel)*(effect==2?.006:effect==3?.008:.009)/rad;
 coords=corner*vec2(1.8,tail+1.8);
 vec2 px=center+rad*(vec2(-dir.y,dir.x)*coords.x+dir*coords.y);
 gl_Position=vec4(px/vec2(924.,420.)-1.,0.,1.);
}
