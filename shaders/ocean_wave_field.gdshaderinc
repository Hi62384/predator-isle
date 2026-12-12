// Shared, world-anchored gravity wave field for ocean, breakers and spray.
#include "res://shaders/ocean_presentation_time.gdshaderinc"
uniform float wave_height = 1.0;
uniform float wave_speed = 1.0;
uniform float ocean_time_override = -1.0;

float ocean_time(){
    return (ocean_time_override >= 0.0 ? ocean_time_override : ocean_world_time()) * clamp(wave_speed,0.0,5.0);
}

// A broad traveling wave with a slightly steeper crest and flatter trough.
// The derivative includes the slow cross-wave bend. Most energy belongs to
// two long swells, with a weaker crossing sea and three shorter wind waves.
// All phases are in world metres; moving the grid never moves the ocean.
vec3 ocean_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend_frequency){
    vec2 perpendicular=normalize(vec2(-k.y,k.x));
    float bend=dot(p,perpendicular)*bend_frequency+t*.075+phase;
    float arg=dot(p,k)-t*omega+phase+.34*sin(bend);
    float s=sin(arg);
    vec2 derivative=k+perpendicular*(.34*bend_frequency*cos(bend));
    return vec3(amplitude*(s+.19*(s*s-.5)),amplitude*cos(arg)*(1.0+.38*s)*derivative);
}
vec3 ocean_swell(vec2 p,float t){
    return ocean_band(p,t,vec2(.095,.058),.38,1.045,.7,.012)
          +ocean_band(p,t,vec2(.132,.115),.25,1.311,3.5,.019)
          +ocean_band(p,t,vec2(-.172,.242),.16,1.706,2.9,.026)
          +ocean_band(p,t,vec2(.330,.120),.095,1.856,1.2,.031)
          +ocean_band(p,t,vec2(.197,.496),.065,2.287,4.4,.047)
          +ocean_band(p,t,vec2(-.546,.277),.045,2.451,5.6,.058);
}

// The dense grid stops long before the horizon. Preserve the same three
// resolved swell slopes beyond it instead of replacing the ocean with a
// repeating small-ripple normal map. Pixel footprint filters each band
// separately before it can alias; it is independent of camera distance.
vec3 ocean_swell_low(vec2 p,float t,float footprint){
    return ocean_band(p,t,vec2(.095,.058),.38,1.045,.7,.012)*(1.0-smoothstep(.65,2.2,footprint*.112))
          +ocean_band(p,t,vec2(.132,.115),.25,1.311,3.5,.019)*(1.0-smoothstep(.65,2.2,footprint*.175))
          +ocean_band(p,t,vec2(-.172,.242),.16,1.706,2.9,.026)*(1.0-smoothstep(.65,2.2,footprint*.297));
}

