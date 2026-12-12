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
	vec3 p=tissue_position,px=dFdx(p),py=dFdy(p);
	TissueSample vascular=tissue_sample(p,w,2.0,1.18,px,py);
	vec3 stretch=vec3(1.45,.54,1.45);
	TissueSample film=tissue_sample(p*stretch,w,9.0,1.05,px*stretch,py*stretch);
	float vein=vascular.pattern*(.64+.36*regional_fields.x);
	float rim=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),2.2);
	float thick=clamp(UV.y,0.0,1.0);
	float liquid=1.0-smoothstep(3.3,4.7,UV.x);
	vec3 tint=mix(COLOR.rgb,vec3(.053,.030,.043),.48);
	tint=mix(tint,vec3(.012,.005,.013),vein*.68);
	tint*=.65+.65*vascular.pigment;
	tint=mix(tint,vec3(.075,.070,.080),liquid*(.45+.28*rim));
	ALBEDO=tissue_output_color(tint,OUTPUT_IS_SRGB);
	ROUGHNESS=mix(clamp(.32-film.pattern*.13+thick*.08,.17,.43),.17+rim*.07,liquid);
	SPECULAR=.54;CLEARCOAT=.48+film.pattern*.38;CLEARCOAT_ROUGHNESS=.19;
	BACKLIGHT=ALBEDO*.63*translucency;
	ALPHA=mix(clamp(.19+thick*.29+vein*.30+rim*.20+film.pattern*.13-translucency*.16,.14,.82),.25+rim*.54,liquid);
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,p,vascular.slope*.30+film.slope*.25,detail_quality*.52);
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.85;ALPHA=.82;CLEARCOAT=0.0;}
	if(debug_regions){ALBEDO=vec3(.48,.65,.86);ALPHA=.82;CLEARCOAT=0.0;ROUGHNESS=.85;}
}
