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
varying vec4 tissue_masks;
varying vec4 anatomy_masks;
varying vec2 wet_organs;
varying float tissue_strain;
varying vec3 lens_coordinates;
varying vec4 limb_coordinates;
varying float debug_band;
varying float strain_heat;
vec4 decode_tissue(float category) {
	return vec4(exp(-pow((category-1.0)*2.5,2.0)), exp(-pow((category-3.0)*2.5,2.0)), exp(-pow((category-5.0)*2.5,2.0)), exp(-pow((category-8.0)*2.5,2.0)));
}
vec4 decode_anatomy(float c){return vec4(exp(-pow((c-2.0)*2.5,2.0)),exp(-pow((c-9.0)*2.5,2.0)),exp(-pow((c-4.0)*2.5,2.0)),exp(-pow((c-7.0)*2.5,2.0)));}
vec2 decode_wet_organs(float c){return vec2(exp(-pow((c-11.0)*2.5,2.0)),exp(-pow((c-12.0)*2.5,2.0)));}
void vertex() {
	vec3 rest = VERTEX;
	tissue_position = rest;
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
#include "res://shaders/blob_tissue_fields.gdshaderinc"
void fragment() {
	vec3 p=tissue_position*surface_scale+surface_phase;
	float sac=tissue_masks.x,root=tissue_masks.y,membrane=tissue_masks.z,cavity=tissue_masks.w;
	float porous=anatomy_masks.x,armor=anatomy_masks.y,face=anatomy_masks.z,muscle=anatomy_masks.w;
	float eye=wet_organs.x,mouth=wet_organs.y;
	float lens=step(.999,lens_coordinates.z)*step(.55,eye);
	float blink=0.0;
	float living_time=biology_idle&&!rest_pose?biology_time:0.0;
	float phase=fract(lens_coordinates.z);
	if(lens>.5&&biology_idle&&!rest_pose){
		float interval=3.1+phase*4.2;
		float t=fract(living_time/interval+phase);
		blink=smoothstep(.88,.94,t)*(1.0-smoothstep(.96,1.0,t));
	}
	float lid_cover=lens*smoothstep(.06,.15,blink)*smoothstep(1.03-blink,1.09-blink,lens_coordinates.y);
	eye*=1.0-lid_cover;
	float wet_organ=clamp(eye+mouth,0.0,1.0);
	float grain=detail_quality>.1?noise(p*42.0):.5;
	// Uneven cellular creases and finer pores, rather than a single
	// isotropic grain covering every anatomical region.
	float cells=detail_quality>.55?noise(p*19.0+vec3(grain,grain*.35,-grain)*1.1):.5;
	float creases=detail_quality>.55?pow(clamp(1.0-abs(cells*2.0-1.0),0.0,1.0),12.0):0.0;
	float fine=detail_quality>.55?noise(p*86.0):.5;
	float mottles=noise(p*4.7);
	float warp=detail_quality>.1?noise(p*8.0):.5;
	float fibers=pow(.5+.5*sin(p.y*53.0+warp*6.0+p.x*4.0),6.0);
	float wrinkles=pow(.5+.5*sin(p.y*23.0+warp*9.0+p.z*4.0),8.0);
	float limb_angle=atan(limb_coordinates.w,limb_coordinates.z);
	float joint=exp(-pow((limb_coordinates.y-.50)*5.0,2.0));
	float limb_wrinkles=pow(.5+.5*sin(limb_coordinates.y*76.0+sin(limb_angle*3.0)*1.4),7.0)*(.32+.68*joint);
	float limb_fibers=pow(.5+.5*sin(limb_angle*9.0+limb_coordinates.y*9.0+warp*3.0),5.0);
	wrinkles=mix(wrinkles,limb_wrinkles,limb_coordinates.x*muscle*.9);
	fibers=mix(fibers,limb_fibers,limb_coordinates.x*muscle*.85);
	float vein_noise=detail_quality>.1?noise(p*vec3(13.0,5.0,14.0)):.7;
	float veins=clamp(vein_visibility,0.0,2.0)*(1.0-smoothstep(.015,.055,abs(vein_noise-.5)));
	float pores=smoothstep(.38,.44,grain)*(1.0-smoothstep(.49,.57,grain));
	float contraction=clamp(tissue_strain*4.0,0.0,1.0);
	float mouth_pulse=mouth*(.5+.5*sin(living_time*2.3+p.z*.85));
	float wet_patch=smoothstep(.49,.83,mottles);
	float wetness=clamp(UV.y*(.22+.36*wet_patch)+sac*.45+membrane*.41+mouth*.55+mouth_pulse*.13+eye*.75+cavity*.20,0.0,1.0);
	float style_relief=surface_style==0?grain*.05:surface_style==1?mottles*.17:surface_style==2?pores*.20:surface_style==3?fibers*.17:surface_style==4?wrinkles*.21:grain*.20;
	float relief=(grain*.15+style_relief+wrinkles*(.12+muscle*.33+contraction*.10)+fibers*(root*.31+muscle*.18)+pores*porous*.36+veins*sac*.16+grain*armor*.19);
	float leather_detail=1.0-max(max(sac,membrane),wet_organ);
	relief+=(fine*.065-creases*.23)*leather_detail+fine*sac*.025;
	relief*=mix(1.0,.38,sac)*mix(1.0,.85,face)*mix(1.0,.04,wet_organ);
	ALBEDO=COLOR.rgb;
	if(tissue_enabled){
		float bruise=smoothstep(.44,.80,mottles);
		vec3 pigment=ALBEDO*(.83+mottles*.46+grain*.13);
		pigment=mix(pigment,pigment*vec3(.68,.50,.79),bruise*.48*(1.0-wet_organ));
		float leather=(1.0-max(max(sac,membrane),wet_organ));
		pigment=mix(pigment,vec3(dot(pigment,vec3(.299,.587,.114)))*vec3(.99,.94,1.02),leather*(1.0-bruise)*.38);
		pigment*=1.0-clamp(veins*(sac*.24+membrane*.13)+wrinkles*(muscle*.22+armor*.13)+pores*porous*.22+creases*leather_detail*.20,0.0,.55);
		ALBEDO=mix(pigment,COLOR.rgb*(.82+grain*.18),wet_organ*.8);
		if(lens>.5){
			vec2 gaze=biology_idle&&!rest_pose?vec2(sin(living_time*.73+phase*11.0),sin(living_time*.51+phase*17.0))*.115:vec2(0.0);
			vec2 q=(lens_coordinates.xy*2.0-1.0)-gaze;
			float iris_radius=length(q*vec2(1.0,.84));
			float iris=1.0-smoothstep(.49,.61,iris_radius);
			float pupil=1.0-smoothstep(.21,.29,iris_radius);
			float streak=.5+.5*sin(atan(q.y,q.x)*31.0+iris_radius*36.0);
			vec3 lens_color=mix(vec3(.017,.014,.025),vec3(.064,.046,.085)*(.54+.46*streak),iris);
			lens_color=mix(lens_color,vec3(.004,.003,.008),pupil);
			ALBEDO=mix(lens_color,vec3(.115,.103,.123),lid_cover);
		}
		vec3 dx=dFdx(VERTEX),dy=dFdy(VERTEX);
		vec3 r1=cross(dy,NORMAL),r2=cross(NORMAL,dx);
		float determinant=dot(dx,r1);
		vec3 gradient=microdetail*detail_quality*sign(determinant)*(dFdx(relief)*r1+dFdy(relief)*r2);
		vec3 perturbed=abs(determinant)*NORMAL-gradient*.015;
		if(dot(perturbed,perturbed)>1e-18)NORMAL=normalize(perturbed);
	}
	float regional_roughness=.78+porous*.10+armor*.11+muscle*.04+grain*.06-sac*.24-membrane*.17-cavity*.13-eye*.53-mouth*.39-wetness*.19+wrinkles*.035-contraction*muscle*.035;
	ROUGHNESS=tissue_enabled?clamp(regional_roughness*roughness_scale,.095,.95):.86;
	CLEARCOAT=tissue_enabled?clamp(wetness*.32+eye*.35+mouth*.16,0.0,.72):0.0;
	CLEARCOAT_ROUGHNESS=clamp(.39-wetness*.25+armor*.14,.09,.6);
	SPECULAR=tissue_enabled?clamp(.28+wetness*.28+eye*.22,.2,.8):.24;
	RIM=membrane*.27+sac*.16;
	RIM_TINT=.45;
	BACKLIGHT=tissue_enabled?ALBEDO*(membrane*.20+sac*.12):vec3(0.0);
	AO=clamp(1.0-cavity*.43-porous*pores*.18-mouth*.25,0.35,1.0);
	if(!tissue_enabled){ALBEDO=vec3(.36,.32,.26);ROUGHNESS=.86;SPECULAR=.24;}
	if(debug_strain)ALBEDO=mix(vec3(.1,.6,.3),vec3(.9,.12,.05),clamp(strain_heat*2.0,0.0,1.0));
	if(debug_features)ALBEDO=.25+.65*fract(vec3(UV.x*.37,UV.x*.61,UV.x*.83));
	if(debug_circulation)ALBEDO=mix(vec3(.12,.23,.15),vec3(.85,.48,.12),smoothstep(.45,.55,debug_band));
}
