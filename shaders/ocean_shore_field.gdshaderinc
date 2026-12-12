#ifndef OCEAN_SHORE_FIELD
#define OCEAN_SHORE_FIELD
#include "res://shaders/ocean_presentation_time.gdshaderinc"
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
float ocean_shore_vertex_fade(vec2 p,float amplitude){
    if(!ocean_shore_enabled)return ocean_shore_required?0.0:1.0;
    vec4 shore=ocean_shore_sample(p);
    // Fine geometry is confined to +/-62m, inside this 160m atlas. Missing
    // published cells and an invalidated/teleported field keep a flat sea
    // until there is ground evidence, rather than lifting through dry land.
    // Bound crests and troughs to a fraction of local depth even when an
    // inspector raises wave_height. The six-wave envelope is <1.2 metres.
    float depth_limit=max(shore.r,0.0)*.45/max(amplitude*1.2,.001);
    return min(smoothstep(.08,2.8,shore.r),depth_limit)*shore.a*
        (1.0-smoothstep(.05,.75,shore.g));
}
float ocean_shore_phase_offset(vec2 p){
    return .65*sin(dot(p,vec2(.043,.031)))+.42*sin(dot(p,vec2(-.028,.047)))+.12*sin(dot(p,vec2(.072,-.052)));
}
float ocean_shore_phase(vec2 p,float t){
    return fract(t*.155+ocean_shore_phase_offset(p));
}
float ocean_shore_group(vec2 p,float t){
    return .5+.29*sin(dot(p,vec2(.031,.019))-t*.061)+.21*sin(dot(p,vec2(-.047,.028))+t*.043);
}
float ocean_runup_reach(vec2 p,float t){
    float phase=ocean_shore_phase(p,t);
    float front=phase<.34?smoothstep(0.0,.34,phase):1.0-smoothstep(.34,1.0,phase);
    float group=ocean_shore_group(p,t);
    return front*mix(1.6,4.8,group);
}
// Thin water is rendered on the actual beach surface, so it climbs and
// retreats continuously without exposing the ocean mesh below dry land.
vec3 ocean_beach_swash(vec2 p,float t,vec4 shore,float above_sea){
    float reachable=shore.a*(1.0-smoothstep(5.2,6.0,shore.g))*
        (1.0-smoothstep(.55,.85,max(above_sea,0.0)));
    float reach=ocean_runup_reach(p,t);
    // Connected sea texels all have zero land distance. They retain wet
    // sand, but must not receive a second moving foam layer on the seabed.
    float surface=smoothstep(-.24,-.02,above_sea);
    float land_distance=max(shore.g,0.0);
    float film=(1.0-smoothstep(reach-.12,reach+.36,land_distance))*reachable*surface;
    float front=(1.0-smoothstep(.08,.40,abs(land_distance-reach)))*film;
    // Soft, world-advected patches at two broad scales. There is no positive
    // foam floor: quiet parts of a front remain clear water. Incommensurate
    // directions and slowly bent phases avoid parallel zigzags and cell rims.
    vec2 drift=p+vec2(-.26,.18)*t;
    float broad=sin(dot(drift,vec2(.27,.19))+1.7*sin(dot(drift,vec2(-.11,.16))));
    float patches=sin(dot(drift,vec2(1.19,-.77))+.6*sin(dot(drift,vec2(.42,.23))));
    float filament=sin(dot(drift,vec2(3.7,2.1))+1.9*sin(dot(drift,vec2(-1.4,2.8))));
    float lace=1.0-smoothstep(.10,.42,abs(.55*patches+.45*filament));
    float breakup=smoothstep(.28,.73,.5+.31*broad+.19*patches)*mix(.25,1.0,lace);
    float phase=ocean_shore_phase(p,t);
    float front_life=smoothstep(.025,.12,phase)*(1.0-smoothstep(.35,.76,phase));
    float retreat=smoothstep(.34,.58,phase)*(1.0-smoothstep(.62,.98,phase));
    float foam=clamp((front*front_life*.94+film*(.22*front_life+.28*retreat))*breakup,0.0,.94);
    return vec3(film,foam,max(shore.b,film)*reachable);
}
#endif
