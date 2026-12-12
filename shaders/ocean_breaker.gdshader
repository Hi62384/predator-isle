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

vec4 breaker_surface_detail(vec3 position,vec3 normal,vec3 dx,vec3 dy,out vec3 gradient){
    gradient=vec3(0.0);
    if(!ocean_detail_enabled)return vec4(.5,.5,.32,.5);
    // A rolled lip is no longer a horizontal height field. XZ-only sampling
    // projects one foam texel into an entire vertical column on its face.
    // Smooth triplanar weights retain world-advection on the flat back and
    // introduce height into the projection exactly where the sheet folds.
    vec3 weights=pow(abs(normal),vec3(4.0));
    weights/=max(dot(weights,vec3(1.0)),.00001);
    vec3 p=position*.24+vec3(.027,-.045,-.014)*ocean_time();
    dx*=.24;dy*=.24;
    vec4 result=vec4(0.0);
    if(weights.y>.001){
        vec4 sample_y=textureGrad(ocean_detail_map,p.xz,dx.xz,dy.xz);
        result+=sample_y*weights.y;
        gradient+=vec3(sample_y.r-.5,0.0,sample_y.g-.5)*weights.y;
    }
    if(weights.x>.001){
        vec4 sample_x=textureGrad(ocean_detail_map,p.zy,dx.zy,dy.zy);
        result+=sample_x*weights.x;
        gradient+=vec3(0.0,sample_x.g-.5,sample_x.r-.5)*weights.x;
    }
    if(weights.z>.001){
        vec4 sample_z=textureGrad(ocean_detail_map,p.xy,dx.xy,dy.xy);
        result+=sample_z*weights.z;
        gradient+=vec3(sample_z.r-.5,sample_z.g-.5,0.0)*weights.z;
    }
    // The ripple perturbation remains tangent to the bent sheet instead of
    // pointing in a fixed horizontal direction through a near-vertical face.
    gradient-=normal*dot(gradient,normal);
    return result;
}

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
    vec3 world_normal=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
    vec3 gradient;
    vec4 detail=breaker_surface_detail(breaker_world,world_normal,dFdx(breaker_world),dFdy(breaker_world),gradient);
    float foam_filter=min(.18,fwidth(detail.b));
    if(breaker_alpha<.004)discard;
    vec3 n=normalize(NORMAL-mat3(VIEW_MATRIX)*gradient*.18);
    // Both sides of the overturning lip are visible. Use the viewer-facing
    // normal for its thin transmission layer rather than a black back face.
    if(dot(n,VIEW)<0.0)n=-n;
    NORMAL=n;
    float grazing=pow(1.0-clamp(dot(n,VIEW),0.0,1.0),5.0);
    float patches=smoothstep(.25-foam_filter,.78+foam_filter,detail.b);
    float foam=clamp(breaker_foam*mix(.20,1.0,patches)+
        breaker_lip*patches*.22,0.0,1.0);
    vec3 water=mix(deep_color,shallow_color,.68+breaker_lip*.22);
    ALBEDO=mix(water,vec3(.80,.88,.87),foam);
    ROUGHNESS=mix(clamp(water_roughness,.09,.7),.78,foam);
    SPECULAR=mix(.50,.18,foam);
    ALPHA=breaker_alpha*mix(.49+.31*grazing,.96,foam);
}
