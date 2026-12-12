// Shared, world-anchored gravity wave field for ocean, breakers and spray.
#include "res://shaders/ocean_presentation_time.gdshaderinc"
uniform float wave_height = 1.0;
uniform float wave_speed = 1.0;
uniform float ocean_time_override = -1.0;

float ocean_time(){
    return (ocean_time_override >= 0.0 ? ocean_time_override : ocean_world_time()) * clamp(wave_speed,0.0,5.0);
}

// Curved finite-length wave packets with an analytic slope. Incommensurate
// directions, wavelengths and group speeds prevent an island-wide sine comb.
// The amplitude envelope is bounded by 1; the total height stays <1.2m at
// nominal wave height, preserving the published-ground displacement bound.
vec3 ocean_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend_frequency){
    vec2 direction=normalize(k);
    vec2 perpendicular=vec2(-direction.y,direction.x);
    float bend=dot(p,perpendicular)*bend_frequency+t*.072+phase;
    float packet_arg=dot(p,direction)*bend_frequency*.61+dot(p,perpendicular)*bend_frequency*.43-t*.12+phase*1.7;
    float packet=.76+.24*sin(packet_arg);
    float arg=dot(p,k)-t*omega+phase+.96*sin(bend);
    float s=sin(arg);
    float shape=s+.19*(s*s-.5);
    vec2 derivative=k+perpendicular*(.96*bend_frequency*cos(bend));
    vec2 group_derivative=.24*cos(packet_arg)*bend_frequency*(direction*.61+perpendicular*.43);
    return vec3(amplitude*packet*shape,amplitude*(packet*cos(arg)*(1.0+.38*s)*derivative+shape*group_derivative));
}
vec3 ocean_filtered_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend,float footprint){
    float fade=1.0-smoothstep(.65,2.2,footprint*length(k));
    if(fade<=.001)return vec3(0.0);
    return ocean_band(p,t,k,amplitude,omega,phase,bend)*fade;
}
vec3 ocean_swell_low(vec2 p,float t,float footprint){
    // Continue the same resolved spectrum after the mesh becomes a quad.
    // Small bands are individually filtered; no distance-based ripple comb.
    return ocean_filtered_band(p,t,vec2(.071,.063),.25,.964,.7,.022,footprint)
          +ocean_filtered_band(p,t,vec2(.157,.046),.20,1.266,3.5,.031,footprint)
          +ocean_filtered_band(p,t,vec2(-.091,.207),.16,1.491,2.9,.038,footprint)
          +ocean_filtered_band(p,t,vec2(.248,.218),.14,1.800,1.2,.052,footprint)
          +ocean_filtered_band(p,t,vec2(.401,-.153),.10,2.051,4.4,.064,footprint)
          +ocean_filtered_band(p,t,vec2(-.311,.476),.075,2.362,5.6,.079,footprint)
          +ocean_filtered_band(p,t,vec2(.693,.266),.045,2.699,2.1,.094,footprint)
          +ocean_filtered_band(p,t,vec2(-.507,-.707),.030,2.923,4.9,.118,footprint);
}
vec3 ocean_swell(vec2 p,float t){return ocean_swell_low(p,t,0.0);}
