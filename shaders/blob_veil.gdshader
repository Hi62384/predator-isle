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
	NORMAL=deform_normal(tissue_position,VERTEX,NORMAL,CUSTOM1,CUSTOM2,CUSTOM0);
}
void fragment(){
	vec3 w=tissue_weights(tissue_rest_normal);
	vec3 p=tissue_position*clamp(surface_scale,.65,1.55)+surface_phase*tissue_unit*.38;
	vec3 px=dFdx(p),py=dFdy(p);
	float liquid=1.0-smoothstep(3.3,4.7,UV.x);
	TissueSample vascular=tissue_sample(p,w,2.0,1.18,px,py);
	TissueSample film=tissue_liquid_field(p,w,px,py,detail_quality);
	TissueSample micro=vascular;micro.pigment=.5;micro.slope=vec3(0.0);micro.pattern=0.0;
	TissueSample fibers=vascular;fibers.pattern=0.0;
	// A pure liquid strand uses the film slope and liquid roughness.
	// Neither skin microstructure nor fibrous shading contributes to
	// its final color/normal. Avoid their extra atlas reads on these pixels.
	if(liquid<1.0){
		micro=micro_tissue_sample(p,w,px,py,2.5,detail_quality);
		if(detail_quality>.18)fibers=tissue_sample(p,w,1.0,1.10,px,py);
	}
	float vein=clamp(vascular.pattern*(.64+.36*regional_fields.x)*vein_visibility,0.0,1.0);
	float rim=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),3.5);
	float thick=clamp(UV.y,0.0,1.0);
	float ligament=smoothstep(.28,.88,thick);
	float fascicle=smoothstep(.28,.78,fibers.pattern)*(.22+.78*ligament)*(1.0-liquid);
	TissueCoat coat=tissue_coat(film,thick*.28,regional_fields.w*.42,liquid*.75);
	float hydrated=1.0-pow(1.0-clamp(hydration_level,0.0,1.0),2.65);
	vec3 tint=mix(tissue_substrate_color(COLOR.rgb),vec3(.048,.041,.044),.27);
	tint*=.86+.27*vascular.pigment;
	tint=mix(tint,tint*vec3(1.13,.95,.84),fascicle*.31);
	tint=mix(tint,tint*vec3(.55,.39,.55),vein*(.24+.21*ligament));
	tint=mix(tint,vec3(.023,.024,.027),liquid*.65);
	ALBEDO=tint*coat.tint*(1.0+(micro.pigment-.5)*.17*microdetail*ligament*(1.0-liquid));
	float wet_rough=mix(.29,.13,coat.pooling);
	float thin_film=max(coat.coverage,hydrated*(1.0-ligament)*.72);
	float substrate=(.48+ligament*.19+fibers.pattern*.045)*roughness_scale;
	ROUGHNESS=clamp(mix(mix(substrate,min(substrate,wet_rough),thin_film),.105+rim*.06,liquid),.09,.87);
	METALLIC=0.0;
	SPECULAR=mix(.25+thin_film*.07+coat.pooling*.06,.36,liquid);
	CLEARCOAT=mix(clamp(coat.coverage*(.24+.68*coat.pooling)+hydrated*(1.0-ligament)*.26,0.0,1.0),.94,liquid);
	CLEARCOAT_ROUGHNESS=mix(max(.085,coat.roughness-(1.0-ligament)*.065),.11,liquid);
	BACKLIGHT=ALBEDO*vec3(1.19,.74,.82)*(.36+.80*(1.0-thick))*translucency;
	// Dense rims and bundles remain legible while thin centers transmit.
	// Holes are geometric openings; alpha never cuts fake holes in a sheet.
	// Clear tensioned centers and wet, vascular menisci. Optical
	// thickness varies continuously; actual openings remain geometry.
	ALPHA=mix(clamp(.085+ligament*.65+vein*(.045+.13*ligament)+fascicle*.08+rim*.28+coat.pooling*.045-translucency*.10,.065,.94),clamp(.055+rim*.68+thick*.20,.075,.88),liquid);
	// The center of a stretched film stays optically smooth; only the
	// thicker vascular ligaments carry bundled fibers and microstructure.
	vec3 slope=mix(vascular.slope*.12+fibers.slope*(.08+.46*ligament)+micro.slope*.15*ligament+film.slope*.07,film.slope*.065,liquid);
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.85;SPECULAR=.24;ALPHA=.82;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ALPHA=.82;CLEARCOAT=0.0;ROUGHNESS=.85;SPECULAR=.12;BACKLIGHT=vec3(0.0);}
}
