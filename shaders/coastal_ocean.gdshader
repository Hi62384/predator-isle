shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/ocean_surface.gdshaderinc"
#include "res://shaders/cave_ocean_mask.gdshaderinc"

uniform sampler2D coast_depth : hint_depth_texture,repeat_disable,filter_nearest;
uniform float coast_foam_strength = .9;
uniform bool coast_foam_debug = false;

// Return mean vertical depth, actual optical path, and the lateral offset
// of the opaque hit. A background/clear sample is deep ocean, never surf.
// No screen-color copy or extra refraction pass is required.
vec3 ocean_bottom(vec2 screen_uv,mat4 inv_projection,mat4 inv_view,vec3 surface_view,vec3 surface_world){
    float raw_depth=textureLod(coast_depth,screen_uv,0.0).r;
    if(raw_depth<=.0000001)return vec3(80.0,80.0,80.0);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc=vec3(screen_uv,raw_depth)*2.0-1.0;
#else
    vec3 ndc=vec3(screen_uv*2.0-1.0,raw_depth);
#endif
    vec4 ground_view=inv_projection*vec4(ndc,1.0);
    if(abs(ground_view.w)<.0000001)return vec3(80.0,80.0,80.0);
    vec3 bottom_view=ground_view.xyz/ground_view.w;
    // Compare against actual displaced water, preserving legitimate swash
    // over mean sea level while rejecting opaque foreground depth samples.
    if(bottom_view.z>surface_view.z+max(.01,abs(surface_view.z)*.000002))
        return vec3(-81.0,0.0,0.0);
    vec3 bottom_world=(inv_view*vec4(bottom_view,1.0)).xyz;
    return vec3(clamp(surface_world.y-bottom_world.y,-5.0,80.0),
        min(length(bottom_view-surface_view),80.0),
        min(length(bottom_world.xz-surface_world.xz),80.0));
}

// Animated breaker crest and trailing, irregular lacy backwash. Depth
// contours give shoreward propagation; the packed texture varies group
// spacing and thickness without the old crossed-sine checkerboard.
float ocean_surf(vec2 p,float depth,float t,vec4 detail,float footprint,float depth_span){
    float phase=depth*2.02+t*1.68+2.15*(detail.w-.5)
        +.53*sin(dot(p,vec2(.031,.047))+.11*t);
    float crest=smoothstep(.48,.96,cos(phase));
    float trail=smoothstep(-.24,.80,cos(phase-1.0));
    float group=mix(.43,1.0,smoothstep(.16,.82,detail.w));
    float lace=detail.z;
    float breaker=crest*mix(.58,1.0,lace)*group;
    float wash=trail*lace*(.52+.35*group);
    float swash=(1.0-smoothstep(.045,.52,depth))*(.16+.43*lace)*(.6+.4*crest);
    // Suppress thin contour outlines at depth discontinuities and coarse
    // distant geometry instead of drawing bright polygons offshore.
    float stability=1.0-smoothstep(.38,1.75,depth_span);
    float resolution=1.0-smoothstep(1.4,7.0,footprint);
    float shore=1.0-smoothstep(1.6,4.9,depth);
    return clamp((max(breaker*.88,wash*.78)*shore+swash)*stability*resolution*coast_foam_strength,0.0,1.0);
}

void fragment(){
    vec2 p=world_position.xz;
    vec2 dx=dFdx(p),dy=dFdy(p);
    float footprint=max(length(dx),length(dy));
    float t=ocean_time(),distance_to_eye=length(VERTEX);
    vec4 detail=ocean_detail(p,t,dx,dy,distance_to_eye,footprint);
    vec2 slope=ocean_surface_slope(detail,footprint);
    NORMAL=normalize(mat3(VIEW_MATRIX)*vec3(-slope.x,1.0,-slope.y));
    float fresnel=ocean_fresnel(NORMAL,VIEW);
    float coast_detail=1.0-smoothstep(1500.0,3600.0,distance_to_eye);
    vec3 bottom=vec3(80.0,80.0,80.0);
    if(coast_detail>0.0)
        bottom=ocean_bottom(SCREEN_UV,INV_PROJECTION_MATRIX,INV_VIEW_MATRIX,VERTEX,world_position);
    // Calculate derivatives before divergent discard. Clear/depth edges
    // have a large span, naturally suppressing unresolved contour foam.
    float depth_span=max(abs(dFdx(bottom.x)),abs(dFdy(bottom.x)));
    if(dry_cave_ground(world_position)||bottom.x< -80.0)discard;
    float depth=max(0.0,bottom.x);
    float shore_foam=0.0;
    if(coast_detail>0.0 && depth<4.9 && coast_foam_strength>0.0){
        // In grazing views the opaque hit may be many metres beyond the
        // visible surface point. Do not paint that distant beach onto water.
        float locality=1.0-smoothstep(8.0,25.0,bottom.z);
        shore_foam=ocean_surf(p,depth,t,detail,footprint,depth_span)*coast_detail*locality;
    }
    float absorption=1.0-exp(-depth*.24);
    vec3 water_color=mix(shallow_color,deep_color,mix(1.0,absorption,coast_detail));
    water_color=ocean_body_color(water_color,detail,fresnel);
    float foam=clamp(max(shore_foam,ocean_whitecaps(detail,distance_to_eye,footprint)),0.0,1.0);
    // Foam is bright but not emissive; lighting and shadowing still apply.
    ALBEDO=mix(water_color,vec3(.78,.85,.83),foam);
    ROUGHNESS=ocean_surface_roughness(foam,footprint,distance_to_eye);
    SPECULAR=.5*(1.0-.62*foam);
    // Beer-Lambert-style optical-path opacity. A thin sheet is transparent
    // enough to see the wet sand, a grazing or deep ray remains reflective.
    float extinction=1.0-exp(-bottom.y*.27);
    float opacity=mix(1.0,mix(.06,.98,extinction),coast_detail);
    opacity=mix(opacity,1.0,fresnel);
    ALPHA=mix(opacity,1.0,smoothstep(.0,.85,foam));
    if(coast_foam_debug){
        ALBEDO=vec3(0.0);EMISSION=vec3(0.0,0.0,4.0);SPECULAR=0.0;ROUGHNESS=1.0;ALPHA=1.0;
    }
}
