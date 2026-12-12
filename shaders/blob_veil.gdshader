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
	vec3 stretch=vec3(1.45,.54,1.45);
	TissueSample film=tissue_sample(p*stretch,w,9.0,1.05,px*stretch,py*stretch);
	TissueSample fibers=vascular;fibers.pattern=0.0;
	if(detail_quality>.18)fibers=tissue_sample(p,w,1.0,1.10,px,py);
	float vein=clamp(vascular.pattern*(.64+.36*regional_fields.x)*vein_visibility,0.0,1.0);
	float rim=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),2.2);
	float thick=clamp(UV.y,0.0,1.0);
	float liquid=1.0-smoothstep(3.3,4.7,UV.x);
	float fascicle=smoothstep(.28,.78,fibers.pattern)*(.35+.65*thick)*(1.0-liquid);
	vec3 tint=mix(tissue_substrate_color(COLOR.rgb),vec3(.045,.038,.042),.44);
	tint*=.57+.69*vascular.pigment;
	tint=mix(tint,vec3(.110,.090,.100),fascicle*.42);
	tint=mix(tint,vec3(.012,.007,.014),vein*.68);
	tint=mix(tint,vec3(.055,.056,.059),liquid*(.40+.24*rim));
	ALBEDO=tint*(1.0-film.pattern*.18*(1.0-liquid));
	ROUGHNESS=clamp(mix(.51+thick*.15+fibers.pattern*.10-film.pattern*.24,.13+rim*.08,liquid)*roughness_scale,.13,.87);
	SPECULAR=mix(.37+film.pattern*.14,.56,liquid);
	CLEARCOAT=mix(clamp(.15+film.pattern*.65+vein*.13,0.0,.92),.84,liquid);
	CLEARCOAT_ROUGHNESS=mix(.31-film.pattern*.15,.14,liquid);
	BACKLIGHT=ALBEDO*(.35+.50*(1.0-thick))*translucency;
	// Dense rims and bundles remain legible while thin centers transmit.
	// Holes are geometric openings; alpha never cuts fake holes in a sheet.
	ALPHA=mix(clamp(.22+thick*.44+vein*.22+fascicle*.19+rim*.14+film.pattern*.04-translucency*.09,.23,.93),clamp(.20+rim*.42+thick*.12,.22,.76),liquid);
	vec3 slope=mix(vascular.slope*.26+fibers.slope*.91+film.slope*.10,film.slope*.05,liquid);
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.85;SPECULAR=.24;ALPHA=.82;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ALPHA=.82;CLEARCOAT=0.0;ROUGHNESS=.85;SPECULAR=.12;BACKLIGHT=vec3(0.0);}
}
