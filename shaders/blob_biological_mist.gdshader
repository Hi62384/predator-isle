shader_type spatial;
render_mode unshaded,blend_mix,depth_draw_never,cull_disabled;
varying float variation;
void vertex(){
	// Billboard in view space. Retain the particle's actual instance scale.
	vec3 center=MODELVIEW_MATRIX[3].xyz;
	float sx=length(MODELVIEW_MATRIX[0].xyz),sy=length(MODELVIEW_MATRIX[1].xyz);
	variation=fract(sin(dot(center,vec3(.57,.81,.19)))*13.7);
	MODELVIEW_MATRIX=mat4(vec4(sx,0,0,0),vec4(0,sy,0,0),vec4(0,0,1,0),vec4(center,1));
}
void fragment(){
	vec2 p=UV*2.0-1.0;
	float r=length(p);
	float feather=1.0-smoothstep(.25,1.0,r);
	float wisps=.5+.5*sin(p.x*8.0+sin(p.y*5.0+variation*4.0)*2.4);
	float cloud=exp(-3.8*dot(p,p))*.68+exp(-8.0*dot(p-vec2(.28,-.23),p-vec2(.28,-.23)))*.32;
	ALBEDO=vec3(.29,.28,.31);
	ALPHA=feather*cloud*(.42+wisps*.58)*.16*COLOR.a;
}
