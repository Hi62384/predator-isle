// Original packed, tileable biological patterns. Linear data, not sRGB.
uniform sampler2DArray tissue_patterns : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray micro_tissue_patterns : filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool micro_tissue_ready=false;
uniform float hydration_level=.63;
uniform bool tissue_maps_ready=false;
uniform float tissue_unit=1.0;
uniform float tissue_variant_seed=0.0;
uniform float fold_visibility=1.0;
struct TissueSample { vec3 slope; float pigment; float pattern; };
vec3 tissue_substrate_color(vec3 pigment){
	// Preserve the seed palette and collar blending, while reducing the
	// saturated purple cast shared by otherwise unrelated tissues.
	float luminance=dot(pigment,vec3(.2126,.7152,.0722));
	return mix(pigment,vec3(luminance)*vec3(1.02,.98,1.04),.37)*.78;
}
// Desaturate the underlying tissue, not the dielectric highlights.
// This keeps distinct mauve sacs, warm membranes and dark veins without
// the uniform magenta tint exposed in the actual enrichment gallery.
vec3 tissue_mute_pigment(vec3 pigment,float amount){
	float l=dot(pigment,vec3(.2126,.7152,.0722));
	return mix(pigment,vec3(l)*vec3(1.03,.97,1.04),clamp(amount,0.0,1.0));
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


// Shared rest-space dielectric coating. UV.y can mean hydration, thickness,
// or an organ mask depending on the mesh: it is NOT the whole-body wetness.
// All batches use this same liquid field, coordinates, scale and seed.
TissueSample tissue_liquid_field(vec3 p,vec3 w,vec3 px,vec3 py,float quality){
	TissueSample f;
	f.slope=vec3(0.0);f.pigment=.5;f.pattern=.42;
	if(quality>.10){
		vec3 flow=vec3(1.36,.53,1.36);
		f=tissue_sample(p*flow,w,9.0,1.15,px*flow,py*flow);
	}
	return f;
}
struct TissueCoat {float coverage;float pooling;float roughness;float tint;};
TissueCoat tissue_coat(TissueSample film,float local_wet,float sheltered,float interior){
	TissueCoat c;
	float hydration=clamp(hydration_level,0.0,1.0);
	// Monotonic across the entire control range, including .63 to 1.
	float wetness=1.0-pow(1.0-hydration,2.65);
	float river=smoothstep(.12,.78,film.pattern);
	float basin=smoothstep(.29,.78,film.pigment);
	// Continuous thin film with much thicker irregular rivulets and menisci.
	// At zero hydration, no exterior coating is authored.
	c.pooling=wetness*clamp(.12+.60*river+.19*basin+.22*sheltered+.24*local_wet,0.0,1.0);
	c.coverage=max(interior*.78,wetness*clamp(.68+.24*river+.12*basin+.18*sheltered,0.0,.98));
	c.roughness=clamp(.26-.13*c.pooling-.065*c.coverage+length(film.slope)*.055,.095,.31);
	c.tint=1.0-.17*c.coverage-.15*c.pooling;
	return c;
}
TissueSample micro_tissue_sample(vec3 p,vec3 w,vec3 px,vec3 py,float scale,float quality){
	TissueSample r;
	r.slope=vec3(0.0);r.pigment=.5;r.pattern=0.0;
	if(!micro_tissue_ready||quality<=.37)return r;
	float density=scale/max(tissue_unit,.12);
	float layer=step(.5,fract(sin(tissue_variant_seed*.173+scale*.31)*27.17));
	vec3 q=p*density,dx=px*density,dy=py*density;
	vec4 a=textureGrad(micro_tissue_patterns,vec3(q.zy,layer),dx.zy,dy.zy);
	vec4 b=textureGrad(micro_tissue_patterns,vec3(q.xz,layer),dx.xz,dy.xz);
	vec4 c=textureGrad(micro_tissue_patterns,vec3(q.xy,layer),dx.xy,dy.xy);
	vec2 ax=a.rg*2.0-1.0,by=b.rg*2.0-1.0,cz=c.rg*2.0-1.0;
	r.slope=vec3(0.0,ax.y,ax.x)*w.x+vec3(by.x,0.0,by.y)*w.y+vec3(cz.x,cz.y,0.0)*w.z;
	float fade=smoothstep(.37,.82,quality);
	r.slope*=fade;
	r.pigment=mix(.5,dot(vec3(a.b,b.b,c.b),w),fade);
	r.pattern=dot(vec3(a.a,b.a,c.a),w)*fade;
	return r;
}
