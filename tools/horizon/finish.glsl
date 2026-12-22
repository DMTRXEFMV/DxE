uniform sampler2D hdr,b0,b1,b2,b3,b4,b5;
layout(location=0) out vec4 color;
vec3 curve(vec3 x){
 return (x*(2.45*x+.025))/(x*(2.3*x+.56)+.138);
}
void main(){
 vec2 p=at(uv);
 vec3 src=texture(hdr,uv).rgb;
 vec3 g=texture(b0,uv).rgb*.123+texture(b1,uv).rgb*.121+texture(b2,uv).rgb*.084+texture(b3,uv).rgb*.039+texture(b4,uv).rgb*.024+texture(b5,uv).rgb*.017;
 vec3 lin=src+g*vec3(1.14,.91,.76);
 float haze=exp(-pow(abs(p.y-.05)*1.63,.88));
 lin+=vec3(.024,.012,.005)*haze*exp(-abs(p.x)*.09);
 vec2 shift=vec2(1./size.x,0);
 vec3 flare=vec3(0.);
 for(int i=-4;i<=4;i++)flare+=texture(b3,uv+shift*(float(i)*size.y*.098)).rgb;
 lin+=.0028*flare*vec3(1.,.79,.57);
 lin*=.83;
 vec3 mapped=curve(lin);
 vec3 col=pow(max(mapped,vec3(0)),vec3(1./2.21));
 col+=vec3(.002,.003,.006);
 col+=(n(uv*size)-.5)*.006;
 color=vec4(col,1.);
}
