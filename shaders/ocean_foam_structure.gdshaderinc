#ifndef PREDATOR_OCEAN_FOAM_STRUCTURE
#define PREDATOR_OCEAN_FOAM_STRUCTURE

// Smooth, band-limited area coverage for aerated water. The wave or swash
// supplies the energy envelope; this field breaks up its interior, rather
// than drawing outlines of geometric cells on the surface.
float ocean_foam_hash(vec2 cell){
    vec3 q=fract(vec3(cell.xyx)*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
float ocean_foam_noise(vec2 p){
    vec2 i=floor(p),f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(ocean_foam_hash(i),ocean_foam_hash(i+vec2(1,0)),f.x),
               mix(ocean_foam_hash(i+vec2(0,1)),ocean_foam_hash(i+vec2(1,1)),f.x),f.y);
}
float ocean_foam_filtered(vec2 p,float footprint){
    float resolved=1.0-smoothstep(.22,1.1,footprint);
    if(resolved<=.001)return .5;
    return mix(.5,ocean_foam_noise(p),resolved);
}
// Shore foam consists of broken wind-stretched filaments embedded in a
// retreating aerated sheet. Each octave is world-anchored and filtered at
// its own physical frequency; no screen-space squares or animated cell IDs.
float ocean_foam_web(vec2 p,float t,float footprint,float aeration){
    // Slowly advect the actual bubble distribution in a continuous field.
    // The caller already backtraces shoreward velocity in its own XZ frame.
    vec2 q=p+vec2(.19,-.13)*t;
    vec2 twist=vec2(ocean_foam_filtered(q*.34,footprint*.34),
                    ocean_foam_filtered(q*.31+vec2(17.3,9.7),footprint*.31))-.5;
    q+=twist*.85;
    // Break elongated strands into branching, nonuniform disconnected
    // islands instead of thresholding a square cellular-value-noise web.
    const mat2 turn=mat2(vec2(.873,.487),vec2(-.487,.873));
    vec2 streak=turn*q;
    float long_axis=ocean_foam_filtered(vec2(streak.x*.43,streak.y*1.52),
                                         footprint*1.52);
    float crossing=ocean_foam_filtered(vec2(streak.x*1.31,streak.y*.66)+vec2(13.7,7.1),
                                        footprint*1.31);
    float fragments=ocean_foam_filtered(q*3.16+vec2(2.8,8.7),footprint*3.16);
    float density=.55*long_axis+.30*crossing+.15*fragments;
    float threshold=mix(.72,.49,aeration);
    float coverage=smoothstep(threshold-.11,threshold+.10,density);
    // At long range integrate area coverage: never produce a
    // high-contrast checkerboard from unresolved bubble microstructure.
    return mix(coverage,mix(.10,.43,aeration),smoothstep(.32,1.6,footprint));
}
#endif
