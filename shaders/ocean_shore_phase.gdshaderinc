#ifndef PREDATOR_OCEAN_SHORE_PHASE
#define PREDATOR_OCEAN_SHORE_PHASE
// Shared phase and wave packets for all coast and breaker render passes.
float ocean_shore_phase_offset(vec2 p){
    return .65*sin(dot(p,vec2(.043,.031)))+.42*sin(dot(p,vec2(-.028,.047)))+.12*sin(dot(p,vec2(.072,-.052)));
}
float ocean_shore_phase(vec2 p,float t){
    return fract(t*.155+ocean_shore_phase_offset(p));
}
float ocean_shore_group(vec2 p,float t){
    return .5+.29*sin(dot(p,vec2(.031,.019))-t*.061)+.21*sin(dot(p,vec2(-.047,.028))+t*.043);
}
#endif
