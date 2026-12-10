// Shared, world-anchored gravity wave field for ocean, breakers and spray.
uniform float wave_height = 1.0;
uniform float wave_speed = 1.0;
uniform float ocean_time_override = -1.0;

float ocean_time(){
    return (ocean_time_override >= 0.0 ? ocean_time_override : TIME) * clamp(wave_speed,0.0,5.0);
}

// A bent traveling wave with a slightly steeper crest and flatter trough.
// The derivative includes the cross-wave phase change (not just the main
// direction). All six waves remain world anchored across grid recentering.
vec3 ocean_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend_frequency){
    vec2 perpendicular=normalize(vec2(-k.y,k.x));
    float bend=dot(p,perpendicular)*bend_frequency+t*.075+phase;
    float arg=dot(p,k)-t*omega+phase+.58*sin(bend);
    float s=sin(arg);
    vec2 derivative=k+perpendicular*(.58*bend_frequency*cos(bend));
    return vec3(amplitude*(s+.19*(s*s-.5)),amplitude*cos(arg)*(1.0+.38*s)*derivative);
}
vec3 ocean_swell(vec2 p,float t){
    return ocean_band(p,t,vec2(.186,.095),.24,1.43,.7,.040)
          +ocean_band(p,t,vec2(-.244,.218),.18,1.80,2.9,.057)
          +ocean_band(p,t,vec2(.070,-.435),.15,2.08,4.4,.081)
          +ocean_band(p,t,vec2(.449,.282),.105,2.28,1.2,.065)
          +ocean_band(p,t,vec2(-.604,-.195),.075,2.50,5.6,.091)
          +ocean_band(p,t,vec2(.058,.148),.17,1.25,3.5,.029);
}

