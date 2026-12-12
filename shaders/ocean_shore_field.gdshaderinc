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
vec4 ocean_shore_sample(vec2 p){
    if(!ocean_shore_enabled)return vec4(80.0,64.0,0.0,0.0);
    // Unfiltered metadata survives copied chunk materials and atlas movement.
    vec4 header=texelFetch(ocean_shore_map,ivec2(0),0);
    if(header.a<.5)return vec4(80.0,64.0,0.0,0.0);
    vec2 grid=(p-header.xy)*.5;
    if(any(lessThan(grid,vec2(0.0)))||any(greaterThan(grid,vec2(80.0))))
        return vec4(80.0,64.0,0.0,0.0);
    if(grid.x<1.0&&grid.y<1.0)return vec4(80.0,64.0,0.0,0.0);
    vec4 value=textureLod(ocean_shore_map,(grid+.5)/81.0,0.0);
    // Missing data never interpolates into an apparently shallow sea floor.
    value.a=smoothstep(.995,1.0,value.a);
    float border=min(min(grid.x,grid.y),min(80.0-grid.x,80.0-grid.y));
    value.a*=smoothstep(0.0,4.0,border);
    return value;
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
    float depth_limit=max(shore.r,0.0)*.45/max(amplitude*1.2,.001);
    return min(smoothstep(.08,2.8,shore.r),depth_limit)*shore.a*
        (1.0-smoothstep(.05,.75,shore.g));
}
float ocean_runup_reach(vec2 p,float t){
    float phase=ocean_shore_phase(p,t);
    float front=phase<.34?smoothstep(0.0,.34,phase):1.0-smoothstep(.34,1.0,phase);
    float group=ocean_shore_group(p,t);
    return front*mix(1.6,4.8,group);
}
// Retained wetness is cheap to query. Only visible moving film needs bubble walls.
vec3 ocean_beach_film(vec2 p,float t,vec4 shore,float above_sea){
    float reachable=shore.a*(1.0-smoothstep(5.2,6.0,shore.g))*
        (1.0-smoothstep(.55,.85,max(above_sea,0.0)));
    float reach=ocean_runup_reach(p,t);
    float scallop=.12*sin(dot(p,vec2(.91,.43))+sin(dot(p,vec2(-.41,.73))))+
        .07*sin(dot(p,vec2(2.13,-1.21)));
    reach=max(0.0,reach+scallop*smoothstep(.1,1.0,reach));
    float surface=smoothstep(-.24,-.02,above_sea);
    float distance=max(shore.g,0.0);
    float film=(1.0-smoothstep(reach-.10,reach+.23,distance))*reachable*surface;
    float front=(1.0-smoothstep(.035,.21,abs(distance-reach)))*film;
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
    vec2 q=p-flow*travel;
    float lace=ocean_foam_web(q,t,footprint,.32+.50*advancing);
    float froth=ocean_foam_web(q*2.1,t*.73,footprint*2.1,.92);
    float foam=state.y*advancing*(.35+.65*froth)+state.x*lace*(.55*advancing+.60*returning);
    return vec3(state.x,clamp(foam,0.0,1.0),state.z);
}
#endif
