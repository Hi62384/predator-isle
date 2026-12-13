shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;
uniform bool water_ripple=false;
uniform float age=0.0;
uniform float variation=0.0;
float residue_hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float residue_noise(vec2 p){
	vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
	return mix(mix(residue_hash(i),residue_hash(i+vec2(1,0)),f.x),mix(residue_hash(i+vec2(0,1)),residue_hash(i+vec2(1,1)),f.x),f.y);
}
void fragment(){
	vec2 p=UV*2.0-1.0;
	float a=atan(p.y,p.x),r=length(p);
	float irregular=residue_noise(p*4.8+variation);
	float edge=r+sin(a*5.0+variation)*.085+sin(a*13.0-variation)*.037+(irregular-.5)*.13;
	float fade=1.0-smoothstep(.55,1.0,age);
	if(water_ripple){
		float radius=.12+age*.75;
		float ring=1.0-smoothstep(.026,.065,abs(r-radius));
		float second=1.0-smoothstep(.02,.055,abs(r-radius*.66));
		ALBEDO=vec3(.39,.45,.51);
		ROUGHNESS=.19;SPECULAR=.55;ALPHA=(ring*.32+second*.16)*fade;
	}else{
		float coverage=(1.0-smoothstep(.58,.93,edge))*fade;
		float meniscus=smoothstep(.58,.77,edge)*(1.0-smoothstep(.80,.92,edge));
		float film=residue_noise(p*12.0+vec2(variation,-variation));
		ALBEDO=mix(vec3(.020,.013,.023),vec3(.056,.038,.057),film);
		METALLIC=0.0;ROUGHNESS=.13+film*.12;SPECULAR=.52;CLEARCOAT=.90;CLEARCOAT_ROUGHNESS=.13;
		ALPHA=coverage*clamp(.20+film*.35+meniscus*.32,.0,.87);
	}
}
