shader_type spatial;
render_mode blend_mix,depth_draw_opaque,cull_back;
void fragment(){
	float edge=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),2.2);
	vec3 tint=vec3(.072,.066,.077)*mix(vec3(1.0),COLOR.rgb,.32);
	ALBEDO=mix(tint,vec3(.48,.47,.50),edge*.58);
	ROUGHNESS=.16+edge*.12;SPECULAR=.66;CLEARCOAT=.72;CLEARCOAT_ROUGHNESS=.18;
	RIM=.25;RIM_TINT=.1;
	ALPHA=.24+edge*.57;
}
