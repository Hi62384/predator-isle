#include "res://shaders/ocean_wave_field.gdshaderinc"
#include "res://shaders/ocean_shore_field.gdshaderinc"
#include "res://shaders/ocean_shore_wave.gdshaderinc"

// Overturning surface connected to the displaced ocean, with a submerged
// rear and a collapsing, submerged forward skirt. The spray uses the same
// profile at its emission phase rather than a separate particle shape.
const float BREAKER_PERIOD=6.4516129;
float breaker_phase(float t,float phase_offset){
    return fract(t/BREAKER_PERIOD+phase_offset+.32);
}
float breaker_activity(float phase){
    return smoothstep(.22,.35,phase)*(1.0-smoothstep(.67,.88,phase));
}
float breaker_curl(float phase){
    return smoothstep(.33,.53,phase)*(1.0-smoothstep(.72,.90,phase));
}
float breaker_packet(vec2 anchor,float t){
    float group=ocean_shore_group(anchor,t);
    return smoothstep(.13,.64,group)*mix(.68,1.0,.5+.5*sin(dot(anchor,vec2(.057,-.022))));
}
float breaker_local_phase(vec2 anchor,vec2 along,float offset,float t){
    float phase=offset+.35*(ocean_shore_phase_offset(along)-ocean_shore_phase_offset(anchor));
    vec4 shore=ocean_shore_sample(along);
    if(shore.a>.99&&shore.g<=0.0&&shore.g>-52.0){
        float exact=ocean_shore_phase_offset(along)+.10*max(-shore.g,0.0);
        phase+=fract(exact-phase+.5)-.5;
    }
    return breaker_phase(t,phase);
}
float breaker_taper(float u){
    return smoothstep(0.0,.15,u)*(1.0-smoothstep(.85,1.0,u));
}
vec2 breaker_profile(float v,float phase,float strength,float speed){
    float rise=clamp(wave_height,0.0,1.65)*mix(.73,1.05,strength)*
        smoothstep(.22,.43,phase)*(1.0-smoothstep(.67,.89,phase));
    float curl=breaker_curl(phase);
    float travel=clamp((phase-.511)*speed*BREAKER_PERIOD,-2.6,2.6);
    if(v<=.55){
        float u=v/.55;
        return vec2(travel+mix(-2.8,0.0,u),mix(-.26,rise,sin(u*1.5707963)));
    }
    float u=(v-.55)/.45;
    float angle=u*3.14159265;
    float radius=(rise+.23)*.5;
    // A wider overturning lip and rounded spill face create a real
    // volume silhouette; both end in the submerged skirt.
    vec2 spilling=vec2(travel+u*1.28,mix(rise,-.23,smoothstep(0.0,1.0,u)));
    vec2 rolling=vec2(travel+radius*1.30*sin(angle)+.24*u,rise-radius*(1.0-cos(angle)));
    return mix(spilling,rolling,curl);
}
vec3 breaker_local_vertex(float u,float v,float phase,float strength,float speed,vec2 along,float t){
    float taper=breaker_taper(u);
    float local_strength=clamp(strength*.76+.22*ocean_shore_group(along,t)+.15*sin(dot(along,vec2(.82,.37))-t*.24),0.0,1.0);
    vec2 profile=breaker_profile(v,phase,local_strength,speed);
    float crest=1.0-smoothstep(.07,.34,abs(v-.63));
    float irregular=.115*sin(dot(along,vec2(2.1,-1.9))-t*1.3)+.060*sin(dot(along,vec2(-5.7,3.9))+t*2.7)+.034*sin(dot(along,vec2(10.2,5.3))-t*4.1);
    irregular*=mix(.35,1.0,breaker_curl(phase));
    // Rounded, independently phased lobes disturb the geometry of the
    // aerated lip itself. The rear and submerged skirt remain connected.
    float turbulent=crest*breaker_curl(phase)*breaker_activity(phase);
    float lobe=sin(dot(along,vec2(3.7,4.1))-t*2.2+sin(v*8.0+t*.7));
    float lobes=.055*lobe+.027*sin(dot(along,vec2(-8.9,5.3))+v*12.0-t*3.6);
    irregular+=lobes*turbulent;
    float bend=.18*sin(dot(along,vec2(.63,.49))+.3*sin(t*.72))+.060*lobe*turbulent;
    return vec3(u-.5,mix(-.28,profile.y+irregular*crest*breaker_activity(phase),taper),profile.x+bend*taper);
}
vec4 breaker_surface(vec2 p,float t){
    float amp=clamp(wave_height,0.0,5.0);
    vec4 shore=ocean_shore_sample(p);
    if(!ocean_shore_enabled)return (ocean_swell(p,t)+ocean_deep_swell(p,t,0.0,80.0,amp))*amp;
    float attenuation=ocean_shore_vertex_fade(shore,amp);
    if(attenuation<=.001)return vec4(0.0);
    vec4 swell=ocean_swell(p,t)+ocean_deep_swell(p,t,0.0,shore.r,amp);
    if(shore.r>.03&&shore.r<8.0&&shore.g<0.0&&shore.g>-52.0){
        vec4 sx=ocean_shore_sample(p+vec2(2.0,0.0)),sz=ocean_shore_sample(p+vec2(0.0,2.0));
        if(sx.a>.99&&sz.a>.99&&sx.g<=6.0&&sz.g<=6.0){
            vec2 gradient=(shore.g-vec2(sx.g,sz.g))*.5;
            float blend=ocean_coast_blend(-shore.g,shore.r,gradient);
            if(blend>.001)swell=mix(swell,ocean_coast_wave(p,t,-shore.g,shore.r,gradient),blend*.83);
        }
    }
    return swell*amp*attenuation;
}
float breaker_eye_fade(vec3 anchor,vec3 eye){
    return (1.0-smoothstep(26.0,39.0,length(anchor.xz-eye.xz)))*
        (1.0-smoothstep(10.0,21.0,abs(eye.y-anchor.y)));
}
