shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

// Depth-only quality path: deliberately no screen-color texture/copy.
#include "res://shaders/coastal_ocean_shared.gdshaderinc"
