void main(){
 vec2 p=uv;
 vec3 c=src(p);
 vec2 center=vec2(.755,.841);
 // light bouncing from the stream into occluded parts of the foundry
 float beat=.46+.16*sin(4.*t+.7)+.13*sin(9.*t)+.08*cos(25.*t)+.16*sin(15.*t+.5)+.07*sin(46.*t);
 float fire=hot(p,center,vec2(.148,.21))+.55*hot(p,vec2(.755,.979),vec2(.32,.08));
 float iron=S(.05,.46,c.r-c.b);
 c*=1.+(beat-.46)*iron*(.31+.46*fire);
 vec3 gold=vec3(1.,.407,.095);
 c+=gold*fire*(.016+.102*beat);
 // Turbulent incandescence follows gravity, acceleration visibly increases near the bath.
 float dh=sqrt(max(0.,p.y-.302));
 float bend=flux(vec2(56.*p.x,dh*22.),vec2(-.73,12.),10.,.128);
 float dist=abs(p.x-(.755-.0035*S(.35,.52,p.y)+.00125*bend));
 float tube=S(.32,.389,p.y)*(1.-S(.83,.859,p.y));
 float radius=.004-.0013*(p.y-.35)+.0028*bend;
 c+=tube*(gold*exp(-dist/.015)*(.11+.45*bend+.19*beat)+vec3(1.,.94,.69)*(1.-S(radius,radius+.0016,dist))*.57);
 float pool=hot(p,center,vec2(.045,.018));
 c+=gold*pool*(flux(vec2(p.x*124.,p.y*91.),vec2(3.,.5),12.,.7)-.32)*1.3;
 c+=vec3(1.,.62,.23)*hot(p,center,vec2(.028,.039))*(beat*.65+.13);
 // drifting smoke in the backlight around the rising column
 float rise=flux(p*vec2(11.,6.),vec2(-.37,-3.),3.,.5);
 float smoke=flux(p*vec2(27.,14.)+rise*1.69,vec2(-.6,-4.1),3.,.3);
 vec2 r=p-center;
 float height=-r.y;
 float plume=exp(-sq((r.x+.142*height+.066*height*(rise-.5))/(.027+.133*max(0.,height))))*S(.0,.07,height)*(1.-S(.22,.88,height));
 c+=vec3(.355,.179,.086)*plume*S(.267,.87,smoke)*(.51+.74*beat);
 c+=vec3(.16,.106,.064)*hot(p,vec2(.316,.58),vec2(.203,.43))*S(.34,.79,rise)*.5;
 c+=hot(p,vec2(.12,.19),vec2(.2,.37))*vec3(.028,.037,.036)*(rise-.25);
 finish(c);
}
