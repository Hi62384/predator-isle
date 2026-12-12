#ifndef PREDATOR_TERRAIN_MATERIAL_SAMPLING
#define PREDATOR_TERRAIN_MATERIAL_SAMPLING
// Clamp to the texture's terminal mip, independently of imported resolution.
// source_color performs the correct conversion for Compatibility and linear
// renderers; an authored RGB constant is not a portable texture average.
const float TERRAIN_MEAN_MIP=32.0;
// Validation may disable pruning to compare the original two-sample path.
// Only exact endpoints are omitted: no new fade, threshold or material LOD.
// All reads below retain the caller's explicit gradients, so divergent mask
// boundaries cannot change texture footprints or mip selection.
uniform bool terrain_material_sample_pruning=true;
bool terrain_sample_first(float blend){return !terrain_material_sample_pruning || blend<1.0;}
bool terrain_sample_second(float blend){return !terrain_material_sample_pruning || blend>0.0;}
// The lower bound of the shortest projected pixel axis, not just the
// largest derivative. Grazing-angle surfaces retain their resolved axis.
// No new textures, CPU baking, or generation work is required.
uniform bool terrain_footprint_lod=true;
float terrain_min_pixel_span(vec2 dx,vec2 dy){
 return abs(dx.x*dy.y-dx.y*dy.x)/max(sqrt(dot(dx,dx)+dot(dy,dy)),0.000001);
}
// Fade the sampling shortcut in over a full pixel-footprint interval.
// An immediate switch can leave rectangular bands at mip/LOD boundaries.
float terrain_footprint_blend(vec2 dx,vec2 dy){
 return terrain_footprint_lod?smoothstep(1.25,2.1,terrain_min_pixel_span(dx,dy)):0.0;
}
bool terrain_full_repeat(vec2 dx,vec2 dy){return terrain_footprint_blend(dx,dy)>=1.0;}
float terrain_normal_fade(float fine){return smoothstep(.001,.12,fine);}
#endif
