uniform sampler2D earth;
void main(){
    vec2 p=(uv-.5)*vec2(ratio,1.);
    vec2 q=p-vec2(.26*ratio,-1.02);
    float r=1.24, dist=length(q)-r;
    float a=2.06+.19*sin(t);
    vec2 pos=r*spin(a);
    float sd=length(q-pos);
    float corona=exp(-abs(dist)*27.);
    float dust=fb(p*vec2(2.,5.)+1.6);
    vec3 c=vec3(.013,.023,.052)+dust*dust*dust*vec3(.09,.13,.23);
    c+=(stars(p,68.)*.69+stars(p,159.)*.22+stars(p,27.)*.9)*vec3(.8,.88,1.);
    vec3 light=vec3(.09,.42,1.);
    if(dist<0.){
        vec2 f=turn(-.48)*q/r;
        vec3 n=vec3(f,sqrt(max(0.,1.-dot(f,f))));
        vec3 wn=vec3(q/r,n.z);
        n.yz=turn(.46+.045*cos(t))*n.yz;
        vec2 coord=vec2(.54+atan(n.x,n.z)/(2.*PI)+.032*sin(t),.5-asin(n.y)/PI);
        vec3 day=texture(earth,coord).rgb;
        float diffuse=dot(wn,normalize(vec3(pos,-.43)));
        float sunlit=S(.42,.93,diffuse);
        float rim=pow(1.-wn.z,3.);
        vec3 ocean=day*vec3(.48,.73,1.)+.022;
        float land=S(-.038,.017,day.r-day.b)*S(.02,.3,day.g);
        float cities=fb(coord*61.)*.78+noise(coord*1400.)*.35;
        vec3 night=vec3(.009,.025,.073)+day.g*.145+vec3(1.,.59,.18)*land*S(.665,.897,cities)*1.32;
        c=mix(night,ocean*1.35,sunlit);
        c+=light*(.28+sunlit)*rim;
        c+=vec3(.34,.47,.74)*sunlit*pow(1.-wn.z,1.2);
    }
    c+=light*corona*(.25+.8*exp(-sd*3.));
    float flare=length((q-pos)*vec2(1.,13.));
    c+=vec3(1.,.71,.42)*(.8*exp(-sd*4.)+2.*exp(-sd*27.)+.65*exp(-flare*4.));
    c+=vec3(1.2,1.2,1.3)*(1.-S(.02,.025,sd));
    finish(c);
}
