// A folded curtain of emission above a glacial lake.
vec3 light(vec2 p){
    vec3 col=vec3(.02,.036,.13);
    col+=mix(vec3(.24,.25,.36),vec3(.0,.11,.17),S(-.2,.36,p.y));
    col+=stars(p,111.)*.6+stars(p,48.)*.83;
    float x=p.x;
    for(int k=0;k<3;k++){
        float i=float(k);
        float u=x+.19*sin(3.*x+.6*i+.48*sin(t))+i*.68+.055*cos(t*2.+4.*x);
        float l=.13+.155*sin(u*4.8+.48*sin(t)+i)+.051*cos(13.*u+.45*cos(t*2.));
        float a=p.y-l+i*.044;
        float curtain=(.26+.78*noise(vec2(u*19.,i*2.+.78*sin(t))));
        float threads=.61+.44*noise(vec2((u+a*.06)*266.,i+.21*cos(t)));
        float amp=exp(-abs(a)*4.8)*S(-.045,.047,a)*curtain*threads;
        vec3 hue=mix(vec3(.04,1.,.61),vec3(.45,.16,.89),S(.025,.31,a));
        col+=hue*amp*.78;
        col+=vec3(.0,.16,.14)*exp(-abs(a)*9.)*curtain;
    }
    return col;
}
void main(){
    vec2 p=(uv-.5)*vec2(ratio,1.);
    float water=max(0.,-.29-p.y);
    float shimmer=noise(vec2(p.x*19.,p.y*365.)+spin(5.*t))+noise(vec2(p.x*82.,p.y*690.)+spin(9.*t))-.87;
    p.y+=water*(2.+.57*shimmer);
    vec3 c=light(p);
    c+=vec3(.18,.24,.31)*exp(-abs(p.y+.16)*10.);
    for(int i=1;i<=5;i++){
        float j=float(i);
        float x=p.x+j*18.1;
        float ridge=.091*abs(p.x)-.072-.051*j+.074*cos(8.*x);
        float peak=ridge+.31*(fb(vec2(x*4.,j))-.44);
        float height=peak-p.y;
        if(height>0.){
            vec2 q=vec2(x*20.+(p.y-ridge)*10.,-p.y*7.);
            float crevice=fb(q+fb(q*1.35)*1.6);
            float snow=S(.32,.68,crevice-.65*height+.18*exp(-height*10.));
            vec3 side=mix(vec3(.018,.036,.095),vec3(.43,.64,.78),pow(snow,2.1));
            side*=.75+.32*sin(q.x*.74);
            c=mix(side,vec3(.022,.049,.10),S(1.,4.7,j));
            c+=vec3(.19,.28,.34)*pow(1.-j/5.,2.);
        }
    }
    float trees=.18*pow(abs(p.x),2.)+.07*noise(vec2(5.*p.x,14.))+.043*noise(vec2(220.*p.x,12.));
    if(p.y<trees-.35)c=vec3(.004,.012,.032)+noise(p*290.)*.019;
    if(water>0.)c=mix(c*vec3(.47,.67,.78),vec3(.03,.07,.17),water*1.4)+.04*shimmer;
    finish(c);
}
