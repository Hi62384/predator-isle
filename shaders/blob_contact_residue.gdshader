shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;
uniform bool water_ripple=false;
uniform float age=0.0;
uniform float variation=0.0;
uniform float deposit : hint_range(0.0,1.0)=0.5;
uniform float smear : hint_range(0.0,1.0)=0.0;
uniform vec2 footprint=vec2(1.0);
float residue_hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float residue_noise(vec2 p){
	vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
	return mix(mix(residue_hash(i),residue_hash(i+vec2(1,0)),f.x),mix(residue_hash(i+vec2(0,1)),residue_hash(i+vec2(1,1)),f.x),f.y);
}
// One connected deposit with unequal lobes, a raised meniscus and suspended
// clots. Geometry and shading sample this same field instead of an opaque disk.
vec4 residue_field(vec2 p){
	float r=length(p),a=r>.00001?atan(p.y,p.x):0.0;
	float coarse=residue_noise(p*3.2+vec2(variation,-variation*.71));
	float lobes=(sin(a*5.0+variation)*.085+sin(a*9.0-variation)*.045)*smoothstep(.08,.28,r);
	float edge=r+lobes+(coarse-.5)*.16;
	edge+=sin(p.y*7.0+variation)*p.x*.065*smear;
	float coverage=1.0-smoothstep(.61,.96,edge);
	float rim=smoothstep(.49,.70,edge)*(1.0-smoothstep(.76,.94,edge));
	float clots=smoothstep(.38,.78,coarse)*(1.0-smoothstep(.38,.86,r));
	float height=coverage*(.16+rim*.48+clots*.52)*(.008+.035*deposit);
	return vec4(coverage,height,rim,clots);
}
void vertex(){
	if(!water_ripple){
		vec4 field=residue_field(UV*2.0-1.0);
		VERTEX.y+=field.y*(1.0-smoothstep(.55,1.0,age));
	}
}
void fragment(){
	vec2 p=UV*2.0-1.0;
	float r=length(p),fade=1.0-smoothstep(.55,1.0,age);
	if(water_ripple){
		float radius=.12+age*.75;
		float ring=1.0-smoothstep(.026,.065,abs(r-radius));
		float second=1.0-smoothstep(.02,.055,abs(r-radius*.66));
		ALBEDO=vec3(.39,.45,.51);
		ROUGHNESS=.19;SPECULAR=.55;ALPHA=(ring*.32+second*.16)*fade;
	}else{
		vec4 field=residue_field(p);
		const float e=.025;
		vec2 slope=vec2(residue_field(p+vec2(e,0)).y-residue_field(p-vec2(e,0)).y,
			residue_field(p+vec2(0,e)).y-residue_field(p-vec2(0,e)).y)/(2.0*e);
		// p spans two units while the physical mark spans its own footprint.
		// Normals soften with the same fading height as the actual meniscus.
		NORMAL_MAP=normalize(vec3(-slope*2.0/max(footprint,vec2(.001))*fade,1.0))*.5+.5;
		NORMAL_MAP_DEPTH=1.0;
		ALBEDO=mix(vec3(.026,.018,.030),vec3(.105,.070,.102),field.w*.74+field.z*.16);
		METALLIC=0.0;ROUGHNESS=clamp(.20-field.z*.065-deposit*.045,.085,.24);
		SPECULAR=.44;CLEARCOAT=.88;CLEARCOAT_ROUGHNESS=.105;
		ALPHA=field.x*fade*clamp(.30+deposit*.32+field.w*.18+field.z*.14,0.0,.94);
	}
}
