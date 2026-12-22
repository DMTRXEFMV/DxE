layout(location=0) out vec4 field;
float gas(vec2 p,float t){
 vec2 p0=p+vec2(t*233.,t*49.);
 float band=rnoise(p0*vec2(29.,17.))-.5;
 float m=rnoise(p0*vec2(85.,68.)+band)-.5;
 float w=rnoise(p0*vec2(280.,219.)+m)-.5;
 vec2 v=p0+vec2(.034*m+.012*band,.021*band+.007*m+.003*w);
 float base=(rnoise(v*vec2(15.,34.))-.5)*.51+(rnoise(v*vec2(58.,142.))-.5)*.44;
 float a=base+(rnoise(v*vec2(142.,269.))-.5)*.57;
 float b=(rnoise(v*vec2(226.,461.)+a*.55)-.5)*.40;
 float c=(rnoise(v*vec2(404.,867.)+b+a)-.5)*.29;
 float d=(rnoise(v*vec2(817.,1350.)+c)-.5)*.19;
 float e=(rnoise(v*vec2(1817.,1680.))-.5)*.14;
 float strand=abs(rnoise(v*vec2(24.,348.)+a*.64)-.5);
 return a+b+c+d+e+.25*exp(-23.*strand)+.19*band;
}
void main(){
 // Match both edges of the angular atlas.
 float k=smoothstep(.72,1.,uv.x);
 vec2 p=uv;vec2 q=p-vec2(1,0);
 vec2 a=vec2(gas(p,0.),gas(p,1.)),b=vec2(gas(q,0.),gas(q,1.));
 vec2 v=mix(a,b,k)*inversesqrt(k*k+(1.-k)*(1.-k));
 field=vec4(clamp(v*.57+.49,0.,1.),0.,1.);
}
