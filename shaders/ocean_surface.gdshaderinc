// One world-anchored ocean surface. Geometry is bounded to the near grid;
// resolved broad swells continue as analytical normals in the distance.
// A band-limited linear-data tile adds much weaker wind/capillary waves.
uniform vec3 shallow_color : source_color = vec3(0.105, 0.37, 0.35);
uniform vec3 deep_color : source_color = vec3(0.026, 0.105, 0.18);
#include "res://shaders/ocean_wave_field.gdshaderinc"
#include "res://shaders/ocean_shore_field.gdshaderinc"
uniform float water_roughness = 0.20;
uniform float ocean_span = 0.0;
uniform sampler2D ocean_detail_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool ocean_detail_enabled = false;
varying vec3 world_position;
// x = actual vertical displacement, yz = world-space slope. Interpolated
// only in the dense part of the grid; both height and slope fade to zero
// before the large outer triangles. No high-frequency vertex aliasing.
varying vec3 ocean_geometry;
varying float ocean_geometry_weight;

// Redistribute the same 128 intervals: 1m knots within +/-32m, 2m
// knots out to +/-64m, and 16 coarse intervals per outer side. With
// the 2m snapped origin, both inner lattices remain world-aligned.
// Small non-production spans still map monotonically.
float ocean_grid_axis(float value){
    float half_span=ocean_span*.5;
    float u=clamp(abs(value)/half_span,0.0,1.0);
    float core=min(32.0,half_span*.25);
    float middle=min(64.0,half_span*.75);
    float mapped;
    if(u<=.5)mapped=u*core*2.0;
    else if(u<=.75)mapped=mix(core,middle,(u-.5)*4.0);
    else mapped=mix(middle,half_span,(u-.75)*4.0);
    return sign(value)*mapped;
}
void vertex(){
    if(ocean_span>0.0){
        VERTEX.x=ocean_grid_axis(VERTEX.x);
        VERTEX.z=ocean_grid_axis(VERTEX.z);
    }
    world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    ocean_geometry=vec3(0.0);
    ocean_geometry_weight=0.0;
    if(ocean_span>0.0 && wave_height>0.0){
        float edge=max(abs(VERTEX.x),abs(VERTEX.z));
        float altitude=abs(CAMERA_POSITION_WORLD.y-world_position.y);
        float fade=(1.0-smoothstep(42.0,62.0,edge))*(1.0-smoothstep(110.0,260.0,altitude));
        ocean_geometry_weight=fade;
        if(fade>0.0){
            ocean_geometry=ocean_swell(world_position.xz,ocean_time())*clamp(wave_height,0.0,5.0)*fade*
                ocean_shore_vertex_fade(world_position.xz,clamp(wave_height,0.0,5.0));
            // Modest Gerstner-like crest compression, bounded below half
            // a core grid interval so adjacent vertices cannot fold over.
            // Use the rendered horizontal position for cave/shore lookup,
            // but keep the canonical sea level in world_position.y.
            VERTEX.xz+=clamp(ocean_geometry.yz*.72,vec2(-.24),vec2(.24));
            world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
            VERTEX.y+=ocean_geometry.x;
        }
    }
}

// Packed linear-data tile: RG signed smooth wave slopes; B continuous foam
// coverage, never cell boundaries; A slow group variation. Gradients choose
// mipmaps at grazing angles. The baked Fourier bands have no grid-scale
// detail and the close ripple layer is deliberately subordinate to swell.
vec4 ocean_detail(vec2 p,float time,vec2 dx,vec2 dy,float distance_to_eye,float footprint){
    if(!ocean_detail_enabled || distance_to_eye>=4800.0 || footprint>=9.0)
        return vec4(0.0,0.0,.42,.5);
    const float wide_scale=1.0/23.9;
    vec4 wide=textureGrad(ocean_detail_map,p*wide_scale+vec2(-.017,-.009)*time,dx*wide_scale,dy*wide_scale);
    float broad_fade=(1.0-smoothstep(1600.0,4800.0,distance_to_eye))*(1.0-smoothstep(.8,9.0,footprint));
    // Rotated, unequal periods and velocities prevent lattice alignment.
    const mat2 cross_rotation=mat2(vec2(.438,.899),vec2(-.899,.438));
    const float cross_scale=1.0/37.7;
    vec4 cross_wave=textureGrad(ocean_detail_map,cross_rotation*p*cross_scale+vec2(-.011,.006)*time+vec2(.31,.73),
        cross_rotation*dx*cross_scale,cross_rotation*dy*cross_scale);
    vec2 slope=((wide.rg*2.0-1.0)*.115+
        transpose(cross_rotation)*(cross_wave.rg*2.0-1.0)*.075)*broad_fade;
    float lace=mix(wide.b,cross_wave.b,.37),group=mix(wide.a,cross_wave.a,.47);
    float fine_fade=(1.0-smoothstep(24.0,140.0,distance_to_eye))*(1.0-smoothstep(.045,.32,footprint));
    if(fine_fade>.001){
        const mat2 rotation=mat2(vec2(.788,.616),vec2(-.616,.788));
        const float fine_scale=1.0/2.73;
        vec4 fine=textureGrad(ocean_detail_map,rotation*p*fine_scale+vec2(-.036,.023)*time,
            rotation*dx*fine_scale,rotation*dy*fine_scale);
        slope+=transpose(rotation)*(fine.rg*2.0-1.0)*.026*fine_fade;
        // Fine foam breaks up broad patches without exposing a tiled web.
        lace=clamp(lace+(fine.b-.5)*.22*fine_fade,0.0,1.0);
    }
    return vec4(slope,mix(lace,.42,smoothstep(.35,2.0,footprint)),mix(.5,group,broad_fade));
}

vec2 ocean_surface_slope(vec4 detail,float footprint){
    float shore=ocean_shore_wave_fade(world_position.xz);
    float geometry_resolved=1.0-smoothstep(1.5,6.0,footprint);
    vec2 slope=ocean_geometry.yz*geometry_resolved;
    float distant=1.0-ocean_geometry_weight*geometry_resolved;
    if(distant>.001 && wave_height>0.0 && footprint<19.7)
        slope+=ocean_swell_low(world_position.xz,ocean_time(),footprint).yz*
            clamp(wave_height,0.0,5.0)*distant*shore;
    return slope+detail.xy*clamp(wave_height,0.0,2.0)*mix(.22,1.0,shore);
}
float ocean_whitecaps(vec4 detail,float distance_to_eye,float footprint){
    if(wave_height<=0.0)return 0.0;
    float fade=(1.0-smoothstep(120.0,340.0,distance_to_eye))*(1.0-smoothstep(.35,2.0,footprint));
    float crest=smoothstep(.43,.83,ocean_geometry.x/max(wave_height,.001));
    float patches=smoothstep(.48,.74,detail.w)*smoothstep(.34,.72,detail.z);
    return crest*patches*fade*.46;
}
float ocean_fresnel(vec3 normal,vec3 view){
    float f=1.0-clamp(dot(normal,view),0.0,1.0);
    return .0204+.9796*f*f*f*f*f;
}
vec3 ocean_body_color(vec3 color,vec4 detail,float fresnel){
    // Water's dark body absorbs light; the PBR specular lobe (including
    // the environment's sky radiance) supplies the grazing reflection.
    // No bright turquoise albedo boost at the horizon.
    float variation=mix(.94,1.06,detail.w);
    float crest_tint=smoothstep(.22,.78,ocean_geometry.x)*.055;
    return mix(color*variation,shallow_color,crest_tint)*(1.0-.22*fresnel);
}
float ocean_surface_roughness(float foam,float footprint,float distance_to_eye){
    // Gradually broaden highlights as the unresolved normal distribution
    // becomes subpixel; avoid a hard shiny/matte ring around the player.
    float unresolved=max(smoothstep(.08,1.8,footprint),smoothstep(240.0,1800.0,distance_to_eye));
    float base=clamp(water_roughness+unresolved*.12,.12,.85);
    return mix(base,.77,foam);
}
