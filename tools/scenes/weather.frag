#version 330
in vec2 coords;
flat in vec4 paint;
flat in float tail;
out vec4 frag;
void main(){
 vec2 d=vec2(coords.x,max(0.,abs(coords.y)-tail));
 float lum=exp(-2.2*dot(d,d))*(1.-.37*abs(coords.y)/(tail+1.9));
 frag=vec4(paint.rgb,lum*paint.a);
}
