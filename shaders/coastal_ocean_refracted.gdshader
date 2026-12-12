shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, diffuse_burley, specular_schlick_ggx;

// Selected only near sea level. Far/low quality uses the depth-only shader.
#define OCEAN_REFRACTION
#include "res://shaders/coastal_ocean_shared.gdshaderinc"
