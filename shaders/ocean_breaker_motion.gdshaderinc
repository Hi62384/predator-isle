#include "res://shaders/ocean_wave_field.gdshaderinc"
#include "res://shaders/ocean_shore_phase.gdshaderinc"

// The sheet is a parametric, overturning cross-section, not a height map.
// Its final arc changes horizontal direction after PI/2. A synchronized
// GPU sprite uses this same lip position at its emission phase.
const float BREAKER_PERIOD=6.4516129;
float breaker_phase(float t,float phase_offset){
    // The lip folds before the connected beach film reaches maximum runup
    // at global phase .34, followed by the longer backwash interval.
    return fract(t/BREAKER_PERIOD+phase_offset+.32);
}
float breaker_activity(float phase){
    return smoothstep(.06,.22,phase)*(1.0-smoothstep(.78,.98,phase));
}
float breaker_curl(float phase){
    return smoothstep(.30,.60,phase)*(1.0-smoothstep(.75,.96,phase));
}
float breaker_packet(vec2 anchor,float t){
    float group=ocean_shore_group(anchor,t);
    // Sheltered gaps remain between traveling wave groups. Neighboring
    // sections are coherent, but the whole beach never curls at once.
    return smoothstep(.13,.64,group)*mix(.68,1.0,.5+.5*sin(dot(anchor,vec2(.057,-.022))));
}
vec2 breaker_profile(float v,float phase,float strength){
    float rise=clamp(wave_height,0.0,1.65)*mix(.85,1.38,strength)*
        smoothstep(.08,.43,phase)*(1.0-smoothstep(.72,.99,phase));
    float curl=breaker_curl(phase);
    float travel=mix(-1.4,1.3,phase);
    if(v<=.58){
        float u=v/.58;
        return vec2(travel+mix(-2.6,.16,u),-.48+rise*sin(u*1.5707963));
    }
    float u=(v-.58)/.42;
    float angle=u*mix(1.08,2.53,curl);
    float radius=rise*mix(.12,.56,curl);
    return vec2(travel+.16+radius*sin(angle),-.48+rise-radius*(1.0-cos(angle)));
}
float breaker_base(vec2 anchor,float t){
    return ocean_swell(anchor,t).x*clamp(wave_height,0.0,1.65)*.35;
}
float breaker_eye_fade(vec3 anchor,vec3 eye){
    return (1.0-smoothstep(26.0,39.0,length(anchor.xz-eye.xz)))*
        (1.0-smoothstep(10.0,21.0,abs(eye.y-anchor.y)));
}
