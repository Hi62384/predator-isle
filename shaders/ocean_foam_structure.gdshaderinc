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
float ocean_foam_web(vec2 p,float t,float footprint,float aeration){
    vec2 q=p+vec2(.19,-.13)*t;
    vec2 warp=vec2(ocean_foam_filtered(q*.67,footprint*.67),
                   ocean_foam_filtered(q*.67+vec2(13.7,7.1),footprint*.67))-.5;
    q+=warp*.55;
    float broad=ocean_foam_filtered(q*1.45,footprint*1.7);
    float fine=ocean_foam_filtered(mat2(vec2(.736,.677),vec2(-.677,.736))*q*4.3,
                                  footprint*5.0);
    float micro=ocean_foam_filtered(q*9.1+vec2(7.2,3.1),footprint*10.5);
    float density=.58*broad+.30*fine+.12*micro;
    float threshold=mix(.65,.42,aeration);
    float coverage=smoothstep(threshold-.18,threshold+.14,density);
    return mix(coverage,mix(.18,.58,aeration),smoothstep(.35,1.4,footprint));
}
#endif
