// Sunset from the shallows. All wave frequencies are integer harmonics of the loop.
vec2 slope(vec2 p){
    vec2 g=vec2(0),d=vec2(.88,.47);float k=1.5;
    for(int j=0;j<12;j++){
        float f=float(j),a=k*dot(p,d)+t*(4.+f*2.)+f;
        g+=d*(cos(a)+.31*cos(2.*a))*.029;
        p+=d*sin(a)*.28/k;
        d=mat2(-.73,.683,-.683,-.73)*d;
        k*=1.51;
    }
    return g;
}
void main(){
    vec2 p=(uv-.5)*vec2(ratio,1);
    float h=p.y+.086;
    vec2 sun=vec2(.185*ratio,.088+.018*sin(t));
    float d=distance(vec2(p.x,h),sun);
    vec3 cloudTop=vec3(.25,.36,.53);
    vec3 sky=mix(vec3(1.,.55,.29),vec3(.76,.38,.43),S(-.02,.18,h));
    sky=mix(sky,cloudTop,S(.12,.49,h));
    vec2 coord=vec2(p.x*.9,h*4.2)+spin(t)*vec2(.043,.013);
    float cirrus=fb(coord*2.+4.);
    float clouds=fb(coord*vec2(2.5,4.)+cirrus*2.+spin(t)*.04);
    sky=mix(sky,mix(vec3(1.,.65,.43),vec3(.25,.21,.33),S(.49,.72,clouds)),.84*S(.4,.63,clouds)*S(.012,.13,h));
    sky+=vec3(1.,.47,.15)*(.72*exp(-6.*d)+.5*exp(-18.*d))+.32*vec3(1.,.67,.41)*exp(-h*h*190.);
    sky=mix(sky,vec3(1.,1.,.89),1.-S(.036,.038,d));
    vec3 c=sky;
    for(int i=1;i<=4;i++){
        float fi=float(i);
        float b=fb(vec2(p.x*(3.+fi),fi*16.));
        float rise=pow(max(0.,abs(p.x+.065*fi)-.19),1.25);
        float mount=(.065+rise*.34)*b-.02*fi+.012;
        c=mix(c,mix(vec3(.12,.095,.16),vec3(.9,.48,.355),exp(-fi*.57))+.12*b*b,1.-S(mount-.001,mount+.001,h));
    }
    if(h<0.){
        float z=1./(.052-h);
        vec2 q=vec2(p.x*z,z)*3.2;
        vec2 g=slope(q);
        float n=fb(q*.7+spin(t));
        vec3 nr=normalize(vec3(g.x,.79,g.y+.12*(n-.5)));
        vec3 eye=normalize(vec3(p.x,h,1)),r=reflect(eye,nr);
        float facing=sat(1.+dot(nr,eye));
        float light=dot(r,normalize(vec3(sun.x,sun.y,1)));
        float glint=pow(max(light,0.),520.);
        vec3 sea=mix(vec3(.025,.16,.205),vec3(.32,.44,.49),S(.24,1.,facing));
        sea=mix(sea,vec3(.84,.43,.32),S(.73,1.08,facing));
        sea+=vec3(1.,.45,.16)*(.4*pow(max(light,0.),16.)+2.7*glint);
        sea+=vec3(.22,.15,.13)*exp(h*21.);
        float sand=p.y+.345-.032*sin(3.*t+p.x*4.)+.08*p.x-.066*(n-.5);
        float froth=fb(q*vec2(6.,10.)+g*1.6+spin(5.*t));
        float foam=(1.-S(.008,.1,sand))*S(-.004,.003,sand)*S(.26,.65,froth+.18*exp(-abs(sand)*52.));
        sea=mix(sea,vec3(1.,.87,.74),foam);
        vec3 beach=mix(vec3(.36,.20,.20),vec3(.92,.56,.27),exp(-abs(p.x-sun.x)*4.));
        beach+=.25*(froth-.48)+.2*exp(-abs(sand)*30.);
        c=mix(beach,sea,S(-.002,.002,sand));
        c=mix(c,sky,.68*exp(55.*h));
        c+=vec3(1.,.38,.13)*.38*exp(-abs(p.x-sun.x)*8.+h*3.);
    }
    finish(c);
}
