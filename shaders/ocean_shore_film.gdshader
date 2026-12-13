shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley, specular_schlick_ggx;
#include "res://shaders/ocean_shore_field.gdshaderinc"

uniform sampler2D swash_ground_depth : hint_depth_texture, repeat_disable, filter_nearest;
varying vec3 film_world;
varying float film_sea;

void vertex(){
    vec3 base=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    film_sea=base.y;
    vec4 shore=ocean_shore_sample(base.xz);
    float t=ocean_shore_time();
    float above=clamp(-shore.r,-.25,1.0);
    vec3 state=ocean_beach_film(base.xz,t,shore,above);
    // Real thin water volume follows the sampled beach, with a thicker
    // advancing bore and a shallow draining film behind it.
    float thickness=.018+.044*state.x+.067*state.y;
    float ripples=.007*sin(dot(base.xz,vec2(5.3,2.7))-t*3.1)+
        .004*sin(dot(base.xz,vec2(-8.1,5.7))+t*4.2);
    VERTEX.y+=above+thickness+ripples*state.x;
    film_world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
}

void fragment(){
    vec2 p=film_world.xz;
    vec3 dx=dFdx(film_world),dy=dFdy(film_world);
    float footprint=max(length(dx.xz),length(dy.xz));
    float extent=ocean_film_overlay_weight(p);
    vec4 shore=ocean_shore_sample(p);
    if(extent<.002||shore.a<.005||shore.g>6.2||shore.r<-.89||shore.r>.26)discard;
    float raw=textureLod(swash_ground_depth,SCREEN_UV,0.0).r;
    if(raw<=.0000001)discard;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc=vec3(SCREEN_UV,raw)*2.0-1.0;
#else
    vec3 ndc=vec3(SCREEN_UV*2.0-1.0,raw);
#endif
    vec4 ground_view=INV_PROJECTION_MATRIX*vec4(ndc,1.0);
    if(abs(ground_view.w)<.000001)discard;
    vec3 view_hit=ground_view.xyz/ground_view.w;
    if(view_hit.z>VERTEX.z+.018)discard;
    vec3 hit=(INV_VIEW_MATRIX*vec4(view_hit,1.0)).xyz;
    float above=hit.y-film_sea;
    float gap=film_world.y-hit.y;
    // Do not paint floating quads on rocks, disconnected pits, or
    // terrain beyond the actual shallow water film.
    if(above<-.05||above>.85||gap<-.008||gap>.24||length(hit.xz-p)>3.0)discard;
    // Evaluate on the opaque terrain's actual world position, not the
    // approximate displaced atlas quad. Derivatives of the quad are
    // evaluated above; guard the projected sample across discontinuities.
    p=hit.xz;
    shore=ocean_shore_sample(p);
    if(ocean_shore_blocked(p))discard;
    vec3 swash=ocean_beach_swash(p,ocean_shore_time(),shore,above,footprint);
    float admission=swash.x*extent*(1.0-smoothstep(.12,.24,gap));
    if(admission<.003)discard;
    vec3 n=cross(dx,dy);
    n=length(n)>.000001?normalize(n):vec3(0.0,1.0,0.0);
    if(n.y<0.0)n=-n;
    float t=ocean_shore_time();
    vec2 ripples=vec2(cos(dot(p,vec2(5.3,2.7))-t*3.1),cos(dot(p,vec2(-8.1,5.7))+t*4.2));
    n=normalize(mix(n,vec3(0.0,1.0,0.0),.28)+vec3(ripples.x*.018,0.0,ripples.y*.014));
    NORMAL=normalize(mat3(VIEW_MATRIX)*n);
    float f=1.0-clamp(dot(NORMAL,VIEW),0.0,1.0);
    float fresnel=.0204+.9796*f*f*f*f*f;
    float foam=clamp(swash.y,0.0,1.0);
    // The transparent layer has its own normals, reflected light and depth,
    // instead of whitening the underlying sand material.
    ALBEDO=mix(vec3(.035,.095,.085),vec3(.91,.94,.92),foam);
    ROUGHNESS=mix(.17,.78,foam);
    SPECULAR=mix(.52,.17,foam);
    ALPHA=admission*mix(clamp(.026+fresnel*.90+gap*.31,.025,.84),.98,foam);
}
