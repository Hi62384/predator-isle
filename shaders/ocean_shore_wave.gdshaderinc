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
    float shoal=1.0-smoothstep(.85,5.5,depth);
    float group=ocean_shore_group(p,t);
    // A locally skewed shoaling face, with different crest/trough
    // geometry and an independent longer wave family behind it.
    float harmonic=mix(.20,.48,shoal);
    float skew=mix(.045,.10,shoal);
    // More asymmetric shoaling crests within the existing displacement
    // envelope; the trough is broad instead of a repeated sinusoid.
    float envelope=mix(.53,.74,shoal)*mix(.48,1.0,group);
    vec2 k=6.2831853*(.10*n+ocean_shore_phase_gradient(p));
    float shape=c+harmonic*(c*c-.5)+skew*sin(2.0*phase)+.055*cos(3.0*phase);
    float first=-s*(1.0+2.0*harmonic*c)+2.0*skew*cos(2.0*phase)-.165*sin(3.0*phase);
    float compression=c*(1.0+2.0*harmonic*c)-2.0*harmonic*s*s+4.0*skew*sin(2.0*phase)+.495*cos(3.0*phase);
    float q=ocean_secondary_shore_phase(p,t,offshore);
    vec2 k2=6.2831853*(.071*n+.58*ocean_shore_phase_gradient(p));
    float second=.19*mix(.40,1.0,ocean_shore_group(p+vec2(24.0,-18.0),t*.83));
    return envelope*vec4(shape,first*k,compression*dot(k,k))+
        second*vec4(cos(q),-sin(q)*k2,cos(q)*dot(k2,k2));
}
#endif
