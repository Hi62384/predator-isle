shader_type spatial;
render_mode cull_back;
#include "res://shaders/blob_surface_circulation.gdshaderinc"
uniform bool tissue_enabled = true;
uniform float roughness_scale = 1.0;
uniform float vein_visibility = 1.0;
uniform float microdetail = 0.6;
uniform int surface_style = 0;
uniform vec3 surface_phase = vec3(0.0);
uniform float surface_scale = 1.0;
uniform float biology_time = 0.0;
uniform bool biology_idle = true;
uniform float detail_quality = 1.0;
varying vec3 tissue_position;
varying vec3 tissue_rest_normal;
varying vec4 regional_fields;
varying vec4 tissue_masks;
varying vec4 anatomy_masks;
varying vec2 wet_organs;
varying float tissue_strain;
varying vec3 lens_coordinates;
varying vec4 limb_coordinates;
varying float debug_band;
varying float strain_heat;
float tissue_weight(float category,float target){float d=(category-target)*2.5;return exp(-d*d);}
vec4 decode_tissue(float category) {
	return vec4(tissue_weight(category,1.0), tissue_weight(category,3.0), tissue_weight(category,5.0), tissue_weight(category,8.0));
}
vec4 decode_anatomy(float c){return vec4(tissue_weight(c,2.0),tissue_weight(c,9.0),tissue_weight(c,4.0),tissue_weight(c,7.0));}
vec2 decode_wet_organs(float c){return vec2(tissue_weight(c,11.0),tissue_weight(c,12.0));}
void vertex() {
	vec3 rest = VERTEX;
	tissue_position = rest;
	tissue_rest_normal=NORMAL;
	regional_fields=CUSTOM3;
	lens_coordinates=vec3(CUSTOM1.y,CUSTOM1.w,CUSTOM0.w);
	vec2 radial=CUSTOM0.xy/max(length(CUSTOM0.xy),.001);
	limb_coordinates=vec4(CUSTOM2.x>.5&&CUSTOM1.z>=-.5?1.0:0.0,CUSTOM2.y,radial.x,radial.y);
	anatomy_masks=mix(decode_anatomy(UV.x),decode_anatomy(UV2.x),UV2.y);
	tissue_masks = mix(decode_tissue(UV.x), decode_tissue(UV2.x), UV2.y);
	wet_organs=mix(decode_wet_organs(UV.x),decode_wet_organs(UV2.x),UV2.y);
	float chamber=clamp(rest.z/max(body_radii.z,.001)+.5,0.0,2.0);
	tissue_strain=rest_pose?0.0:mix(strain[int(min(floor(chamber),1.0))],strain[int(min(floor(chamber)+1.0,2.0))],fract(chamber));
	debug_band = sin(atan(rest.z / body_radii.z, rest.y / body_radii.y) * 6.0) * 0.5 + 0.5;
	vec3 deformed=deform_vertex(rest,CUSTOM1,CUSTOM2,CUSTOM0);
	NORMAL=deform_normal(rest,NORMAL,CUSTOM1,CUSTOM2,CUSTOM0);
	strain_heat=0.0;
	if(debug_strain){
		float e=.005;
		strain_heat=max(abs(length(base_deform(rest+vec3(e,0,0))-base_deform(rest))/e-1.0),abs(length(base_deform(rest+vec3(0,e,0))-base_deform(rest))/e-1.0));
	}
	VERTEX = deformed;
}
#include "res://shaders/blob_regional_tissue.gdshaderinc"
void fragment() {
	vec3 p=tissue_position*clamp(surface_scale,.65,1.55)+surface_phase*tissue_unit*.38;
	vec3 px=dFdx(p),py=dFdy(p);
	vec3 w=tissue_weights(tissue_rest_normal);
	float sac=tissue_masks.x,root=tissue_masks.y,membrane=tissue_masks.z,cavity=tissue_masks.w;
	float porous=anatomy_masks.x,armor=anatomy_masks.y,face=anatomy_masks.z,muscle=anatomy_masks.w;
	float eye=wet_organs.x,mouth=wet_organs.y;
	float lens=step(.999,lens_coordinates.z)*step(.55,eye);
	float time=biology_idle&&!rest_pose?biology_time:0.0;
	float phase=fract(lens_coordinates.z);
	float blink=0.0;
	if(lens>.5&&biology_idle&&!rest_pose){
		float t=fract(time/(3.1+phase*4.2)+phase);
		blink=smoothstep(.88,.94,t)*(1.0-smoothstep(.96,1.0,t));
	}
	float lid=lens*smoothstep(.06,.15,blink)*smoothstep(1.03-blink,1.09-blink,lens_coordinates.y);
	eye*=1.0-lid;
	float organ=clamp(eye+mouth,0.0,1.0);
	float vascular=clamp(max(regional_fields.x,sac*.85)*vein_visibility,0.0,1.0);
	float boil=regional_fields.y*(1.0-organ)*(1.0-face*.60)*(1.0-cavity*.97);
	float pit=max(regional_fields.z,porous*.85)*(1.0-organ)*(1.0-face*.66)*(1.0-cavity*.98);
	float seam=regional_fields.w;
	float strain_amount=clamp(tissue_strain*4.0,0.0,1.0);
	float f=clamp(muscle*.95+root*.65+seam*.34,0.0,1.0)*(1.0-sac);
	float thin_weight=clamp(max(sac,membrane)*.84+vascular*.23,0.0,1.0);
	TissueSample skin=tissue_sample(p,w,0.0,1.25,px,py);
	TissueSample fiber=skin,thin=skin,pust=skin,pores=skin,hard=skin,interior=skin,scar=skin;
	fiber.pattern=0.0;thin.pattern=0.0;pust.pattern=0.0;pores.pattern=0.0;hard.pattern=0.0;
	// Explicit pre-branch gradients retain correct mip filtering while skipping
	// inactive overlays. Far meshes retain their base material silhouette.
	float rich=smoothstep(.03,.45,detail_quality);
	if(f>.035&&rich>.01)fiber=tissue_sample(p,w,1.0,1.15,px,py);
	if(max(thin_weight,vascular)>.035&&rich>.01)thin=tissue_sample(p,w,2.0,.88,px,py);
	if(boil>.035&&rich>.01)pust=tissue_sample(p,w,3.0,1.05,px,py);
	if(pit>.035&&rich>.01)pores=tissue_sample(p,w,4.0,1.17,px,py);
	if(armor>.035&&rich>.01)hard=tissue_sample(p,w,5.0,1.28,px,py);
	float internal_tissue=clamp(cavity+mouth,0.0,1.0);
	if(internal_tissue>.035&&rich>.01)interior=tissue_sample(p,w,6.0,.93,px,py);
	float scar_weight=clamp(seam*.70+root*.24+skin.pattern*.25,0.0,1.0)*(1.0-max(sac,membrane))*(1.0-internal_tissue);
	if(scar_weight>.055&&rich>.01)scar=tissue_sample(p,w,7.0,.82,px,py);
	f*=rich;boil*=rich;pit*=rich;armor*=rich;
	vec3 slope=mix(skin.slope,fiber.slope,f);
	float pigment=mix(skin.pigment,fiber.pigment,f);
	slope=mix(slope,thin.slope,thin_weight*rich);
	pigment=mix(pigment,thin.pigment,thin_weight*rich);
	slope=mix(slope,hard.slope,armor*.80);
	pigment=mix(pigment,hard.pigment,armor*.80);
	slope=mix(slope,pust.slope,boil*.72);
	pigment=mix(pigment,pust.pigment,boil*.72);
	slope=mix(slope,pores.slope,pit*.88);
	pigment=mix(pigment,pores.pigment,pit*.85);
	slope=mix(slope,interior.slope*.65,internal_tissue*rich);
	pigment=mix(pigment,interior.pigment,internal_tissue*rich);
	slope=mix(slope,scar.slope,scar_weight*rich*.78);
	pigment=mix(pigment,scar.pigment,scar_weight*rich*.65);
	// A second filtered scale only at close range, without screen-space noise.
	if(detail_quality>.55){TissueSample fine_skin=tissue_sample(p,w,0.0,3.1,px,py);float amount=(1.0-max(sac,membrane))*(1.0-organ)*(1.0-internal_tissue)*.24;slope+=fine_skin.slope*amount;pigment=mix(pigment,fine_skin.pigment,amount*.42);}
	float vein=thin.pattern*vascular*(1.0-organ)*(1.0-cavity)*rich;
	float boil_surface=pust.pattern*boil;
	float pit_surface=pores.pattern*pit;
	float bruise=clamp(seam*.40+boil*.26+vein*.55+skin.pattern*.13,0.0,1.0);
	float liquid=clamp(UV.y*.22+thin_weight*.37+boil_surface*.40+cavity*.22+mouth*.55+eye*.84+seam*.20,0.0,1.0);
	liquid*=1.0-internal_tissue*.13;
	liquid=clamp(liquid+mouth*.07*(.5+.5*sin(time*1.7+phase*8.0))+seam*strain_amount*.07,0.0,1.0);
	vec3 qmacro=p/max(tissue_unit,.12);
	float mottling=.5+.27*sin(qmacro.x*5.3+sin(qmacro.z*3.1))*cos(qmacro.y*4.7-qmacro.z*2.3)+.13*sin(qmacro.z*9.1+qmacro.x*3.7+qmacro.y*1.9);
	vec3 color=COLOR.rgb*(.62+pigment*.94)*(.69+mottling*.61);
	float connective=clamp(f*.36+scar_weight*.45+armor*.12,0.0,1.0);
	color=mix(color,color*vec3(1.20,1.14,1.10),connective);
	color=mix(color,vec3(dot(color,vec3(.299,.587,.114)))*vec3(.97,.98,1.04),(1.0-mottling)*.44*(1.0-internal_tissue));
	color=mix(color,color*vec3(.82,.64,.83),bruise*.46);
	color=mix(color,vec3(.190,.133,.185),boil_surface*.40);
	color=mix(color,vec3(.043,.023,.042),vein*.58);
	color*=1.0-clamp(pit_surface*.68+cavity*.49+mouth*.31,0.0,.87);
	ALBEDO=mix(color,COLOR.rgb*.66,organ*.68);
	if(lens>.5){
		vec2 gaze=biology_idle&&!rest_pose?vec2(sin(time*.73+phase*11.0),sin(time*.51+phase*17.0))*.09:vec2(0.0);
		vec2 q=(lens_coordinates.xy*2.0-1.0)-gaze;
		float r=length(q*vec2(1.0,.84));
		float iris=1.0-smoothstep(.49,.62,r),pupil=1.0-smoothstep(.22,.31,r);
		float angle=atan(q.y,q.x);
		float radial_fiber=.5+.5*sin(angle*29.0+sin(angle*9.0)*1.6+r*12.0);
		float cloud=iris*(1.0-pupil)*(.28+.60*radial_fiber);
		vec3 lens_color=mix(vec3(.028,.025,.032),vec3(.095,.076,.086),cloud);
		lens_color=mix(lens_color,vec3(.005,.003,.008),pupil*.91);
		ALBEDO=mix(lens_color,vec3(.071,.053,.074),lid);
	}
	if(tissue_enabled){
		NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail*(1.0-organ*.96));
	}
	float rough=.84+skin.pattern*.10+armor*.13+scar_weight*.12-f*.10-thin_weight*.22-liquid*.19-mouth*.07-eye*.30;
	rough=mix(rough,.54+.12*interior.pigment,internal_tissue*.70);
	// Keep the normal-map highlight wide enough to avoid subpixel sparkle.
	ROUGHNESS=clamp(rough*roughness_scale+length(slope)*.10,.27,.94);
	CLEARCOAT=clamp(liquid*.25+eye*.24+mouth*.10,0.0,.48)*(1.0-cavity*.55)*(1.0-scar_weight*.65);
	CLEARCOAT_ROUGHNESS=clamp(.50-liquid*.18,.30,.58);
	SPECULAR=clamp(.18+liquid*.24+eye*.14-cavity*.11,.12,.60);
	RIM=thin_weight*.15;
	RIM_TINT=.35;
	BACKLIGHT=ALBEDO*thin_weight*.18;
	AO=clamp(1.0-cavity*.53-pit_surface*.39-mouth*.24-seam*.09-scar.pattern*scar_weight*.16,.28,1.0);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO*.72,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT*.72,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.86;SPECULAR=.24;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;}
	if(debug_strain)ALBEDO=mix(vec3(.1,.6,.3),vec3(.9,.12,.05),clamp(strain_heat*2.0,0.0,1.0));
	if(debug_features)ALBEDO=.25+.65*fract(vec3(UV.x*.37,UV.x*.61,UV.x*.83));
	if(debug_circulation)ALBEDO=mix(vec3(.12,.23,.15),vec3(.85,.48,.12),smoothstep(.45,.55,debug_band));
}
