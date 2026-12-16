#ifndef OCEAN_SHORE_FIELD
#define OCEAN_SHORE_FIELD
#include "res://shaders/ocean_presentation_time.gdshaderinc"
#include "res://shaders/ocean_shore_phase.gdshaderinc"
#include "res://shaders/ocean_foam_structure.gdshaderinc"
// World-aligned, published-terrain-only data. A single 81x81 RGBA float
// texture is shared by water and beach; no screen-space terrain guessing.
uniform sampler2D ocean_shore_map : filter_linear,repeat_disable;
uniform bool ocean_shore_enabled=false;
uniform bool ocean_shore_required=false;
uniform float ocean_shore_speed=1.0;
uniform float ocean_shore_time_override=-1.0;

float ocean_shore_time(){
    return (ocean_shore_time_override>=0.0?ocean_shore_time_override:ocean_world_time())*clamp(ocean_shore_speed,0.0,5.0);
}
// Point classifications are never bilinearly interpolated. In particular,
// the 64 sentinel for blocked basins is not an ordinary shore distance.
bool ocean_shore_grid(vec2 p,out vec2 grid){
    grid=vec2(-10.0);
    if(!ocean_shore_enabled)return false;
    vec4 header=texelFetch(ocean_shore_map,ivec2(0),0);
    if(header.a<.5)return false;
    grid=(p-header.xy)*.5;
    if(any(lessThan(grid,vec2(0.0)))||any(greaterThan(grid,vec2(80.0))))return false;
    return !(grid.x<1.0&&grid.y<1.0);
}
vec4 ocean_shore_texel(ivec2 cell){
    if(all(equal(cell,ivec2(0))))return vec4(80.0,64.0,0.0,0.0);
    return texelFetch(ocean_shore_map,clamp(cell,ivec2(0),ivec2(80)),0);
}
bool ocean_shore_blocked(vec2 p){
    vec2 grid;
    if(!ocean_shore_grid(p,grid))return false;
    vec4 nearest=ocean_shore_texel(ivec2(floor(grid+.5)));
    // Only an isolated SUBMERGED cell needs this extra rejection;
    // actual opaque depth already rejects above-sea ground in coastal water.
    return nearest.a>.99&&nearest.r>.025&&nearest.g>=63.5;
}
float ocean_shore_blocked_weight(ivec2 cell){
    vec4 value=ocean_shore_texel(cell);
    return value.a>.99&&value.r>.025&&value.g>=63.5?1.0:0.0;
}
float ocean_shore_water_coverage(vec2 p){
    vec2 grid;
    if(!ocean_shore_grid(p,grid))return 1.0;
    // Preserve the interior exclusion. In connected water, integrate the
    // neighboring classified cells across the subcell footprint so a
    // partition edge doesn't paint a hard two-metre stair on the water.
    ivec2 c=ivec2(floor(grid));
    if(ocean_shore_blocked_weight(ivec2(floor(grid+.5)))>0.0)return 0.0;
    vec2 f=fract(grid);
    float blocked=mix(mix(ocean_shore_blocked_weight(c),ocean_shore_blocked_weight(c+ivec2(1,0)),f.x),
        mix(ocean_shore_blocked_weight(c+ivec2(0,1)),ocean_shore_blocked_weight(c+ivec2(1,1)),f.x),f.y);
    return 1.0-smoothstep(.05,.5,blocked);
}

vec4 ocean_shore_filtered_texel(ivec2 cell){
    vec4 v=ocean_shore_texel(cell);
    // Limit the influence of an unreachable dry cell on the adjacent
    // connected coast. Keep the exact classification in the point query.
    if(v.g>=63.5)v.g=6.25+clamp(-v.r*1.5,0.0,2.0);
    return v;
}
vec4 ocean_shore_sample(vec2 p){
    vec2 grid;
    if(!ocean_shore_grid(p,grid))return vec4(80.0,64.0,0.0,0.0);
    vec4 value=textureLod(ocean_shore_map,(grid+.5)/81.0,0.0);
    // Resolve sentinel mixtures only in the thin ambiguous band, not at
    // every deep-water fragment. Classification remains a separate query.
    if(value.a>.995&&value.g>0.0&&value.g<63.5&&value.r<3.0){
        ivec2 c=ivec2(floor(grid));
        vec2 w=fract(grid);
        value=mix(mix(ocean_shore_filtered_texel(c),ocean_shore_filtered_texel(c+ivec2(1,0)),w.x),
            mix(ocean_shore_filtered_texel(c+ivec2(0,1)),ocean_shore_filtered_texel(c+ivec2(1,1)),w.x),w.y);
    }
    value.a=smoothstep(.995,1.0,value.a);
    // Feather the camera-local atlas radially over 30 metres rather than
    // introducing a visible square of different wetness or wave shading.
    float distance=length(grid-vec2(40.0));
    value.a*=1.0-smoothstep(24.0,39.5,distance);
    return value;
}
// The terrain fallback and separate film share the same feathered draw
// extent. The wet sand remains underneath, but moving white foam is not
// painted a second time where the transparent film is present.
float ocean_film_overlay_weight(vec2 p){
    if(!ocean_shore_enabled)return 0.0;
    vec4 header=texelFetch(ocean_shore_map,ivec2(0),0);
    if(header.a<.5||header.b<.5)return 0.0;
    float d=length(p-header.xy-vec2(80.0));
    return 1.0-smoothstep(31.0,39.5,d);
}
float ocean_shore_wave_fade(vec2 p){
    vec4 shore=ocean_shore_sample(p);
    return mix(1.0,smoothstep(.08,2.8,shore.r),shore.a);
}
float ocean_shore_vertex_fade(vec4 shore,float amplitude){
    if(!ocean_shore_enabled)return ocean_shore_required?0.0:1.0;
    // Fine geometry is confined to +/-62m, inside this 160m atlas. Missing
    // published cells and an invalidated/teleported field keep a flat sea
    // until there is ground evidence, rather than lifting through dry land.
    // Bound crests and troughs to a fraction of local depth even when an
    // inspector raises wave_height. The shared spectrum/shore-wave envelope is <1.2 metres.
    float depth_limit=max(shore.r,0.0)*.68/max(amplitude*1.2,.001);
    return min(smoothstep(.08,1.65,shore.r),depth_limit)*shore.a*
        (1.0-smoothstep(1.5,6.0,shore.g));
}
float ocean_runup_reach(vec2 p,float t){
    float phase=ocean_shore_phase(p,t);
    float front=phase<.34?smoothstep(0.0,.34,phase):1.0-smoothstep(.34,1.0,phase);
    float group=ocean_shore_group(p,t);
    return front*mix(1.6,4.8,group);
}
// Retained wetness is cheap to query. Only visible moving film needs bubble walls.
vec3 ocean_beach_film(vec2 p,float t,vec4 shore,float above_sea){
    float reachable=shore.a*(1.0-smoothstep(5.0,6.2,shore.g))*
        (1.0-smoothstep(.55,.85,max(above_sea,0.0)));
    float reach=ocean_runup_reach(p,t);
    float scallop=.19*sin(dot(p,vec2(.91,.43))+sin(dot(p,vec2(-.41,.73))))+
        .11*sin(dot(p,vec2(2.13,-1.21)))+.10*sin(dot(p,vec2(.34,-.21))-t*.29);
    reach=max(0.0,reach+scallop*smoothstep(.1,1.0,reach));
    float surface=smoothstep(-.24,-.02,above_sea);
    float distance=max(shore.g,0.0);
    float film=(1.0-smoothstep(reach-.10,reach+.23,distance))*reachable*surface;
    float front=(1.0-smoothstep(.045,.32,abs(distance-reach)))*film;
    return vec3(film,front,max(shore.b,film)*reachable);
}
vec3 ocean_beach_swash(vec2 p,float t,vec4 shore,float above_sea,float footprint){
    vec3 state=ocean_beach_film(p,t,shore,above_sea);
    if(state.x<.002)return vec3(state.x,0.0,state.z);
    float phase=ocean_shore_phase(p,t);
    float advancing=smoothstep(.025,.09,phase)*(1.0-smoothstep(.28,.48,phase));
    float returning=smoothstep(.33,.48,phase)*(1.0-smoothstep(.76,.99,phase));
    vec4 sx=ocean_shore_sample(p+vec2(1.0,0.0));
    vec4 sz=ocean_shore_sample(p+vec2(0.0,1.0));
    vec2 g=vec2(sx.g,sz.g)-shore.g;
    vec2 flow=(sx.a>.99&&sz.a>.99&&length(g)>.05&&length(g)<4.0)?normalize(g):vec2(0.0);
    // Backtrace the water that has run up the beach; the draining lace
    // travels back down the same slope instead of sliding sideways.
    float travel=mix(phase*4.0,(1.0-phase)*2.1,smoothstep(.31,.45,phase));
    vec2 lateral=vec2(flow.y,-flow.x);
    vec2 q=p-flow*travel;
    q+=lateral*.18*sin(dot(q,vec2(1.43,.93))-t*.63);
    // Advect by a bounded local displacement. Never project absolute world
    // coordinates onto a changing flow vector (the old projection sheared
    // hundreds of metres of texture across neighboring shore samples).
    float lace=ocean_foam_web(q*3.2,t,footprint*3.2,.19+.39*advancing);
    float froth=ocean_foam_web(q*5.6,t*.73,footprint*5.6,.82);
    // Advancing bore has a dense rounded white edge; the old film opens
    // into longer broken lace as the same water drains seaward.
    float foam=state.y*advancing*(.36+.64*froth)+state.x*lace*(.47*advancing+.46*returning);
    return vec3(state.x,clamp(foam,0.0,1.0),state.z);
}
#endif
