// Airglow geometry at three altitudes along the night limb. Solar activity drifts in phase.
float discharge(float at,float w){
 float q=abs(fract(u-at+.5)-.5);
 return exp(-sq(q/w));
}
float storm(vec2 center,float at,vec2 p,vec3 base){
 float load=.66*discharge(at,.012)+.23*discharge(at+.023,.011)+.34*discharge(at+.051,.017);
 vec2 d=(p-center)*vec2(1.95,1.);
 float bulk=exp(-sq(d/.09))*.34+exp(-sq(d/.036))*.89;
 return load*bulk*(.2+.65*fb(p*vec2(135.,67.))+.79*smoothstep(.03,.38,base.b));
}
void main(){
 vec2 p=uv;vec3 c=src(p);
 float edge=.408+.423*sq(p.x-.339);
 float h=edge-p.y;
 float cover=1.-S(.623,.751,p.x);
 vec3 radiance=vec3(0.);
 if(h>-.09&&h<.351&&cover>0.){
   float band=flux(vec2(p.x*5.,3.7),vec2(1.4,0.),1.,.45);
   float polar=.73+.18*cos(t)+.09*sin(2.*t+.3);
   vec3 sky=vec3(.12,.52,.85)*exp(-abs(h)*50.);
   radiance=sky*(.134+.12*polar);
   for(int i=0;i<6;i++){
      float k=float(i);
      float lon=p.x+.03*band+.024*sin(t*2.+k*.426+p.x*8.);
      float height=.024+.007*k+.012*sin(12.*lon-1.6*band+.36*k+t)+.021*(band-.32);
      float ray=flux(vec2(lon*65.+k,1.8+k),vec2(4.,0.),2.,.153);
      float top=.026+.091*sq(ray);
      float curtain=exp(-max(0.,h-height)/top)*S(-.017,.003,h-height);
      vec3 hue=mix(vec3(.136,.89,.56),vec3(.34,.21,.53),S(.0,.105,h-height));
      radiance+=hue*curtain*polar*(.045+.125*ray)*S(.05,.81,band);
   }
   c+=radiance*cover;
 }
 if(p.y>edge){
  float fog=storm(vec2(.203,.671),.148,p,c)+.83*storm(vec2(.349,.837),.544,p,c)+.44*storm(vec2(.279,.523),.714,p,c)+.73*storm(vec2(.555,.925),.933,p,c);
  c+=vec3(.492,.67,.966)*fog;
  float line=hot(p,vec2(.54,.691),vec2(.234,.182))*S(.013,.146,c.r-c.b);
  c+=line*vec3(.143,.086,.049)*(.67+.33*sin(t+11.*p.x));
 }
 vec2 lamp=vec2(.955,.148);
 c+=vec3(1.,.61,.297)*hot(p,lamp,vec2(.043,.069))*(.052+.051*cos(2.*t-.04));
 finish(c);
}
