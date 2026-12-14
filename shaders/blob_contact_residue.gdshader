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
	// The angular perturbations can otherwise give coverage at UV=0/1,
	// cutting a visible straight edge through a wet pool. Keep the shape
	// inside the shared plane, including its displaced vertex field.
	float boundary_guard=1.0-smoothstep(.83,.94,r);
	float coverage=(1.0-smoothstep(.80,.98,edge))*boundary_guard;
	float rim=smoothstep(.59,.80,edge)*(1.0-smoothstep(.86,.98,edge));
	float clots=smoothstep(.40,.78,coarse)*(1.0-smoothstep(.38,.86,r));
	float height=coverage*(.13+rim*.67+clots*.49)*(.010+.041*deposit);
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
		float grazing=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),4.0);
		// Dark translucent liquid in the middle; a visibly loaded glossy
		// meniscus and suspended flesh distinguish it from a painted stain.
		ALBEDO=mix(vec3(.035,.025,.037),vec3(.10,.068,.082),field.w*.72+field.z*.23);
		METALLIC=0.0;ROUGHNESS=clamp(.18-field.z*.075-deposit*.045,.065,.22);
		SPECULAR=.50;CLEARCOAT=.96;CLEARCOAT_ROUGHNESS=.085;
		ALPHA=field.x*fade*clamp(.26+deposit*.23+field.w*.20+field.z*.30+grazing*.14,0.0,.94);
	}
}
