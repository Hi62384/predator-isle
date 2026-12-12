#ifndef PREDATOR_OCEAN_SHORE_PHASE
#define PREDATOR_OCEAN_SHORE_PHASE
// Shared phase and wave packets for all coast and breaker render passes.
float ocean_shore_phase_offset(vec2 p){
    return .90*sin(dot(p,vec2(.043,.031)))+.58*sin(dot(p,vec2(-.028,.047)))+.16*sin(dot(p,vec2(.072,-.052)));
}
vec2 ocean_shore_phase_gradient(vec2 p){
    vec2 a=vec2(.043,.031),b=vec2(-.028,.047),c=vec2(.072,-.052);
    return .90*cos(dot(p,a))*a+.58*cos(dot(p,b))*b+.16*cos(dot(p,c))*c;
}
float ocean_shore_phase(vec2 p,float t){
    return fract(t*.155+ocean_shore_phase_offset(p));
}
float ocean_shore_group(vec2 p,float t){
    return .5+.29*sin(dot(p,vec2(.031,.019))-t*.061)+.21*sin(dot(p,vec2(-.047,.028))+t*.043);
}
// A second incoming family with different speed and wavelength; its
// phase gradient is .58 of the proven primary gradient, keeping oblique
// approaches inside the same 45 degree shoreward bound.
float ocean_secondary_shore_phase(vec2 p,float t,float offshore){
    return 6.2831853*(t*.112+offshore*.071+.58*ocean_shore_phase_offset(p)+.37);
}
#endif
