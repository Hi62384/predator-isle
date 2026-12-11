shader_type spatial;
render_mode blend_mix,depth_draw_opaque,cull_back;
void fragment(){
	float edge=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),2.2);
	vec3 tint=vec3(.115,.108,.125)*mix(vec3(1.0),COLOR.rgb,.45);
	ALBEDO=mix(tint,vec3(.41,.40,.43),edge*.62);
	ROUGHNESS=.24+edge*.10;SPECULAR=.61;CLEARCOAT=.45;CLEARCOAT_ROUGHNESS=.29;
	RIM=.25;RIM_TINT=.1;
	ALPHA=.33+edge*.46;
}
