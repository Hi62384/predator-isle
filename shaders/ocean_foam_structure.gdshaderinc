#ifndef PREDATOR_OCEAN_FOAM_STRUCTURE
#define PREDATOR_OCEAN_FOAM_STRUCTURE

// Bubble walls on an irregular, advected thin film. This is a distance-to-
// wall field, not a value-noise texture colored white. Unequal bubble sizes
// and curved boundaries retain connected lace with clear water between.
// Evaluate only where wave/film energy has already created foam.
vec2 ocean_foam_hash(vec2 cell){
    vec3 q=fract(vec3(cell.xyx)*vec3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return fract((q.xx+q.yz)*q.zy);
}
float ocean_foam_wall(vec2 p,float footprint,float width){
    if(footprint>.82)return clamp(width*2.7,.04,.48);
    vec2 cell=floor(p),local=fract(p);
    float first=10.0,second=10.0;
    for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
        vec2 id=vec2(float(x),float(y));
        vec2 seed=.13+.74*ocean_foam_hash(cell+id);
        vec2 d=id+seed-local;
        float distance=dot(d,d);
        if(distance<first){second=first;first=distance;}
        else second=min(second,distance);
    }
    // Approximate the distance to the interface of the two nearest bubbles.
    float gap=max(0.0,sqrt(second)-sqrt(first));
    float aa=clamp(footprint*.52,.012,.30);
    float wall=1.0-smoothstep(max(0.0,width-aa),width+aa,gap);
    return mix(wall,clamp(width*2.7,.04,.48),smoothstep(.35,.82,footprint));
}
float ocean_foam_web(vec2 p,float t,float footprint,float aeration){
    // Low-frequency advection and nonlinear stretch. The two scales never
    // line up into a regular hexagonal/grid pattern; both are band limited.
    vec2 q=p+vec2(.16,-.11)*t;
    vec2 warp=vec2(sin(dot(q,vec2(1.87,.71))+sin(q.y*1.38)),
                   sin(dot(q,vec2(-.93,1.62))+sin(q.x*1.17)));
    vec2 cells=(q+warp*.17)*1.83;
    float width=mix(.032,.092,aeration);
    float big=ocean_foam_wall(cells,footprint*2.12,width);
    if(footprint>.22)return big;
    vec2 small=mat2(vec2(.736,.677),vec2(-.677,.736))*(q-warp*.09)*5.8;
    float fine=ocean_foam_wall(small,footprint*6.4,width*.64);
    float breakup=smoothstep(-.55,.85,sin(dot(q,vec2(2.47,-1.71))+1.3*sin(q.y*.81)));
    return clamp(max(big,fine*breakup*mix(.20,.63,aeration)),0.0,1.0);
}
#endif
