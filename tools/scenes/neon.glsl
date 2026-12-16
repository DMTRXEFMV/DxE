// Layered district, elevated traffic, neon and moving rain.
vec3 city(vec2 p){
    vec3 mag=vec3(1.,.075,.46),blue=vec3(.02,.74,1.);
    vec3 c=mix(vec3(.68,.23,.44),vec3(.075,.067,.24),S(-.2,.57,p.y));
    c+=.25*blue*fb(p*3.+spin(t)*.05);
    float moon=length(p-vec2(-.14*ratio,.282));
    c+=vec3(1.,.37,.37)*(.8*(1.-S(.079,.081,moon))+.25*exp(-8.*moon));
    for(int k=0;k<6;k++){
        float i=float(k);
        vec2 q=p;
        q.x+=p.y*p.x*.108;
        float w=.061+i*.029,xb=q.x/w+i*55.;
        float id=floor(xb),u=fract(xb),seed=rnd(vec2(id,i));
        float height=.09+seed*.38-.079*i+max(abs(q.x)-.3,0.)*.2;
        if(k>2&&abs(q.x)>.52*ratio-.52)height+=.34;
        if(k==5&&abs(q.x)<.21*ratio)height-=.21;
        height-=.28*(1.-S(.13,.5,abs(p.x+.14*ratio)));
        if(u>.964)continue;
        float top=height-.026*step(.17,abs(u-.42));
        vec3 glow=mix(mag,blue,step(.46,seed));
        if(p.y>top){
            float d=distance(vec2((u-.46)*w,p.y-height),vec2(0.,.07));
            if(abs((u-.46)*w)<.0016&&p.y-height<.07)c*=.33;
            c+=vec3(1.,.04,.04)*exp(-137.*d)*(.7+.3*sin(t*9.+seed*16.));
            continue;
        }
        float div=.35+seed*.35;
        float side=step(div,u);
        float y=(top-q.y)*99./(1.+i*.28);
        vec2 win=vec2(u*mix(14.,21.,seed),y);
        float row=rnd(vec2(id,floor(y)));
        float room=rnd(floor(win)+id);
        float lit=S(.65,.94,room*.68+row*.43)*step(.25,fract(win.x))*step(.4,fract(y));
        vec3 wall=vec3(.012,.017,.068)+(.16-.024*i)*vec3(.77,.44,.98);
        wall+=glow*.125*side*seed;
        wall+=mix(vec3(.99,.52,.33),glow+.21,step(.15,row))*lit;
        wall+=glow*.29*(exp(-abs(u-div)*96.)+exp(-abs(top-q.y)*219.));
        if(seed>.43&&k>=2){
            float dist=abs(u-.135);
            float neon=(1.-S(.004,.038,dist))*step(.15,fract(y*.23))+.3*exp(-14.*dist);
            wall+=glow*neon*(.83+.14*sin(y*.41+t*3.));
        }
        if(k>=3 && seed<.45 && y>2.&&y<8.&&u<.91 && u>.25){
            vec2 sign=vec2(u,y);
            float ring=abs(length((sign-vec2(.58,5.))*vec2(3.9,.45))-.72);
            wall=mix(blue,mag,seed*2.)*(.46+.33*sin(t+u*5.))+.63*exp(-18.*ring);
        }
        c=mix(wall,vec3(.53,.19,.48),.54*pow(1.-i*.18,2.));
    }
    c+=.16*mag*exp(-abs(p.y+.12)*7.);
    c+=.35*blue*exp(-length((p-vec2(.46,-.095))*vec2(2.,6.)));
    for(int k=0;k<3;k++){
        float f=float(k);
        float y=p.y+.143+.058*f-.024*sin(p.x*2.+4.*f);
        if(y<0.&&y>-.019)c*=.14;
        vec3 tint=k==1?mag:blue;
        c+=tint*exp(-abs(y)*238.)*.58;
        float lane=p.x*(2.5+f*.23)+(k==1?1.:-1.)*(9.+f*3.)*t/(2.*PI);
        float distance=length(vec2(max(0.,abs(fract(lane)-.5)-.099)*.3,y-.008));
        c+=(tint+.3)*exp(-distance*177.)*(.38+.68*rnd(vec2(f,44.)));
    }
    return c;
}
void main(){
    vec2 p=(uv-.5)*vec2(ratio,1.);
    float water=max(0.,-.265-p.y);
    vec2 ripple=vec2(noise(vec2(p.x*33.,p.y*265.)+spin(8.*t)),noise(vec2(p.x*58.,p.y*570.)+spin(7.*t)))-.5;
    vec3 col=city(p+vec2(.22*ripple.x,2.+ripple.y*.89)*water);
    if(water>0.)col=col*.56+vec3(.024,.012,.043);
    for(int j=1;j<=3;j++){
        float f=float(j);
        vec2 q=vec2(p.x+p.y*.23,p.y)*vec2(82.+f*29.,5.+f*2.);
        q.y+=t*(36.+12.*f)/(2.*PI);
        vec2 drop=fract(q)-.5;
        float n=rnd(vec2(floor(q.x),mod(floor(q.y),12.)));
        col+=.23*vec3(.6,.81,1.)*S(.79,1.,n)*(1.-S(.005,.15,abs(drop.x)))*(1.-S(.01,.43,abs(drop.y)));
    }
    finish(col*1.1);
}
