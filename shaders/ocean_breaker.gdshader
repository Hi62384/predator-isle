shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, diffuse_burley, specular_schlick_ggx;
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
    vec3 p=position*.65+vec3(.027,-.045,-.014)*ocean_time();
    dx*=.65;dy*=.65;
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
    vec2 along=(MODEL_MATRIX*vec4(UV.x-.5,0.0,0.0,1.0)).xz;
    float phase=breaker_local_phase(anchor.xz,along,INSTANCE_CUSTOM.x,t);
    float strength=INSTANCE_CUSTOM.y,speed=mix(1.0,2.4,INSTANCE_CUSTOM.z);
    float taper=breaker_taper(UV.x);
    vec3 local=breaker_local_vertex(UV.x,UV.y,phase,strength,speed,along,t);
    vec3 point=(MODEL_MATRIX*vec4(local,1.0)).xyz;
    vec4 base=breaker_surface(point.xz,t);
    // The ends disappear below the same surface rendered by the main
    // ocean. Finite differences follow the rolling curve AND along-crest
    // variation, including the smoothly tapered strip boundaries.
    vec3 du=breaker_local_vertex(min(1.0,UV.x+.004),UV.y,phase,strength,speed,along+MODEL_MATRIX[0].xz*.004,t)-
        breaker_local_vertex(max(0.0,UV.x-.004),UV.y,phase,strength,speed,along-MODEL_MATRIX[0].xz*.004,t);
    vec3 dv=breaker_local_vertex(UV.x,min(1.0,UV.y+.003),phase,strength,speed,along,t)-
        breaker_local_vertex(UV.x,max(0.0,UV.y-.003),phase,strength,speed,along,t);
    du.y+=dot(base.yz,(MODEL_MATRIX*vec4(du,0.0)).xz);
    dv.y+=dot(base.yz,(MODEL_MATRIX*vec4(dv,0.0)).xz);
    vec3 normal=cross(dv,du);
    NORMAL=dot(normal,normal)>.0000000001?normalize(normal):vec3(0.0,1.0,0.0);
    VERTEX=local+vec3(0.0,base.x,0.0);
    breaker_world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    vec4 shore=ocean_shore_sample(point.xz);
    float admissible=ocean_shore_enabled?shore.a*(1.0-smoothstep(.0,.18,shore.g))*smoothstep(.03,.30,shore.r):1.0;
    float packet=breaker_packet(along,t);
    breaker_alpha=breaker_activity(phase)*taper*breaker_eye_fade(anchor,CAMERA_POSITION_WORLD)*
        smoothstep(.015,.18,local.y)*smoothstep(.04,.20,wave_height)*smoothstep(.05,.60,packet)*admissible;
    breaker_lip=(1.0-smoothstep(.075,.30,abs(UV.y-.64)))*breaker_curl(phase);
    float aeration=smoothstep(.34,.50,phase)*(1.0-smoothstep(.72,.90,phase));
    float spill=smoothstep(.47,.60,UV.y)*(1.0-smoothstep(.84,.99,UV.y));
    breaker_foam=clamp(breaker_lip*smoothstep(.31,.48,phase)+spill*aeration*.80,0.0,1.0);
}
void fragment(){
    vec3 dx=dFdx(breaker_world),dy=dFdy(breaker_world);
    float footprint=max(length(dx),length(dy));
    vec3 world_normal=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
    vec3 gradient;
    vec4 detail=breaker_surface_detail(breaker_world,world_normal,dx,dy,gradient);
    if(breaker_alpha<.004)discard;
    vec3 n=normalize(NORMAL-mat3(VIEW_MATRIX)*gradient*mix(.36,.76,breaker_foam));
    if(dot(n,VIEW)<0.0)n=-n;
    NORMAL=n;
    float grazing=pow(1.0-clamp(dot(n,VIEW),0.0,1.0),5.0);
    // No horizontal Voronoi field on the folded lip. It was producing
    // bright vertical cell streaks through the transparent wave face.
    // Use the sheet's triplanar fine structure only INSIDE aerated water.
    float grain=mix(.72,1.0,smoothstep(.22,.77,detail.b));
    float froth=mix(.94,grain,1.0-smoothstep(.06,.34,footprint));
    float foam=clamp(breaker_foam*froth+breaker_lip*.22,0.0,1.0);
    vec3 water=mix(deep_color,shallow_color,.48+breaker_lip*.30);
    ALBEDO=mix(water,vec3(.89,.93,.92),foam);
    ROUGHNESS=mix(clamp(water_roughness,.09,.7),.76,foam);
    SPECULAR=mix(.50,.16,foam);
    // The lip approaches opaque white water without turning the clear
    // back into a solid turquoise panel.
    ALPHA=breaker_alpha*mix(.30+.56*grazing,1.0,smoothstep(.07,.78,foam));
}
