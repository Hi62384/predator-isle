shader_type spatial;
// The only transparent tissue batch. All structural mass and major
// cavities remain opaque, so this layer cannot replace body geometry.
render_mode blend_mix,depth_draw_never,cull_back;
#include "res://shaders/blob_surface_circulation.gdshaderinc"
#include "res://shaders/blob_regional_tissue.gdshaderinc"
uniform bool tissue_enabled=true;
uniform bool debug_regions=false;
uniform float translucency=.5;
uniform float detail_quality=1.0;
uniform float roughness_scale=1.0;
uniform float vein_visibility=1.0;
uniform float microdetail=.6;
uniform vec3 surface_phase=vec3(0.0);
uniform float surface_scale=1.0;
varying vec3 tissue_position;
varying vec3 tissue_rest_normal;
varying vec4 regional_fields;
void vertex(){
	tissue_position=VERTEX;tissue_rest_normal=NORMAL;regional_fields=CUSTOM3;
	VERTEX=deform_vertex(VERTEX,CUSTOM1,CUSTOM2,CUSTOM0);
	NORMAL=deform_normal(tissue_position,NORMAL,CUSTOM1,CUSTOM2,CUSTOM0);
}
void fragment(){
	vec3 w=tissue_weights(tissue_rest_normal);
	vec3 p=tissue_position*clamp(surface_scale,.65,1.55)+surface_phase*tissue_unit*.38;
	vec3 px=dFdx(p),py=dFdy(p);
	TissueSample vascular=tissue_sample(p,w,2.0,1.18,px,py);
	TissueSample film=tissue_liquid_field(p,w,px,py,detail_quality);
	TissueSample micro=micro_tissue_sample(p,w,px,py,2.5,detail_quality);
	TissueSample fibers=vascular;fibers.pattern=0.0;
	if(detail_quality>.18)fibers=tissue_sample(p,w,1.0,1.10,px,py);
	float vein=clamp(vascular.pattern*(.64+.36*regional_fields.x)*vein_visibility,0.0,1.0);
	float rim=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),3.5);
	float thick=clamp(UV.y,0.0,1.0);
	float liquid=1.0-smoothstep(3.3,4.7,UV.x);
	float fascicle=smoothstep(.28,.78,fibers.pattern)*(.35+.65*thick)*(1.0-liquid);
	TissueCoat coat=tissue_coat(film,thick*.28,regional_fields.w*.42,liquid*.75);
	vec3 tint=mix(tissue_substrate_color(COLOR.rgb),vec3(.028,.022,.030),.24);
	tint*=.57+.69*vascular.pigment;
	tint=mix(tint,vec3(.110,.090,.100),fascicle*.42);
	tint=mix(tint,vec3(.012,.007,.014),vein*.68);
	tint=mix(tint,vec3(.023,.024,.027),liquid*.65);
	ALBEDO=tint*coat.tint*(1.0+(micro.pigment-.5)*.42*microdetail*(1.0-liquid));
	float wet_rough=mix(.29,.13,coat.pooling);
	ROUGHNESS=clamp(mix(mix((.54+thick*.13+fibers.pattern*.10)*roughness_scale,wet_rough,coat.coverage*.88),.115+rim*.07,liquid),.10,.87);
	METALLIC=0.0;
	SPECULAR=mix(.29+coat.coverage*.24,.53,liquid);
	CLEARCOAT=mix(coat.coverage,.96,liquid);
	CLEARCOAT_ROUGHNESS=mix(coat.roughness,.11,liquid);
	BACKLIGHT=ALBEDO*(.35+.50*(1.0-thick))*translucency;
	// Dense rims and bundles remain legible while thin centers transmit.
	// Holes are geometric openings; alpha never cuts fake holes in a sheet.
	float ligament=smoothstep(.35,.90,thick);
	ALPHA=mix(clamp(.08+ligament*.49+vein*.23+fascicle*.23+rim*.43+coat.pooling*.06-translucency*.12,.075,.94),clamp(.065+rim*.63+thick*.20,.09,.88),liquid);
	vec3 slope=mix(vascular.slope*.26+fibers.slope*.98+micro.slope*.48+film.slope*.14,film.slope*.10,liquid);
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.85;SPECULAR=.24;ALPHA=.82;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ALPHA=.82;CLEARCOAT=0.0;ROUGHNESS=.85;SPECULAR=.12;BACKLIGHT=vec3(0.0);}
}
