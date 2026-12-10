shader_type spatial;
render_mode depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/ocean_surface.gdshaderinc"
#include "res://shaders/cave_ocean_mask.gdshaderinc"

void fragment(){
    vec2 p=world_position.xz;
    float footprint=ocean_footprint(p);
    if(dry_cave_ground(world_position))discard;
    float time=ocean_time(),distance_to_eye=length(VERTEX);
    vec3 swell=ocean_fragment_swell(p,time,distance_to_eye,footprint);
    vec2 slope=ocean_surface_slope(p,time,swell,distance_to_eye,footprint);
    // Spatial normals are view-space. Do not depend on PlaneMesh tangents.
    NORMAL=normalize(mat3(VIEW_MATRIX)*vec3(-slope.x,1.0,-slope.y));
    float fresnel=ocean_fresnel(NORMAL,VIEW);
    float foam=ocean_whitecaps(p,swell,time,distance_to_eye,footprint);
    ALBEDO=mix(mix(deep_color,shallow_color,.08+.07*fresnel),vec3(.82,.91,.88),foam);
    ROUGHNESS=mix(clamp(water_roughness,.07,.85),.73,foam);
    SPECULAR=.5*(1.0-.5*foam);
}
