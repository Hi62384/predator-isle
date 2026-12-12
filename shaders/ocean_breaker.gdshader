shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_disabled, diffuse_burley, specular_schlick_ggx;
#include "res://shaders/ocean_breaker_motion.gdshaderinc"

uniform vec3 shallow_color : source_color=vec3(.105,.37,.35);
uniform vec3 deep_color : source_color=vec3(.026,.105,.18);
uniform float water_roughness=.14;
uniform sampler2D ocean_detail_map : filter_linear_mipmap_anisotropic,repeat_enable;
uniform bool ocean_detail_enabled=false;
varying vec3 breaker_world;
varying float breaker_alpha;
varying float breaker_foam;
varying float breaker_lip;

void vertex(){
    vec3 anchor=MODEL_MATRIX[3].xyz;
    float t=ocean_time();
    // Adjacent contour sections use coherent world-anchored phases.
    float phase=breaker_phase(t,INSTANCE_CUSTOM.x);
    float taper=smoothstep(0.0,.20,UV.x)*(1.0-smoothstep(.80,1.0,UV.x));
    float local_phase=clamp(phase+(UV.x-.5)*.11,.0,1.0);
    float base=breaker_base(anchor.xz,t);
    vec2 profile=breaker_profile(UV.y,local_phase,INSTANCE_CUSTOM.y);
    // Fold/crest height tapers under the base sea at segment edges;
    // there are no hard vertical seams between neighboring sheets.
    VERTEX=vec3(UV.x-.5,mix(-.65,profile.y+base,taper),profile.x);
    vec2 next=breaker_profile(min(1.0,UV.y+.003),local_phase,INSTANCE_CUSTOM.y);
    vec2 prev=breaker_profile(max(0.0,UV.y-.003),local_phase,INSTANCE_CUSTOM.y);
    vec2 tangent=next-prev;
    vec3 profile_normal=vec3(0.0,tangent.x,-tangent.y*taper);
    NORMAL=dot(profile_normal,profile_normal)>.00000001?normalize(profile_normal):vec3(0.0,1.0,0.0);
    breaker_world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    float fade=breaker_eye_fade(anchor,CAMERA_POSITION_WORLD);
    breaker_alpha=breaker_activity(phase)*taper*fade*smoothstep(.02,.21,UV.y)*
        smoothstep(.04,.20,wave_height)*breaker_packet(anchor.xz,t);
    breaker_lip=smoothstep(.49,.90,UV.y)*breaker_curl(local_phase);
    breaker_foam=breaker_lip*smoothstep(.32,.60,local_phase);
}
void fragment(){
    if(breaker_alpha<.004)discard;
    vec4 detail=vec4(.5,.5,.32,.5);
    if(ocean_detail_enabled)detail=texture(ocean_detail_map,breaker_world.xz*.24+vec2(.027,-.014)*ocean_time());
    vec3 n=normalize(NORMAL+mat3(VIEW_MATRIX)*vec3((detail.r-.5)*.24,0.0,(detail.g-.5)*.24));
    // Both sides of the overturning lip are visible. Use the viewer-facing
    // normal for its thin transmission layer rather than a black back face.
    if(dot(n,VIEW)<0.0)n=-n;
    NORMAL=n;
    float grazing=pow(1.0-clamp(dot(n,VIEW),0.0,1.0),5.0);
    float patches=smoothstep(.25,.78,detail.b);
    float foam=clamp(breaker_foam*mix(.20,1.0,patches)+
        breaker_lip*patches*.22,0.0,1.0);
    vec3 water=mix(deep_color,shallow_color,.68+breaker_lip*.22);
    ALBEDO=mix(water,vec3(.80,.88,.87),foam);
    ROUGHNESS=mix(clamp(water_roughness,.09,.7),.78,foam);
    SPECULAR=mix(.50,.18,foam);
    ALPHA=breaker_alpha*mix(.49+.31*grazing,.96,foam);
}
