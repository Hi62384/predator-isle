shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, fog_disabled;

// Godot 4 reverse-Z full-screen pass. Depth is the opaque scene, so a
// downward clear-depth ray must still render clouds in front of sea/sky.
uniform sampler2D cloud_scene_depth : hint_depth_texture, repeat_disable, filter_nearest;
global uniform vec4 predator_sky_weather;
global uniform vec2 predator_sky_drift;
global uniform vec3 predator_sky_sun;
global uniform vec3 predator_sky_moon;
global uniform float predator_sky_quality;
uniform bool sky_cloud_shafts=false;
uniform bool sky_direct_sun=true;
uniform sampler2D cloud_noise : repeat_enable, filter_linear_mipmap, hint_default_black;
#include "res://shaders/predator_atmosphere.gdshaderinc"
#include "res://shaders/predator_daylight_clouds.gdshaderinc"

void vertex(){
    POSITION=vec4(VERTEX.xy,1.0,1.0);
}

void fragment(){
    vec2 xy=SCREEN_UV*2.0-1.0;
    // Reconstruct a perspective or orthographic ray independently of depth.
    vec4 near_view=INV_PROJECTION_MATRIX*vec4(xy,1.0,1.0);
    vec3 near_point=near_view.xyz/near_view.w;
    bool ortho=abs(PROJECTION_MATRIX[3][3]-1.0)<.01;
    vec3 origin=(ortho?(INV_VIEW_MATRIX*vec4(near_point,1.0)).xyz:CAMERA_POSITION_WORLD)*.001;
    vec3 dir=normalize(mat3(INV_VIEW_MATRIX)*(ortho?vec3(0.0,0.0,-1.0):near_point));
    float pixel_cone=max(length(dFdx(dir)),length(dFdy(dir)));
    // Derivatives above are evaluated before divergent control flow.
    float raw=textureLod(cloud_scene_depth,SCREEN_UV,0.0).r;
    float limit=110.0;
    if(raw>.0000001){
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
        float z=raw*2.0-1.0;
#else
        float z=raw;
#endif
        vec4 v=INV_PROJECTION_MATRIX*vec4(xy,z,1.0);
        if(abs(v.w)<.0000001)discard;
        vec3 hit=(INV_VIEW_MATRIX*vec4(v.xyz/v.w,1.0)).xyz*.001;
        limit=min(limit,max(dot(hit-origin,dir),0.0));
    }else if(dir.y>=0.0){
        // Clear upward sky pixels were already integrated by the sky shader.
        discard;
    }
    vec4 weather=predator_sky_weather;
    if(weather.x<=.001||limit<=.001)discard;
    origin.y=max(origin.y,.01);
    vec2 interval=cloud_shell(origin,dir,CLOUD_BASE,mix(3.9,6.15,smoothstep(.65,.98,weather.x)));
    interval.y=min(interval.y,limit);
    vec2 high_interval=cloud_shell(origin,dir,7.2,9.0);
    // Foreground depth clips both optical layers. Cirrus previously used
    // only a midpoint test, letting it render over opaque foreground.
    high_interval.y=min(high_interval.y,limit);
    vec4 high=vec4(0.0),low=vec4(0.0);
    vec3 sun_dir=normalize(predator_sky_sun);
    float day=smoothstep(-.19,.16,sun_dir.y);
    if(high_interval.y>high_interval.x)
        high=cirrus_cloud(origin,dir,weather,sun_dir,day);
    if(interval.y>interval.x){
        vec3 moon_dir=normalize(predator_sky_moon);
        float moon=smoothstep(.02,.3,moon_dir.y)*(.5-.5*dot(sun_dir,moon_dir));
        vec3 light=sun_dir.y>=0.0?sun_dir:moon_dir;
        float jitter=textureLod(cloud_jitter_map,(floor(FRAGCOORD.xy)+.5)/64.0,0.0).r;
        // Bounded full-resolution flight pass: at most the balanced budget.
        // The ray ends at foreground geometry rather than behind it.
        low=raymarch_cloud(origin,dir,interval,weather,light,atmosphere_transmission(2.0,sun_dir.y),
            day,moon,min(predator_sky_quality,1.0),jitter,pixel_cone);
    }
    // Order by the actual entry distance along the view ray. Camera
    // altitude is not an occlusion boundary: a descending ray above the
    // cirrus can meet high cloud before low cloud, while an ascending ray
    // from below the decks meets the low deck first. Mixed order must not
    // cause an abrupt altitude-dependent compositing switch.
    bool low_visible=interval.y>interval.x;
    bool high_visible=high_interval.y>high_interval.x;
    bool high_first=high_visible&&(!low_visible||high_interval.x<interval.x);
    vec4 clouds=high_first?high+low*(1.0-high.a):low+high*(1.0-low.a);
    if(clouds.a<.001)discard;
    vec3 color=diffuse_sky_shoulder(clouds.rgb/max(clouds.a,.001));
    if(OUTPUT_IS_SRGB)color=max(vec3(1.055)*pow(max(color,vec3(0.0)),vec3(.416666667))-.055,vec3(0));
    ALBEDO=color;
    ALPHA=clamp(clouds.a,0.0,1.0);
}
