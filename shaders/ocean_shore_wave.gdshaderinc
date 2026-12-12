#ifndef PREDATOR_SHORE_WAVE
#define PREDATOR_SHORE_WAVE
// The surf-zone gravity wave bends with the actual signed coastline, not
// just its foam overlay. Near geometry and the distant analytic normal use
// this same phase, while the bounded lip mesh adds overturning white water.
float ocean_coast_blend(float offshore,float depth,vec2 gradient){
    return smoothstep(.03,.30,depth)*(1.0-smoothstep(3.0,8.0,depth))*
        (1.0-smoothstep(26.0,52.0,offshore))*smoothstep(.15,.45,length(gradient));
}
vec4 ocean_coast_wave(vec2 p,float t,float offshore,float depth,vec2 gradient){
    vec2 n=normalize(gradient);
    float phase=6.2831853*(ocean_shore_phase(p,t)+offshore*.10)-1.20;
    float c=cos(phase),s=sin(phase);
    // Steepen the crest as it shoals, while flattening the trough. The
    // harmonic changes actual displacement, not just its painted foam.
    float shoal=1.0-smoothstep(1.0,5.5,depth);
    float harmonic=mix(.15,.36,shoal);
    float envelope=mix(.56,.92,shoal)*mix(.40,1.0,ocean_shore_group(p,t));
    vec2 k=6.2831853*(.10*n+ocean_shore_phase_gradient(p));
    float shape=c+harmonic*(c*c-.5)+.035*cos(3.0*phase);
    float first=-s*(1.0+2.0*harmonic*c)-.105*sin(3.0*phase);
    float compression=c*(1.0+2.0*harmonic*c)-2.0*harmonic*s*s+.315*cos(3.0*phase);
    return envelope*vec4(shape,first*k,compression*dot(k,k));
}
#endif
