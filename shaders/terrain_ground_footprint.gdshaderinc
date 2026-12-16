#ifndef TERRAIN_GROUND_FOOTPRINT
#define TERRAIN_GROUND_FOOTPRINT

float horizontal_footprint(vec3 dx,vec3 dy) {
 return max(length(dx.xz),length(dy.xz));
}
float terrain_ground_field(vec2 p,float scale,vec3 dx,vec3 dy) {
#ifdef TERRAIN_EXPLICIT_GROUND_FOOTPRINT
 return ground_field(p,horizontal_footprint(dx,dy)/scale);
#else
 // Historical control shaders include the modern biome material functions.
 return ground_field(p);
#endif
}

#endif
