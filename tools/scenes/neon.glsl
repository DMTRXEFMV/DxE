// Rain ring intersections on a level road plane; expanding waves are foreshortened.
float ring(vec2 p,float seed){
 vec2 id=floor(p)+seed;
 vec2 f=fract(p)-.5;
 float r=rnd(id);
 f-=.14*rot(70.*r);
 float age=fract(u*(16.+floor(r*12.))+r*47.);
 float l=length(f);
 float d=(l-.32*age)*60.;
 return (exp(-d*d)-.46*exp(-sq(d-1.6))+.46*exp(-sq(d+3.8)))*S(.0,.085,age)*(1.-S(.25,1.,age))*(.08+r*.92);
}
float plume(vec2 p,vec2 base,vec2 wind,float seed){
 float age=(base.y-p.y)/wind.y;
 vec2 q=vec2((p.x-base.x-wind.x*age)*R,p.y-base.y);
 if(abs(q.x)>.43 || age<-.2 || age>1.3)return 0.;
 float a=max(age,.03);
 float curl=flux(iso(p)*16.,vec2(2.5,-4.),3.,seed);
 q.x+=a*(curl-.48)*.24;
 float edge=exp(-sq(q.x/(.012+.123*a)))*S(-.02,.08,age)*(1.-S(.23,1.16,age));
 float density=flux(iso(p)*31.+1.8*curl,vec2(2.3,-4.5),4.,seed);
 return edge*S(.24,.81,density);
}
void main(){
 vec2 p=uv;
 vec3 c=src(p);
 float luma=dot(c,vec3(.29,.57,.14));
 // Rear lamps and shop signs light the rain and the ground.
 float halo=hot(p,vec2(.833,.60),vec2(.146,.031));
 c+=vec3(.128,.012,.003)*halo*(.85+.11*sin(t*3.)+.04*sin(t*11.));
 float banner=hot(p,vec2(.147,.328),vec2(.086,.435));
 float blink=1.-.52*pow(.5+.5*cos(3.*t+.9),86.)*pow(.5+.5*cos(73.*t),4.);
 c.r*=mix(1.,blink,banner);
 float vapor=plume(p,vec2(.775,.715),vec2(.071,.115),.24)
             +plume(p,vec2(.917,.713),vec2(.077,.101),.8);
 c+=vec3(.22,.172,.181)*vapor;
 float streetFog=plume(p,vec2(.357,.64),vec2(.08,.255),.11);
 c+=vec3(.28,.204,.152)*streetFog;
 if(p.y>.626){
   float far=1.-S(.485,.565,p.x), near=S(.783,.86,p.y);
   float vis=max(far*S(.63,.76,p.y),near)*S(.092,.23,p.x);
   float depth=max(.016,p.y-.566);
   vec2 world=vec2((p.x-.46)*2.2/depth,1./depth);
   float hit=ring(world*3.1,.8)+ring(world*4.85+.7,2.52)*.75;
   vec3 tint=src(vec2(p.x,p.y-.021))*.6+vec3(.134,.185,.217);
   float r=flux(world*vec2(3.1,13.),vec2(1.,3.),7.,.1);
   c+=vis*(tint*hit*.68+(c+.05)*(r-.5)*.51);
 }
 float mist=flux(p*vec2(6.,12.),vec2(2.43,-.68),2.,.4);
 c+=vec3(.046,.089,.125)*(mist-.4)*hot(p,vec2(.47,.57),vec2(.21,.105));
 finish(c);
}
