void main(){
 vec2 p=uv;
 vec3 c=src(p);
 float lum=dot(c,vec3(.2126,.7152,.0722));
 // horizontal spindrift, passing mountain fronts, service light and aviation beacon
 float wind=.52+.19*sin(2.*t-.35)+.14*sin(3.*t+.85)+.15*sin(t*4.);
 vec2 q=vec2(p.x*3.1,p.y*6.2);
 float cloud=flux(q,vec2(2.4,-.23),1.,.34);
 float mist=flux(p*vec2(6.7,14.)+cloud*.97,vec2(3.43,-.25),2.,.38);
 float mountain=(1.-S(.56,.727,p.x))*(1.-S(.74,.87,p.y));
 c=mix(c,vec3(.69,.75,.81),mountain*S(.32,.89,mist*.39+cloud*.74)*(.24+.27*wind));
 // grains blown over snow banks
 float dist=p.y+.15*p.x-.925-.015*sin(p.x*12.);
 float clumps=flux(vec2(8.*p.x,dist*33.+cloud*1.67),vec2(7.,-.37),5.,.53);
 float cover=exp(-sq(dist/.067));
 c=mix(c,vec3(.76,.803,.86),cover*S(.32,.86,clumps)*(.21+.48*wind));
 float power=pow(.5+.5*cos(t*8.+.3),7.);
 vec2 tower=vec2(.793,.066);
 float lamp=hot(p,tower,vec2(.005,.011));
 c.r*=1.-lamp*(1.-power)*.82;
 c+=vec3(1.,.085,.024)*power*(1.17*cone(p,tower,vec2(.0067,.0142))+.21*hot(p,tower,vec2(.024,.048)));
 c+=vec3(1.,.56,.271)*hot(p,vec2(.876,.563),vec2(.038,.076))*(.32*mist+.032*wind);
 c*=vec3(.88,.93,.97);
 finish(c);
}
