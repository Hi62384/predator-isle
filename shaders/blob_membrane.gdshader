shader_type spatial;
render_mode cull_back;
#include "res://shaders/blob_surface_circulation.gdshaderinc"
uniform bool tissue_enabled=true;
uniform float translucency=.5;
uniform float detail_quality=1.0;
uniform float roughness_scale=1.0;
uniform float vein_visibility=1.0;
uniform float microdetail=.6;
uniform vec3 surface_phase=vec3(0.0);
uniform float surface_scale=1.0;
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
	vec3 p=tissue_position*clamp(surface_scale,.65,1.55)+surface_phase*tissue_unit*.38;
	vec3 px=dFdx(p),py=dFdy(p);
	TissueSample membrane=tissue_sample(p,w,2.0,1.05,px,py);
	TissueSample fibers=membrane;fibers.pattern=0.0;
	if(detail_quality>.12)fibers=tissue_sample(p,w,1.0,1.0,px,py);
	TissueSample film=membrane;film.pattern=0.0;
	vec3 stream_scale=vec3(1.2,.55,1.2);
	if(detail_quality>.18)film=tissue_sample(p*stream_scale,w,9.0,1.05,px*stream_scale,py*stream_scale);
	float tension=.25+.45*regional_fields.w;
	float vein=clamp(membrane.pattern*max(.48,regional_fields.x)*vein_visibility,0.0,1.0);
	float stretched=.58+.64*membrane.pigment;
	vec3 color=mix(tissue_substrate_color(COLOR.rgb),vec3(.048,.036,.043),.35)*stretched;
	color=mix(color,vec3(.092,.078,.082),fibers.pattern*tension*.29);
	ALBEDO=color*(1.0-vein*.67)*(1.0-film.pattern*.24);
	ROUGHNESS=clamp((.58+fibers.pattern*.16-film.pattern*.21-vein*.06)*roughness_scale,.27,.88);
	CLEARCOAT=.15+film.pattern*.65;CLEARCOAT_ROUGHNESS=.34-film.pattern*.17;SPECULAR=.30+film.pattern*.22;
	BACKLIGHT=ALBEDO*(.76+film.pattern*.28)*translucency;
	AO=clamp(1.0-fibers.pattern*tension*.16,.78,1.0);
	vec3 slope=mix(membrane.slope*.46,fibers.slope*1.30,tension);
	slope=mix(slope,film.slope*.22,film.pattern*.25);
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.86;SPECULAR=.24;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ROUGHNESS=.85;SPECULAR=.12;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;}
}
