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
	TissueSample film=tissue_liquid_field(p,w,px,py,detail_quality);
	TissueSample micro=micro_tissue_sample(p,w,px,py,2.5,detail_quality);
	TissueCoat coat=tissue_coat(film,0.0,regional_fields.w*.42,0.0);
	float tension=.25+.45*regional_fields.w;
	float vein=clamp(membrane.pattern*max(.48,regional_fields.x)*vein_visibility,0.0,1.0);
	float stretched=.78+.40*membrane.pigment;
	vec3 color=mix(tissue_substrate_color(COLOR.rgb),vec3(.048,.036,.043),.35)*stretched;
	color=mix(color,vec3(.076,.052,.066),fibers.pattern*tension*.23);
	ALBEDO=color*(1.0-vein*.48)*coat.tint*(1.0+(micro.pigment-.5)*.25*microdetail);
	ROUGHNESS=clamp(mix((.57+fibers.pattern*.13-vein*.06)*roughness_scale,.30-coat.pooling*.14+length(micro.slope)*.04,coat.coverage*.89),.13,.88);
	METALLIC=0.0;CLEARCOAT=coat.coverage*(.64+.30*coat.pooling);CLEARCOAT_ROUGHNESS=coat.roughness;SPECULAR=.26+coat.coverage*.10;
	BACKLIGHT=ALBEDO*vec3(1.12,.72,.91)*(.76+film.pattern*.28)*translucency;
	AO=clamp(1.0-fibers.pattern*tension*.16,.78,1.0);
	vec3 slope=mix(membrane.slope*.25,fibers.slope*.84,tension);
	slope=mix(slope+micro.slope*.29,film.slope*.14,coat.pooling*.31);
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.86;SPECULAR=.24;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ROUGHNESS=.85;SPECULAR=.12;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;}
}
