// Original packed, tileable biological patterns. Linear data, not sRGB.
uniform sampler2DArray tissue_patterns : filter_linear_mipmap, repeat_enable;
uniform bool tissue_maps_ready=false;
uniform float tissue_unit=1.0;
uniform float tissue_variant_seed=0.0;
uniform float fold_visibility=1.0;
struct TissueSample { vec3 slope; float pigment; float pattern; };
vec3 tissue_substrate_color(vec3 pigment){
	// Preserve the seed palette and collar blending, while reducing the
	// saturated purple cast shared by otherwise unrelated tissues.
	float luminance=dot(pigment,vec3(.2126,.7152,.0722));
	return mix(pigment,vec3(luminance)*vec3(1.02,.98,1.04),.38);
}
vec3 tissue_output_color(vec3 linear_color,bool srgb){
	vec3 c=max(linear_color,vec3(0.0));
	if(!srgb)return c;
	return mix(c*12.92,1.055*pow(c,vec3(1.0/2.4))-.055,step(vec3(.0031308),c));
}
TissueSample tissue_sample(vec3 p,vec3 weights,float layer,float scale,vec3 px,vec3 py){
	TissueSample result;
	if(!tissue_maps_ready){result.slope=vec3(0.0);result.pigment=.5;result.pattern=0.0;return result;}
	float density=scale/max(tissue_unit,.12);
	float variant=step(.5,fract(sin(tissue_variant_seed*.131+layer*7.31)*19.79));
	layer+=variant*11.0;
	vec3 q=p*density,dx=px*density,dy=py*density;
	vec4 a=textureGrad(tissue_patterns,vec3(q.zy,layer),dx.zy,dy.zy);
	vec4 b=textureGrad(tissue_patterns,vec3(q.xz,layer),dx.xz,dy.xz);
	vec4 c=textureGrad(tissue_patterns,vec3(q.xy,layer),dx.xy,dy.xy);
	vec2 ax=a.rg*2.0-1.0,by=b.rg*2.0-1.0,cz=c.rg*2.0-1.0;
	result.slope=vec3(0.0,ax.y,ax.x)*weights.x+vec3(by.x,0.0,by.y)*weights.y+vec3(cz.x,cz.y,0.0)*weights.z;
	result.pigment=dot(vec3(a.b,b.b,c.b),weights);
	result.pattern=dot(vec3(a.a,b.a,c.a),weights);
	return result;
}
vec3 tissue_weights(vec3 n){vec3 w=pow(abs(normalize(n))+vec3(.0001),vec3(4.0));return w/max(dot(w,vec3(1.0)),.0001);}
vec3 bounded_tissue_normal(vec3 n,vec3 position,vec3 rest,vec3 slope,float strength){
	// Use filtered texture slopes, not differentiating procedural hash noise.
	// Convert the rest-space slope into the current surface's view-space frame.
	vec3 dx=dFdx(position),dy=dFdy(position);
	vec3 r1=cross(dy,n),r2=cross(n,dx);
	float det=dot(dx,r1);
	if(abs(det)<1e-10)return n;
	vec3 gradient=(dot(slope,dFdx(rest))*r1+dot(slope,dFdy(rest))*r2)/det;
	gradient-=n*dot(gradient,n);
	float magnitude=length(gradient);
	gradient*=min(1.0,.65/max(magnitude,.00001));
	return normalize(n-gradient*clamp(strength,0.0,1.0));
}
