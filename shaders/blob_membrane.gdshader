shader_type spatial;
render_mode cull_back;
#include "res://shaders/blob_surface_circulation.gdshaderinc"
uniform bool tissue_enabled=true;
uniform float translucency=.5;
uniform float detail_quality=1.0;
uniform bool debug_regions=false;
varying vec3 tissue_position;
varying vec3 tissue_rest_normal;
varying vec4 regional_fields;
void vertex(){
	tissue_position=VERTEX;tissue_rest_normal=NORMAL;regional_fields=CUSTOM3;
	VERTEX=deform_vertex(VERTEX,CUSTOM1,CUSTOM2,CUSTOM0);
	NORMAL=deform_normal(tissue_position,NORMAL,CUSTOM1,CUSTOM2,CUSTOM0);
}
#include "res://shaders/blob_regional_tissue.gdshaderinc"
void fragment(){
	vec3 w=tissue_weights(tissue_rest_normal);
	vec3 px=dFdx(tissue_position),py=dFdy(tissue_position);
	TissueSample membrane=tissue_sample(tissue_position,w,2.0,1.05,px,py);
	TissueSample fibers=membrane;if(detail_quality>.12)fibers=tissue_sample(tissue_position,w,1.0,1.0,px,py);
	float tension=.25+.45*regional_fields.w;
	float vein=membrane.pattern*max(.48,regional_fields.x);
	float stretched=.68+.35*membrane.pigment;
	ALBEDO=mix(COLOR.rgb,vec3(.073,.032,.053),.27)*stretched*(1.0-vein*.58);
	ROUGHNESS=clamp(.35+fibers.pattern*.24-vein*.09,.26,.68);
	CLEARCOAT=.23;CLEARCOAT_ROUGHNESS=.32;SPECULAR=.42;
	BACKLIGHT=ALBEDO*.85*translucency;
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,mix(membrane.slope,fibers.slope,tension),detail_quality*.55);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.86;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ROUGHNESS=.85;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);}
}
