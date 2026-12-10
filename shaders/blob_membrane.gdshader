shader_type spatial;
render_mode cull_back;
#include "res://shaders/blob_surface_circulation.gdshaderinc"
uniform bool tissue_enabled = true;
uniform float translucency = .5;
uniform float detail_quality = 1.0;
varying vec3 tissue_position;
void vertex() {
	tissue_position = VERTEX;
	VERTEX=deform_vertex(VERTEX,CUSTOM1,CUSTOM2,CUSTOM0);
	NORMAL=deform_normal(tissue_position,NORMAL,CUSTOM1,CUSTOM2,CUSTOM0);
}
#include "res://shaders/blob_tissue_fields.gdshaderinc"
void fragment() {
	vec3 p=tissue_position;
	float mottles=detail_quality>.1?noise(p*6.0):.5;
	float wrinkles=pow(.5+.5*sin(p.y*38.0+noise(p*8.0)*6.0),5.0);
	float veins=1.0-smoothstep(.012,.05,abs(noise(p*vec3(16.0,5.0,16.0))-.5));
	ALBEDO=sample_tissue_color(COLOR.rgb,p)*(1.0-veins*.28-wrinkles*.12);
	ROUGHNESS=clamp(.38+wrinkles*.12+mottles*.12,.22,.62);
	CLEARCOAT=tissue_enabled?.27:0.0;
	CLEARCOAT_ROUGHNESS=.19;
	SPECULAR=.45;
	BACKLIGHT=ALBEDO*.24*translucency;
	vec3 dx=dFdx(VERTEX),dy=dFdy(VERTEX);
	vec3 r1=cross(dy,NORMAL),r2=cross(NORMAL,dx);
	float det=dot(dx,r1),relief=wrinkles*.20+veins*.09;
	vec3 n=abs(det)*NORMAL-sign(det)*(dFdx(relief)*r1+dFdy(relief)*r2)*.006;
	if(tissue_enabled&&dot(n,n)>1e-18)NORMAL=normalize(mix(NORMAL,normalize(n),detail_quality));
	if (!tissue_enabled) { ALBEDO=vec3(.36,.32,.26); ROUGHNESS=.86; BACKLIGHT=vec3(0.0); }
}
