shader_type spatial;
render_mode depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/ocean_surface.gdshaderinc"
#include "res://shaders/cave_ocean_mask.gdshaderinc"

void fragment(){
    vec2 p=world_position.xz;
    vec2 dx=dFdx(p),dy=dFdy(p);
    float footprint=max(length(dx),length(dy));
    float distance_to_eye=length(VERTEX);
    vec4 detail=ocean_detail(p,ocean_time(),dx,dy,distance_to_eye,footprint);
    vec4 shore_field=ocean_shore_sample(p);
    vec2 gradient=ocean_world_gradient(dx,dy,dFdx(-shore_field.g),dFdy(-shore_field.g));
    if(dry_cave_ground(world_position))discard;
    if(shore_field.g>5.0&&ocean_shore_blocked(p))discard;
    vec4 surface=ocean_surface_state(detail,footprint,shore_field,max(-shore_field.g,0.0),mix(80.0,shore_field.r,shore_field.a),gradient);
    vec2 slope=surface.yz;
    NORMAL=normalize(mat3(VIEW_MATRIX)*vec3(-slope.x,1.0,-slope.y));
    float fresnel=ocean_fresnel(NORMAL,VIEW);
    float foam=ocean_whitecaps(detail,surface,distance_to_eye,footprint)*mix(1.0,smoothstep(1.8,5.6,shore_field.r),shore_field.a);
    ALBEDO=mix(ocean_body_color(deep_color,detail,fresnel,surface.x),vec3(.78,.85,.83),foam);
    ROUGHNESS=ocean_surface_roughness(foam,footprint,distance_to_eye);
    SPECULAR=.5*(1.0-.62*foam);
    if(ocean_debug_foam){ALBEDO=vec3(0.0);EMISSION=vec3(foam);SPECULAR=0.0;ROUGHNESS=1.0;}
}
