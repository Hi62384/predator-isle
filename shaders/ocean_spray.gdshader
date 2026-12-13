shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform, diffuse_burley;
#include "res://shaders/ocean_breaker_motion.gdshaderinc"

varying float droplet_alpha;
varying float droplet_mist;
void vertex(){
    vec3 anchor=MODEL_MATRIX[3].xyz;
    float t=ocean_time();
    float along=mix(.08,.92,UV2.x);
    vec2 along_world=(MODEL_MATRIX*vec4(along-.5,0.0,0.0,1.0)).xz;
    float phase=breaker_local_phase(anchor.xz,along_world,INSTANCE_CUSTOM.x,t);
    // Stable per-sprite seeds are authored in UV2. No CPU particle updates,
    // allocations, collision queries, or per-drop scene nodes.
    float birth=mix(.38,.70,UV2.y);
    float life=mix(.38,1.02,UV2.x);
    float age=clamp((phase-birth)*BREAKER_PERIOD,0.0,life);
    float live_drop=step(birth,phase)*(1.0-step(life,(phase-birth)*BREAKER_PERIOD));
    float q=age/life;
    float emitted_time=t-age;
    float speed=mix(1.0,2.4,INSTANCE_CUSTOM.z);
    vec3 lip=breaker_local_vertex(along,.77,birth,INSTANCE_CUSTOM.y,speed,along_world,emitted_time);
    vec3 center=(MODEL_MATRIX*vec4(lip,1.0)).xyz;
    center.y+=breaker_surface(center.xz,emitted_time).x;
    vec3 tangent=normalize(MODEL_MATRIX[0].xyz);
    vec3 shore=normalize(MODEL_MATRIX[2].xyz);
    float scale=clamp(wave_height,0.0,1.65);
    center+=shore*((.65+1.25*UV2.y)*age*scale)
        +tangent*((UV2.y-.5)*1.1*age)
        +vec3(0.0,(2.0+1.7*UV2.x)*age*scale-4.9*age*age,0.0);
    droplet_mist=step(.82,UV2.y);
    float radius=mix(.012,.048,UV2.x)*scale;
    radius=mix(radius,.070+.085*q,droplet_mist);
    float fade=breaker_eye_fade(anchor,CAMERA_POSITION_WORLD)*
        (1.0-smoothstep(18.0,30.0,length(anchor.xz-CAMERA_POSITION_WORLD.xz)));
    droplet_alpha=live_drop*fade*smoothstep(.015,.16,q)*(1.0-smoothstep(.48,1.0,q))*
        smoothstep(.04,.2,wave_height)*mix(.83,.18,droplet_mist)*breaker_packet(anchor.xz,t);
    // The same two triangles form a view-facing drop at every instance.
    vec3 view_center=(VIEW_MATRIX*vec4(center,1.0)).xyz;
    // Ballistic drops stretch with their downward velocity, while mist
    // expands. No additional particles or CPU update are required.
    float stretch=mix(1.0+clamp(abs((2.0+1.7*UV2.x)*scale-9.8*age)*.14,0.0,.85),1.0,droplet_mist);
    VERTEX=view_center+vec3(VERTEX.xy*vec2(1.0,stretch)*radius*live_drop,0.0);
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
