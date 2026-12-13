shader_type spatial;
render_mode blend_mix,depth_draw_never,cull_back;
void fragment(){
	float fresnel=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),4.0);
	// Clear mucus transmits most of the background at its center. The
	// highlight is reflected light, not an opaque grey or silver bead.
	vec3 tint=vec3(.024,.021,.026)*mix(vec3(1.0),COLOR.rgb,.20);
	ALBEDO=tint;
	METALLIC=0.0;ROUGHNESS=.105+fresnel*.07;SPECULAR=.54;
	CLEARCOAT=.95;CLEARCOAT_ROUGHNESS=.105;
	ALPHA=.16+fresnel*.65;
}
