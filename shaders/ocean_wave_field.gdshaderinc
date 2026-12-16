// Shared, world-anchored gravity wave field for ocean, breakers and spray.
#include "res://shaders/ocean_presentation_time.gdshaderinc"
uniform float wave_height = 1.0;
uniform float wave_speed = 1.0;
uniform float ocean_time_override = -1.0;
uniform bool ocean_spectrum_enabled=false;
uniform sampler2D ocean_spectral_swell : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_wind : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_chop : repeat_enable, filter_linear_mipmap_anisotropic;
// Two complete, linearly filtered FFT snapshots shared across all water draws.
uniform bool ocean_spectrum_dynamic=false;
uniform float ocean_spectrum_mix=0.0;
uniform sampler2D ocean_spectral_next_swell : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_next_wind : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_next_chop : repeat_enable, filter_linear_mipmap_anisotropic;
// Optional displacement channels emitted by the third actual Fourier IFFT.
// Static imported spectra never read these textures.
uniform bool ocean_orbit_enabled=false;
uniform sampler2D ocean_spectral_orbit_swell : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_orbit_wind : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_orbit_chop : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_orbit_next_swell : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_orbit_next_wind : repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D ocean_spectral_orbit_next_chop : repeat_enable, filter_linear_mipmap_anisotropic;

float ocean_time(){
    return (ocean_time_override >= 0.0 ? ocean_time_override : ocean_world_time()) * clamp(wave_speed,0.0,5.0);
}

// Curved finite-length wave packets with an analytic slope. Incommensurate
// directions, wavelengths and group speeds prevent an island-wide sine comb.
// The amplitude envelope is bounded by 1; the total height stays <1.2m at
// nominal wave height, preserving the published-ground displacement bound.
vec4 ocean_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend_frequency){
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
    // Negative Laplacian of the actual surface: a compression/crest
    // measure, not a second arbitrary foam texture or height threshold.
    float c=cos(arg),first=c*(1.0+.38*s),second=-s*(1.0+.38*s)+.38*c*c;
    vec2 packet_k=bend_frequency*(direction*.61+perpendicular*.43);
    float packet_lap=-.24*sin(packet_arg)*dot(packet_k,packet_k);
    float phase_lap=-.96*bend_frequency*bend_frequency*sin(bend);
    float compression=-amplitude*(packet_lap*shape+2.0*dot(group_derivative,derivative)*first+
        packet*(second*dot(derivative,derivative)+first*phase_lap));
    return vec4(amplitude*packet*shape,amplitude*(packet*first*derivative+shape*group_derivative),compression);
}
vec4 ocean_filtered_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend,float footprint){
    float fade=1.0-smoothstep(.65,2.2,footprint*length(k));
    if(fade<=.001)return vec4(0.0);
    return ocean_band(p,t,k,amplitude,omega,phase,bend)*fade;
}
vec4 ocean_swell_legacy(vec2 p,float t,float footprint){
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
// Baked directional spectra are sampled at three independent spatial scales.
// Unlike a sum of a few fixed sinusoids, each tile contains 56-80 modes.
// Two noncommensurate world-space warps break the repeated tile boundaries.
// Band displacement and exact slopes share coordinates and mip level.
vec4 ocean_spectral_band(sampler2D map,vec2 p,float t,float footprint,float period,
    float height_range,float slope_range,float angle,float velocity,vec2 phase,float foam_weight){
    float cs=cos(angle),sn=sin(angle);
    mat2 rotation=mat2(vec2(cs,sn),vec2(-sn,cs));
    vec2 q=rotation*p;
    vec2 k0=vec2(.0079,.0113),k1=vec2(-.0127,.0061);
    float a=dot(q,k0)+t*.014+phase.x*6.2831853;
    float b=dot(q,k1)-t*.011+phase.y*6.2831853;
    float warp_size=period*.035;
    vec2 warp=warp_size*vec2(sin(a),sin(b));
    vec2 uv=(q+warp-vec2(velocity*t,0.0))/period+phase;
    // Conservative footprint filtering of the height/slope and positive
    // crest coverage. Mip filtering does not cancel the latter to zero.
    float mip=clamp(log2(max(footprint*512.0/period,1.0)),0.0,9.0);
    vec4 encoded=textureLod(map,uv,mip);
    vec2 slope=(encoded.gb*2.0-1.0)*slope_range;
    vec2 grad=slope+warp_size*(slope.x*cos(a)*k0+slope.y*cos(b)*k1);
    float h=(encoded.r*2.0-1.0)*height_range;
    // A second independently advected, rotated and incommensurate field
    // breaks frozen directional repetition. Differentiate its smooth blend
    // too, so the apparent normal stays consistent with the actual height.
    if(period>100.0){
        const mat2 turn=mat2(vec2(.438,.899),vec2(-.899,.438));
        vec2 q2=turn*q*1.173;
        vec4 other=textureLod(map,(q2-vec2(velocity*.73*t,velocity*.19*t))/period+phase+vec2(.37,.19),min(9.0,mip+.24));
        float h2=(other.r*2.0-1.0)*height_range;
        vec2 g2=transpose(turn)*((other.gb*2.0-1.0)*slope_range)*1.173;
        vec2 k=vec2(.0147,-.0119);
        float arg=dot(q,k)-t*.037+phase.x*6.2831853;
        float mix_weight=.43+.16*sin(arg);
        grad=mix(grad,g2,mix_weight)+(h2-h)*.16*cos(arg)*k;
        h=mix(h,h2,mix_weight);
        encoded.a=mix(encoded.a,other.a,mix_weight);
    }
    return vec4(h,transpose(rotation)*grad,encoded.a*foam_weight);
}
// FFT fields evolve their own Fourier phases; do not scroll the texture
// by a second arbitrary wave velocity. A gentle fixed coordinate warp
// breaks the cross-cascade periodicity, and its derivative follows the slope.
vec4 ocean_evolving_band(sampler2D map,sampler2D next_map,vec2 p,float footprint,float period,
    float height_range,float slope_range,float angle,vec2 phase,float foam_weight){
    float cs=cos(angle),sn=sin(angle);
    mat2 rotation=mat2(vec2(cs,sn),vec2(-sn,cs));
    vec2 q=rotation*p;
    vec2 k0=vec2(.0079,.0113),k1=vec2(-.0127,.0061);
    float a=dot(q,k0)+phase.x*6.2831853,b=dot(q,k1)+phase.y*6.2831853;
    float warp_size=period*.022;
    float n=float(textureSize(map,0).x);
    vec2 uv=(q+warp_size*vec2(sin(a),sin(b)))/period+phase+vec2(.5/n);
    float mip=clamp(log2(max(footprint*n/period,1.0)),0.0,log2(n));
    vec4 encoded=mix(textureLod(map,uv,mip),textureLod(next_map,uv,mip),clamp(ocean_spectrum_mix,0.0,1.0));
    vec2 slope=(encoded.gb*2.0-1.0)*slope_range;
    vec2 grad=slope+warp_size*(slope.x*cos(a)*k0+slope.y*cos(b)*k1);
    return vec4((encoded.r*2.0-1.0)*height_range,transpose(rotation)*grad,encoded.a*foam_weight);
}
// Same rotation, world anchor and Fourier snapshots as ocean_evolving_band.
// These RG channels encode *physical horizontal particle displacement*, not
// panning bump noise. Fragment shading samples the original material XZ.
vec2 ocean_orbital_band(sampler2D map,sampler2D next_map,vec2 p,float footprint,float period,
    float height_range,float angle,vec2 phase){
    float cs=cos(angle),sn=sin(angle);
    mat2 rotation=mat2(vec2(cs,sn),vec2(-sn,cs));
    vec2 q=rotation*p;
    vec2 k0=vec2(.0079,.0113),k1=vec2(-.0127,.0061);
    float a=dot(q,k0)+phase.x*6.2831853,b=dot(q,k1)+phase.y*6.2831853;
    float n=float(textureSize(map,0).x);
    vec2 uv=(q+period*.022*vec2(sin(a),sin(b)))/period+phase+vec2(.5/n);
    float mip=clamp(log2(max(footprint*n/period,1.0)),0.0,log2(n));
    float mix_amount=clamp(ocean_spectrum_mix,0.0,1.0);
    vec2 encoded=mix(textureLod(map,uv,mip).rg,textureLod(next_map,uv,mip).rg,mix_amount);
    return transpose(rotation)*((encoded*2.0-1.0)*height_range);
}
vec2 ocean_spectral_orbit(vec2 p,float footprint){
    if(!ocean_spectrum_dynamic||!ocean_orbit_enabled)return vec2(0.0);
    vec2 displacement=ocean_orbital_band(ocean_spectral_orbit_swell,ocean_spectral_orbit_next_swell,
        p,footprint,307.0,.6264,-.51,vec2(.13,.47));
    displacement+=ocean_orbital_band(ocean_spectral_orbit_wind,ocean_spectral_orbit_next_wind,
        p,footprint,137.0,.3596,.28,vec2(.71,.21));
    displacement+=ocean_orbital_band(ocean_spectral_orbit_chop,ocean_spectral_orbit_next_chop,
        p,footprint,53.0,.2088,1.09,vec2(.37,.83));
    return displacement*.91;
}
vec4 ocean_swell_low(vec2 p,float t,float footprint){
    if(!ocean_spectrum_enabled)return ocean_swell_legacy(p,t,footprint);
    if(ocean_spectrum_dynamic){
        vec4 evolving=ocean_evolving_band(ocean_spectral_swell,ocean_spectral_next_swell,p,footprint,307.0,.6264,.44,-.51,vec2(.13,.47),.56);
        evolving+=ocean_evolving_band(ocean_spectral_wind,ocean_spectral_next_wind,p,footprint,137.0,.3596,.65,.28,vec2(.71,.21),.31);
        evolving+=ocean_evolving_band(ocean_spectral_chop,ocean_spectral_next_chop,p,footprint,53.0,.2088,.96,1.09,vec2(.37,.83),0.0);
        return vec4(evolving.xyz*.91,evolving.w*.92);
    }
    vec4 swell=ocean_spectral_band(ocean_spectral_swell,p,t,footprint,307.0,.6264,.44,-.51,6.9,vec2(.13,.47),.56);
    swell+=ocean_spectral_band(ocean_spectral_wind,p,t,footprint,137.0,.3596,.65,.28,3.5,vec2(.71,.21),.31);
    swell+=ocean_spectral_band(ocean_spectral_chop,p,t,footprint,53.0,.2088,.96,1.09,1.85,vec2(.37,.83),0.0);
    // Independent dispersive gravity packets deform the advected spectrum
    // instead of transporting an entirely frozen wave pattern. Reserve
    // amplitude from the baked bands so the existing ground bound holds.
    vec4 evolving=ocean_filtered_band(p,t,vec2(.42,.17),.084,2.109,1.73,.051,footprint)
        +ocean_filtered_band(p,t,vec2(-.29,.64),.055,2.624,4.19,.078,footprint);
    return vec4(swell.xyz*.86+evolving.xyz,swell.w*.92);
}
vec4 ocean_swell(vec2 p,float t){return ocean_swell_low(p,t,0.0);}

// A second, non-repeating dispersive spectrum carries the long gravity
// waves rather than boosting high-frequency normal-map slopes. The four
// packets have a total maximum displacement below 1.4m before depth gating.
vec4 ocean_deep_swell(vec2 p,float t,float footprint,float depth,float amplitude){
    if(!ocean_spectrum_enabled)return vec4(0.0);
    // Reserve the existing 1.2m coastal envelope plus the near wavelets.
    // The additional troughs and crests never exceed the local depth budget.
    float gain=smoothstep(5.0,12.0,depth)*
        clamp((max(depth,0.0)*.68/max(amplitude,.001)-1.26)/1.4,0.0,1.0);
    if(gain<=.001)return vec4(0.0);
    if(ocean_spectrum_dynamic){
        // Deep-water energy is carried by the actual long-wave cascade,
        // not four unrelated large sinusoids added on top of the spectrum.
        vec4 broad=ocean_evolving_band(ocean_spectral_swell,ocean_spectral_next_swell,p,footprint,307.0,.6264,.44,-.51,vec2(.13,.47),0.0);
        return vec4(broad.xyz*gain*1.20,0.0);
    }
    vec4 broad=ocean_filtered_band(p,t,vec2(.118,.057),.48,1.134,2.61,.013,footprint)
        +ocean_filtered_band(p,t,vec2(.196,-.074),.31,1.434,4.18,.022,footprint)
        +ocean_filtered_band(p,t,vec2(-.088,.258),.25,1.635,.73,.029,footprint)
        +ocean_filtered_band(p,t,vec2(.341,.125),.20,1.888,5.49,.038,footprint);
    // Long unbroken swells contribute geometry and slope, not white patches.
    return vec4(broad.xyz*gain,0.0);
}

// Smaller gravity/capillary-transition wavelets are physically displaced
// only where the quarter-metre mesh resolves them. At other distances they
// contribute filtered analytical normals, not a checkerboard mesh pattern.
vec4 ocean_chop(vec2 p,float t,float footprint){
    return ocean_filtered_band(p,t,vec2(1.58,.69),.018,4.11,2.4,.19,footprint)
         + ocean_filtered_band(p,t,vec2(-1.15,2.08),.019,4.82,5.3,.21,footprint)
         + ocean_filtered_band(p,t,vec2(3.09,-.87),.013,5.61,.4,.29,footprint);
}
// Sub-metre gravity/capillary ripples. Each slope is the derivative of
// a traveling wave with the gravity-capillary dispersion relation.
// Footprint filtering removes a wave before its crests alias into dots.
vec2 ocean_capillary_term(vec2 p,float t,vec2 k,float steepness,float phase,float footprint){
    float magnitude=length(k);
    float fade=1.0-smoothstep(.55,2.1,footprint*magnitude);
    if(fade<.001)return vec2(0.0);
    float omega=sqrt(9.81*magnitude+.000074*magnitude*magnitude*magnitude);
    return k/magnitude*(steepness*cos(dot(p,k)-omega*t+phase)*fade);
}
vec2 ocean_capillary_slope(vec2 p,float t,float footprint){
    if(footprint>.17)return vec2(0.0);
    float group=.62+.38*sin(dot(p,vec2(.67,.39))-t*.51);
    return group*(ocean_capillary_term(p,t,vec2(12.8,4.1),.057,1.8,footprint)
        +ocean_capillary_term(p,t,vec2(25.3,-9.7),.041,3.6,footprint)
        +ocean_capillary_term(p,t,vec2(-14.2,29.1),.034,5.1,footprint)
        +ocean_capillary_term(p,t,vec2(57.8,25.3),.022,.7,footprint));
}
