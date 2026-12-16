// Strands of light sweeping around a twisted, undulating surface.
void main(){
    vec2 p=(uv-.5)*vec2(ratio,1.);
    float x=p.x;
    vec3 c=vec3(.012,.02,.026)+.055*vec3(.52,.9,.42)*exp(-2.*length(p));
    for(int k=0;k<52;k++){
        float i=float(k),z=i/51.;
        float speed=t*(k<24?1.:2.);
        float y=.15*sin(x*3.2+z*4.2+t)+.077*cos(x*5.2+z*2.7-speed)+.21*(z-.5)*cos(3.*x-t);
        y+=.04*sin(8.*x-4.*z*2.+2.*t)-.025;
        float delta=abs(p.y-y);
        float focus=.55+.45*cos(x*4.+t+z*6.);
        float width=.00065+pow(1.-focus,3.)*.006;
        float glow=exp(-delta*32.)*.048+exp(-delta/width)*.67;
        vec3 col=mix(vec3(.005,.51,.42),vec3(.77,1.,.21),S(.1,.77,z));
        c+=col*glow*(.17+.54*focus)*(.6+.4*sin(14.*x+7.*z+5.*t));
        float dx=fract(x*(19.+floor(z*16.))+i*53.+t*(2.+floor(4.*z))/(2.*PI))-.5;
        float dotD=length(vec2(dx*.035,delta));
        c+=col*(.4+focus)*exp(-dotD/(.00078+width*.48));
    }
    for(int j=0;j<3;j++){
        float f=float(j);
        c+=stars(p+spin(t+f*1.6)*.03,14.+6.*f)*vec3(.58,.8,.29)*.45;
    }
    finish(1.-exp(-c*1.4));
}
