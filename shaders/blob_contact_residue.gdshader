shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;
uniform bool water_ripple=false;
uniform float age=0.0;
uniform float variation=0.0;
void fragment(){
	vec2 p=UV*2.0-1.0;
	float a=atan(p.y,p.x);
	float r=length(p);
	float edge=r+sin(a*7.0+variation)*.065+sin(a*13.0-variation)*.035;
	float fade=1.0-smoothstep(.55,1.0,age);
	if(water_ripple){
		float radius=.12+age*.75;
		float ring=1.0-smoothstep(.026,.065,abs(r-radius));
		float second=1.0-smoothstep(.02,.055,abs(r-radius*.66));
		ALBEDO=vec3(.39,.45,.51);
		ROUGHNESS=.19;SPECULAR=.55;ALPHA=(ring*.32+second*.16)*fade;
	}else{
		float coverage=(1.0-smoothstep(.53,.91,edge))*fade;
		float film=.5+.5*sin(p.x*19.0+p.y*11.0+variation)*sin(p.y*24.0-variation);
		ALBEDO=mix(vec3(.043,.029,.051),vec3(.12,.08,.14),film);
		ROUGHNESS=.20+film*.14;SPECULAR=.5;CLEARCOAT=.35;
		ALPHA=coverage*(.30+film*.29);
	}
}
