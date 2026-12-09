shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/ocean_surface.gdshaderinc"
#include "res://shaders/cave_ocean_mask.gdshaderinc"

uniform sampler2D coast_depth : hint_depth_texture,repeat_disable,filter_nearest;
uniform float coast_foam_strength = .9;
uniform bool coast_foam_debug = false;

// Depth is the actual opaque scene behind the ocean, not a guessed coast
// biome. Reverse-Z clears to zero in Godot 4.6. Guard clear/invalid depth,
// and reconstruct compatibility NDC correctly.
float ocean_bottom_depth(vec2 screen_uv,mat4 inv_projection,mat4 inv_view,float sea_level,float surface_view_z){
    float raw_depth=textureLod(coast_depth,screen_uv,0.0).r;
    if(raw_depth<=.0000001)return 80.0;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc=vec3(screen_uv,raw_depth)*2.0-1.0;
#else
    vec3 ndc=vec3(screen_uv*2.0-1.0,raw_depth);
#endif
    vec4 ground_view=inv_projection*vec4(ndc,1.0);
    if(abs(ground_view.w)<.0000001)return 80.0;
    vec3 bottom_view=ground_view.xyz/ground_view.w;
    // A copied depth sample can land on an opaque foreground surface at
    // shoreline edges. Reject it rather than classifying it as zero-depth
    // foam. Compare with the displaced surface, not the mean sea level, so
    // legitimate crests still wash over the beach. Hardware depth testing
    // remains enabled; this also guards depth-based shading at intersections.
    if(bottom_view.z>surface_view_z+max(.01,abs(surface_view_z)*.000002))return -1.0;
    vec3 ground_world=(inv_view*vec4(bottom_view,1.0)).xyz;
    return clamp(sea_level-ground_world.y,0.0,80.0);
}

// Waves travel toward shallower isobaths, independent of coastline orientation.
// Groups of breakers arrive, spread into a lacy wash, and recede. No depth
// derivatives: they made the previous coastal masks unstable at distance.
float ocean_surf(vec2 p,float depth,float time,float footprint){
    float phase=depth*1.9+time*1.55
               +.68*sin(dot(p,vec2(.036,.058))+.11*time)
               +.36*sin(dot(p,vec2(-.105,.081)));
    float group=.72+.28*sin(dot(p,vec2(.012,-.017))-time*.31);
    float crest=smoothstep(.43,.92,cos(phase));
    float trailing=smoothstep(-.22,.65,cos(phase-.9));
    float lace=smoothstep(-.6,.9,sin(dot(p,vec2(1.16,.74))+time*.7)
                +.55*sin(dot(p,vec2(-.68,1.52))-time*.37));
    float fine=mix(lace,.55,smoothstep(.35,1.3,footprint));
    float swash=(crest*.79+trailing*.21)*group*mix(.50,1.0,fine);
    float contact=.20*(1.0-smoothstep(.04,.55,depth))*(.45+.55*crest);
    return clamp((swash*(1.0-smoothstep(2.0,7.0,depth))+contact)*coast_foam_strength,0.0,1.0);
}

void fragment(){
    vec2 p=world_position.xz;
    float footprint=ocean_footprint(p);
    if(dry_cave_ground(world_position))discard;
    float time=ocean_time(),distance_to_eye=length(VERTEX);
    vec3 swell=ocean_fragment_swell(p,time,distance_to_eye,footprint);
    vec2 slope=ocean_surface_slope(p,time,swell,distance_to_eye,footprint);
    NORMAL=normalize(mat3(VIEW_MATRIX)*vec3(-slope.x,1.0,-slope.y));
    float fresnel=ocean_fresnel(NORMAL,VIEW);
    float coast_detail=1.0-smoothstep(2200.0,4800.0,distance_to_eye);
    float depth=80.0,shore_foam=0.0;
    if(coast_detail>0.0){
        depth=ocean_bottom_depth(SCREEN_UV,INV_PROJECTION_MATRIX,INV_VIEW_MATRIX,world_position.y,VERTEX.z);
        if(depth<0.0)discard;
        if(depth<7.0 && coast_foam_strength>0.0){
            shore_foam=ocean_surf(p,depth,time,footprint)*coast_detail;
        }
    }
    // Absorption shifts from clear turquoise shallows to blue open ocean.
    // The shallow pass blends the already rendered seabed; no screen-color
    // texture or expensive refraction/reflection pass is introduced.
    float absorption=mix(1.0-exp(-depth*.19),1.0,1.0-coast_detail);
    vec3 water_color=mix(shallow_color,deep_color,absorption);
    water_color=mix(water_color,shallow_color,.06+.06*fresnel);
    float whitecaps=ocean_whitecaps(p,swell,time,distance_to_eye,footprint);
    float foam=clamp(max(shore_foam,whitecaps),0.0,1.0);
    ALBEDO=mix(water_color,vec3(.82,.91,.88),foam);
    ROUGHNESS=mix(clamp(water_roughness,.07,.85),.73,foam);
    SPECULAR=.5*(1.0-.5*foam);
    float opacity=mix(.57,1.0,smoothstep(.12,6.0,depth)*coast_detail+1.0-coast_detail);
    opacity=mix(opacity,1.0,fresnel);
    ALPHA=mix(opacity,1.0,foam);
    if(coast_foam_debug){
        ALBEDO=vec3(0.0);EMISSION=vec3(0.0,0.0,4.0);SPECULAR=0.0;ROUGHNESS=1.0;ALPHA=1.0;
    }
}
