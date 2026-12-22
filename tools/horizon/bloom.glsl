uniform sampler2D src;
uniform vec2 axis;
layout(location=0) out vec4 glow;
void main(){
 vec2 d=axis/vec2(textureSize(src,0));
 vec3 c=texture(src,uv).rgb*.227027;
 c+=.316216*(texture(src,uv+1.384615*d).rgb+texture(src,uv-1.384615*d).rgb);
 c+=.070270*(texture(src,uv+3.230769*d).rgb+texture(src,uv-3.230769*d).rgb);
 glow=vec4(c,1.);
}
