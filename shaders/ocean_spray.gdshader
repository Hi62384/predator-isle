shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform, diffuse_burley;
#include "res://shaders/ocean_breaker_motion.gdshaderinc"

varying float droplet_alpha;
varying float droplet_mist;
void vertex(){
    vec3 anchor=MODEL_MATRIX[3].xyz;
    float t=ocean_time();
    float phase=breaker_phase(t,INSTANCE_CUSTOM.x);
    // Stable per-sprite seeds are authored in UV2. No CPU particle updates,
    // allocations, collision queries, or per-drop scene nodes.
    float birth=mix(.47,.66,UV2.y);
    float life=mix(.43,.94,UV2.x);
    float age=clamp((phase-birth)*BREAKER_PERIOD,0.0,life);
    float live_drop=step(birth,phase)*(1.0-step(life,(phase-birth)*BREAKER_PERIOD));
    float q=age/life;
    float along=mix(-.40,.40,UV2.x);
    float emitted_time=t-age;
    vec2 lip=breaker_profile(.86,birth,INSTANCE_CUSTOM.y);
    vec3 center=(MODEL_MATRIX*vec4(along,lip.y+breaker_base(anchor.xz,emitted_time),lip.x,1.0)).xyz;
    vec3 tangent=normalize(MODEL_MATRIX[0].xyz);
    vec3 shore=normalize(MODEL_MATRIX[2].xyz);
    float scale=clamp(wave_height,0.0,1.65);
    center+=shore*((.65+1.25*UV2.y)*age*scale)
        +tangent*((UV2.y-.5)*1.1*age)
        +vec3(0.0,(2.0+1.7*UV2.x)*age*scale-4.9*age*age,0.0);
    droplet_mist=step(.82,UV2.y);
    float radius=mix(.035,.092,UV2.x)*scale;
    radius=mix(radius,.13+.11*q,droplet_mist);
    float fade=breaker_eye_fade(anchor,CAMERA_POSITION_WORLD)*
        (1.0-smoothstep(18.0,30.0,length(anchor.xz-CAMERA_POSITION_WORLD.xz)));
    droplet_alpha=live_drop*fade*smoothstep(.015,.16,q)*(1.0-smoothstep(.48,1.0,q))*
        smoothstep(.04,.2,wave_height)*mix(.83,.18,droplet_mist)*breaker_packet(anchor.xz,t);
    // The same two triangles form a view-facing drop at every instance.
    vec3 view_center=(VIEW_MATRIX*vec4(center,1.0)).xyz;
    VERTEX=view_center+vec3(VERTEX.xy*radius*live_drop,0.0);
    NORMAL=vec3(0.0,0.0,1.0);
}
void fragment(){
    vec2 p=UV*2.0-1.0;
    float r=length(p);
    float shape=1.0-smoothstep(mix(.43,.05,droplet_mist),1.0,r);
    ALPHA=shape*droplet_alpha;
    if(ALPHA<.004)discard;
    ALBEDO=vec3(.83,.90,.91);
    ROUGHNESS=.83;
    SPECULAR=.12;
}
