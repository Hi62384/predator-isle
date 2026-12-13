#ifndef OCEAN_PRESENTATION_TIME
#define OCEAN_PRESENTATION_TIME
// Live world time advances with game delta and pauses with the terrain.
// Standalone editor/visual fixtures fall back to TIME unless overridden.
global uniform float predator_ocean_time;
float ocean_world_time(){return predator_ocean_time>=0.0?predator_ocean_time:TIME;}
#endif
