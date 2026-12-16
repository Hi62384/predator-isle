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
uniform float translucency = .5;
uniform bool debug_regions = false;
uniform bool debug_pose_mask = false;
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
	NORMAL=deform_normal(rest,deformed,NORMAL,CUSTOM1,CUSTOM2,CUSTOM0);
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
	float phase=fract(lens_coordinates.z),blink=0.0;
	if(lens>.5&&biology_idle&&!rest_pose){
		float t=fract(time/(3.1+phase*4.2)+phase);
		blink=smoothstep(.88,.94,t)*(1.0-smoothstep(.96,1.0,t));
	}
	float lid=lens*smoothstep(.06,.15,blink)*smoothstep(1.03-blink,1.09-blink,lens_coordinates.y);
	eye*=1.0-lid;
	// Physical surfaces are dominant; an adjacent field cannot turn an
	// eye, wet bowl or stretched sac into leathery exterior skin.
	float inner=clamp(cavity+mouth,0.0,1.0);
	float organ=clamp(inner+eye,0.0,1.0);
	float outer=1.0-organ;
	float connective=smoothstep(.18,.88,regional_fields.w);
	float boil_island=smoothstep(.42,.88,regional_fields.y)*outer*(1.0-face*.82);
	float sac_w=smoothstep(.12,.82,sac)*outer*(1.0-boil_island*.48);
	float membrane_w=smoothstep(.14,.82,membrane)*outer*(1.0-sac_w);
	float pit_w=smoothstep(.14,.82,max(porous,regional_fields.z*.92))*outer*(1.0-sac_w)*(1.0-membrane_w);
	float boil_w=boil_island*(1.0-pit_w*.96)*(1.0-sac_w*.45);
	float cord_w=smoothstep(.12,.84,max(max(root,muscle*.87),connective*.48))*outer*(1.0-sac_w*.80)*(1.0-pit_w);
	float hard_w=smoothstep(.12,.86,armor)*outer*(1.0-sac_w);
	float scar_w=connective*outer*(1.0-sac_w*.88)*(1.0-pit_w*.82)*(1.0-membrane_w*.78)*.58;
	float skin_w=max(.0,outer-max(max(sac_w,membrane_w),max(max(pit_w,cord_w),max(boil_w,max(hard_w,scar_w)))));
	float sum=max(.001,skin_w+sac_w+membrane_w+pit_w+boil_w+cord_w+hard_w+scar_w+inner+eye);
	skin_w/=sum;sac_w/=sum;membrane_w/=sum;pit_w/=sum;boil_w/=sum;cord_w/=sum;hard_w/=sum;scar_w/=sum;inner/=sum;eye/=sum;
	float rich=smoothstep(.025,.40,detail_quality);
	float structural_folds=clamp(fold_visibility,0.0,1.0);
	float vascular=clamp(max(regional_fields.x,sac*.90)*vein_visibility,0.0,1.0)*outer;
	// At most the locally relevant families are sampled. Different pattern
	// densities, filtered gradients, and per-family seed variants.
	// Structural folds must survive a whole-body view; the existing 3.2x
	// sample below supplies close-range grain without shrinking every fold.
	TissueSample skin=tissue_sample(p,w,0.0,mix(1.15,.52,structural_folds),px,py);
	TissueSample fibers=skin,smooth_sac=skin,boils=skin,pores=skin,hard=skin,mucosa=skin,scar=skin,micro_pores=skin,film=tissue_liquid_field(p,w,px,py,detail_quality),bruise_map=skin;
	fibers.pattern=0.0;smooth_sac.pattern=0.0;boils.pattern=0.0;pores.pattern=0.0;hard.pattern=0.0;mucosa.pattern=0.0;scar.pattern=0.0;micro_pores.pattern=0.0;bruise_map.pattern=0.0;
	if(cord_w>.025&&rich>.01){
		vec3 stretch=vec3(1.15,.72,1.15);
		fibers=tissue_sample(p*stretch,w,1.0,1.32,px*stretch,py*stretch);
	}
	if(max(sac_w+membrane_w,vascular)>.025&&rich>.01)smooth_sac=tissue_sample(p,w,2.0,.70,px,py);
	if(boil_w>.025&&rich>.01)boils=tissue_sample(p,w,3.0,1.0,px,py);
	if(pit_w>.025&&rich>.01){
		pores=tissue_sample(p,w,4.0,.82,px,py);
		micro_pores=tissue_sample(p,w,8.0,1.12,px,py);
	}
	float wet_detail=smoothstep(.16,.45,detail_quality);
	if(outer>.05&&wet_detail>.01){
		bruise_map=tissue_sample(p,w,10.0,.78,px,py);
	}
	if(hard_w>.025&&rich>.01)hard=tissue_sample(p,w,5.0,1.37,px,py);
	if(inner>.025&&rich>.01)mucosa=tissue_sample(p,w,6.0,1.15,px,py);
	if(scar_w>.025&&rich>.01)scar=tissue_sample(p,w,7.0,mix(.79,.42,structural_folds),px,py);
	float pore_core=clamp(max(pores.pattern,micro_pores.pattern*.42),0.0,1.0);
	// A porous territory includes the solid septa between its openings.
	// Preserve vessels on those bridges instead of suppressing them across
	// the whole territory. Actual inner cavity surfaces remain separate.
	float septa_fraction=(1.0-smoothstep(.18,.68,pore_core))*rich*structural_folds;
	float porous_septa=pit_w*septa_fraction;
	float veins=smooth_sac.pattern*clamp(vascular*(1.0+pit_w*2.6),0.0,1.0)*rich*(1.0-smoothstep(.28,.85,pore_core)*pit_w*.90)*(1.0-inner);
	float pore_scale=mix(.50,smoothstep(.27,.75,bruise_map.pigment),wet_detail);
	float large_pits=pores.pattern*pit_w*rich*pore_scale;
	float fine_pits=micro_pores.pattern*pit_w*rich*(1.0-pore_scale*.88)*.45;
	float pustules=boils.pattern*boil_w*rich;
	// A slack sac wrinkles between its taut bulges. This reuses the skin
	// sample instead of reserving every sac pixel for a smooth balloon.
	float slack=sac_w*(.045+.27*(1.0-smoothstep(.25,.67,bruise_map.pigment)))*connective*rich*structural_folds;
	float taut=sac_w*(1.0-slack);
	float skin_ridges=mix(skin.pigment,smoothstep(.23,.72,skin.pigment),structural_folds);
	// The same filtered tissue fields carry pigment and fluid variation.
	// Avoid overlaying periodic stripes that continue through every organ.
	float mottle=mix(smoothstep(.19,.82,skin.pigment),smoothstep(.18,.77,bruise_map.pigment),wet_detail*.76);
	float streak=clamp(fibers.pattern*.64+scar.pattern*.26+film.pattern*.42,0.0,1.0);
	// Material-specific reflectance, normal amplitude and micro-roughness.
	// The authored vertex color still gives collars a continuous shared tint.
	vec3 pigment=tissue_substrate_color(COLOR.rgb);
	vec3 leather=pigment*(.87+.24*skin_ridges)*(.84+.32*mottle);
	// Cloudy pigment sits below a smooth, swollen surface. Restrained tonal
	// variation lets the broad anatomical highlight describe the sac volume.
	vec3 swollen=mix(pigment,vec3(.071,.051,.061),.34)*(.86+.29*smooth_sac.pigment)*(.84+.29*bruise_map.pigment);
	swollen*=mix(1.0,.88+.22*skin_ridges,slack*.32);
	vec3 thin=mix(pigment,vec3(.051,.037,.044),.34)*(.84+.30*smooth_sac.pigment);
	// Bundle relief describes the structure. Pigment beneath it changes
	// slowly, so the fibers do not become painted silver marble streaks.
	vec3 fibrous=mix(pigment,vec3(.071,.058,.061),.38)*(.86+.27*fibers.pigment)*(.91+.15*streak);
	vec3 spongy=mix(pigment,vec3(.042,.037,.041),.44)*(.37+1.01*mix(micro_pores.pigment,pores.pigment,pore_scale))*(1.0-clamp(large_pits*.90+fine_pits*.68,0.0,.93));
	spongy=mix(spongy,leather*(1.0+skin_ridges*.12),septa_fraction*.68);
	vec3 nodule=mix(pigment,vec3(.061,.043,.052),.53)*(.45+1.05*boils.pigment);
	vec3 cartilage=mix(pigment,vec3(.056,.055,.059),.37)*(.59+.70*hard.pigment);
	vec3 scar_color=mix(pigment,vec3(.073,.056,.060),.36)*(.85+.32*scar.pigment);
	vec3 lining=mix(pigment*.56,vec3(.010,.004,.008),.64)*(.54+.80*mucosa.pigment);
	vec3 color=skin_w*leather+sac_w*swollen+membrane_w*thin+pit_w*spongy+boil_w*nodule+cord_w*fibrous+hard_w*cartilage+scar_w*scar_color+inner*lining+eye*vec3(.006,.004,.010);
	// Major vessels show through the tissue. The finer capillaries carry
	// less contrast so they do not resemble black wires painted on top.
	color=mix(color,color*vec3(.55,.40,.57),veins*(.40+.12*(1.0-taut)));
	color=mix(color,vec3(.073,.055,.064),pustules*.47);
	float bruise=bruise_map.pattern*outer*(1.0-pit_w*.55)*wet_detail;
	color=mix(color,color*vec3(.64,.43,.61),bruise*.58);
	// Soft blood, cloudy fluid and pale connective islands share the same
	// filtered anatomical field without stamping additional surface bumps.
	float cloudy=smoothstep(.53,.80,bruise_map.pigment)*(1.0-bruise*.55)*outer*wet_detail;
	float warm_cloud=smoothstep(.41,.70,bruise_map.pigment)*(1.0-smoothstep(.37,.69,skin.pigment))*outer*wet_detail;
	color=mix(color,color*vec3(1.19,1.13,1.05),cloudy*(.22+.17*taut));
	color=mix(color,color*vec3(1.14,.98,.81),warm_cloud*.48);
	color*=1.0-skin.pattern*(skin_w+slack*.55+porous_septa*.70)*.17-scar.pattern*scar_w*.18;
	// A liquid film darkens the underlying material without erasing it.
	float hydration=clamp(UV.y,0.0,1.0);
	float fluid_mask=clamp(film.pattern*(.28+.80*hydration+cord_w*.19+regional_fields.w*.24)+pit_w*smoothstep(.62,.98,hydration)*.30,0.0,1.0)*outer*wet_detail;
	TissueSample micro=micro_tissue_sample(p,w,px,py,2.5,detail_quality);
	TissueSample grain=micro_tissue_sample(p+vec3(.371,.193,.613)*tissue_unit,w,px,py,6.1,detail_quality);
	float micro_amount=clamp(microdetail,0.0,1.0)*(1.0-eye)*mix(.70,1.0,outer)*(1.0-taut*.82)*(1.0-membrane_w*.48);
	float sheltered=clamp((1.0-abs(normalize(tissue_rest_normal).y))*.27+connective*.42+pit_w*.22,0.0,1.0);
	// Authored wet rims are a local anatomical property, independent of the
	// live hydration slider; subtracting that slider made their pools recede
	// when the user increased overall wetness near the upper end of its range.
	float rim_hydration=smoothstep(.72,.98,hydration);
	TissueCoat coat=tissue_coat(film,rim_hydration,sheltered,inner+eye);
	// The dark substrate remains visible through the film. Fine grooves
	// and mottled pigment continue over the shared rest-space surface.
	float fine_pigment=(micro.pigment-.5)*.42+(grain.pigment-.5)*.16;
	color*=coat.tint*clamp(1.0+micro_amount*(fine_pigment-micro.pattern*.14),.76,1.20);
	ALBEDO=color;
	if(lens>.5){
		vec2 gaze=biology_idle&&!rest_pose?vec2(sin(time*.73+phase*11.0),sin(time*.51+phase*17.0))*.09:vec2(0.0);
		vec2 q=(lens_coordinates.xy*2.0-1.0)-gaze;float r=length(q*vec2(1.0,.84));
		float iris=1.0-smoothstep(.49,.62,r),pupil=1.0-smoothstep(.22,.31,r);
		float angle=atan(q.y,q.x);
		float fiber=.5+.5*sin(angle*29.0+sin(angle*9.0)*1.6+r*12.0);
		vec3 lens_color=mix(vec3(.007,.005,.012),vec3(.046,.024,.049),iris*(1.0-pupil)*(.28+.60*fiber));
		ALBEDO=mix(lens_color,vec3(.036,.024,.038),lid);
	}
	vec3 slope=skin.slope*(skin_w*mix(.46,.74,structural_folds)+slack*.53+porous_septa*.73)+smooth_sac.slope*(sac_w*.13+membrane_w*.21)+fibers.slope*cord_w*mix(.55,.80,structural_folds)+mix(micro_pores.slope*.54,pores.slope*1.05,pore_scale)*pit_w*(1.0-septa_fraction*.48)+boils.slope*boil_w*.59+hard.slope*hard_w*.65+scar.slope*scar_w*mix(.48,.78,structural_folds)+mucosa.slope*inner*.42;
	if(detail_quality>.6&&skin_w+cord_w+scar_w>.15){
		TissueSample folds_micro=tissue_sample(p,w,0.0,3.2,px,py);
		slope+=folds_micro.slope*(skin_w+cord_w+scar_w)*.13;
	}
	slope+=micro_amount*(micro.slope*.37+grain.slope*.16);
	// A thick pool rounds only the finest relief; it doesn't flatten the anatomy.
	slope=mix(slope,film.slope*.15,coat.pooling*.43)+smooth_sac.slope*veins*.15;
	if(tissue_enabled)NORMAL=bounded_tissue_normal(normalize(NORMAL),VERTEX,tissue_position,slope,detail_quality*microdetail*(1.0-eye));
	float rim_wet=smoothstep(.62,.98,hydration)*pit_w;
	float wet=clamp(hydration*(.07+.15*streak)+rim_wet*.49+sac_w*.56+membrane_w*.48+cord_w*(.17+.20*root)+pit_w*.11+inner*.88+eye*.96+pustules*.19+fluid_mask*.73,0.0,1.0);
	wet=clamp(wet+mouth*.07*(.5+.5*sin(time*1.7+phase*8.0))+regional_fields.w*clamp(tissue_strain*4.0,0.0,1.0)*.04,0.0,1.0);
	float rough=skin_w*(.68+.16*skin.pattern)+sac_w*(.46+.17*smooth_sac.pigment)+membrane_w*.59+pit_w*(.57+.20*pores.pattern)-rim_wet*.15+boil_w*.49+cord_w*(.57+.17*fibers.pattern-.09*root)+hard_w*.73+scar_w*.77+inner*.38+eye*.24;
	// Base GGX remains wet in Compatibility, while Forward+ also gets
	// the secondary transparent dielectric reflection lobe.
	float soft_organ=clamp(taut+membrane_w*.70+inner+eye,0.0,1.0);
	float hydrated=1.0-pow(1.0-clamp(hydration_level,0.0,1.0),2.65);
	float substrate=(rough+(1.0-soft_organ)*(.025+.035*(1.0-mottle)))*roughness_scale+length(slope)*.035;
	float wet_rough=min(substrate,clamp(.33-.14*coat.pooling-taut*.065-membrane_w*.025+length(micro.slope)*micro_amount*.035+.020*grain.pattern,.105,.39));
	// Taut skin stays smoothly wet. On connective tissue, reflection follows
	// actual rivulets and pools instead of coating the whole draped surface.
	// The clear superficial film remains continuous on loaded flesh,
	// with much thicker pools at the actual mucus channels. No overlapping
	// transparent body shell or additional texture lookup is needed.
	float skin_film=hydrated*(taut*.87+membrane_w*.62+(skin_w+cord_w+scar_w)*.20);
	float surface_film=max(coat.coverage*mix(.66,1.0,max(coat.pooling,soft_organ)),skin_film);
	ROUGHNESS=clamp(mix(substrate,wet_rough,surface_film)-wet*.022,.105,.96);
	METALLIC=0.0;
	CLEARCOAT=clamp(coat.coverage*(.23+.74*coat.pooling)+hydrated*(taut*.63+membrane_w*.22+(skin_w+cord_w+scar_w)*.13)+inner*.14+eye*.30,0.0,1.0);
	CLEARCOAT_ROUGHNESS=max(.075,coat.roughness-taut*.10-inner*.05);
	SPECULAR=clamp(.24+.06*coat.coverage+.09*coat.pooling+taut*.085-pit_w*.035,.18,.46);
	RIM=(sac_w+membrane_w)*.05;RIM_TINT=.28;
	BACKLIGHT=ALBEDO*vec3(1.18,.69,.82)*(sac_w*.50+membrane_w*.72)*translucency;
	AO=clamp(1.0-inner*.70-large_pits*.63-fine_pits*.35-skin.pattern*(skin_w+slack*.55+porous_septa*.70)*.20-scar.pattern*scar_w*.31-regional_fields.w*.075-micro.pattern*micro_amount*.12,.14,1.0);
	if(tissue_enabled){ALBEDO=tissue_output_color(ALBEDO,OUTPUT_IS_SRGB);BACKLIGHT=tissue_output_color(BACKLIGHT,OUTPUT_IS_SRGB);}
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.86;SPECULAR=.24;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;}
	if(debug_regions){
		ALBEDO=skin_w*vec3(.40,.40,.40)+sac_w*vec3(.75,.18,.65)+membrane_w*vec3(.48,.65,.86)+pit_w*vec3(.15,.64,.27)+boil_w*vec3(.85,.47,.18)+cord_w*vec3(.70,.30,.24)+hard_w*vec3(.75,.75,.60)+scar_w*vec3(.40,.60,.66)+inner*vec3(.14,.04,.12)+eye*vec3(.90,.90,.95);
		ROUGHNESS=.85;SPECULAR=.12;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);AO=1.0;
	}
	if(debug_strain)ALBEDO=mix(vec3(.1,.6,.3),vec3(.9,.12,.05),clamp(strain_heat*2.0,0.0,1.0));
	if(debug_features)ALBEDO=.25+.65*fract(vec3(UV.x*.37,UV.x*.61,UV.x*.83));
	if(debug_circulation)ALBEDO=mix(vec3(.12,.23,.15),vec3(.85,.48,.12),smoothstep(.45,.55,debug_band));
	if(debug_pose_mask){ALBEDO=vec3(1.0);EMISSION=vec3(1.0);AO=1.0;ROUGHNESS=1.0;SPECULAR=0.0;CLEARCOAT=0.0;BACKLIGHT=vec3(0.0);}
}
