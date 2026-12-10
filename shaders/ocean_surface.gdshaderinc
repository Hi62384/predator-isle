// One world-anchored ocean surface. Only the dense near grid evaluates the
// gravity-wave spectrum. Two wide filtered layers plus a near-only fine
// layer of an original packed tile supply irregular slopes and foam.
uniform vec3 shallow_color : source_color = vec3(0.105, 0.37, 0.35);
uniform vec3 deep_color : source_color = vec3(0.026, 0.105, 0.18);
uniform float wave_height = 1.0;
uniform float wave_speed = 1.0;
uniform float water_roughness = 0.14;
uniform float ocean_span = 0.0;
uniform float ocean_time_override = -1.0;
uniform sampler2D ocean_detail_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool ocean_detail_enabled = false;
varying vec3 world_position;
// x = actual vertical displacement, yz = world-space slope. Interpolated
// only in the dense part of the grid; both height and slope fade to zero
// before the large outer triangles. No high-frequency vertex aliasing.
varying vec3 ocean_geometry;

float ocean_time(){
    return (ocean_time_override >= 0.0 ? ocean_time_override : TIME) * clamp(wave_speed,0.0,5.0);
}

// A bent traveling wave with a slightly steeper crest and flatter trough.
// The derivative includes the cross-wave phase change (not just the main
// direction). All six waves remain world anchored across grid recentering.
vec3 ocean_band(vec2 p,float t,vec2 k,float amplitude,float omega,float phase,float bend_frequency){
    vec2 perpendicular=normalize(vec2(-k.y,k.x));
    float bend=dot(p,perpendicular)*bend_frequency+t*.075+phase;
    float arg=dot(p,k)-t*omega+phase+.58*sin(bend);
    float s=sin(arg);
    vec2 derivative=k+perpendicular*(.58*bend_frequency*cos(bend));
    return vec3(amplitude*(s+.19*(s*s-.5)),amplitude*cos(arg)*(1.0+.38*s)*derivative);
}
vec3 ocean_swell(vec2 p,float t){
    return ocean_band(p,t,vec2(.186,.095),.24,1.43,.7,.040)
          +ocean_band(p,t,vec2(-.244,.218),.18,1.80,2.9,.057)
          +ocean_band(p,t,vec2(.070,-.435),.15,2.08,4.4,.081)
          +ocean_band(p,t,vec2(.449,.282),.105,2.28,1.2,.065)
          +ocean_band(p,t,vec2(-.604,-.195),.075,2.50,5.6,.091)
          +ocean_band(p,t,vec2(.058,.148),.17,1.25,3.5,.029);
}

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
    if(ocean_span>0.0 && wave_height>0.0){
        float edge=max(abs(VERTEX.x),abs(VERTEX.z));
        float altitude=abs(CAMERA_POSITION_WORLD.y-world_position.y);
        float fade=(1.0-smoothstep(42.0,62.0,edge))*(1.0-smoothstep(110.0,260.0,altitude));
        if(fade>0.0){
            ocean_geometry=ocean_swell(world_position.xz,ocean_time())*clamp(wave_height,0.0,5.0)*fade;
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

// Packed linear-data tile: RG signed slopes; B irregular foam-vein density;
// A low frequency wave-group variation. The rotations and incommensurate
// scales avoid aligned repeating cells. Explicit gradients remain valid
// even in distance branches and select mipmaps at oblique viewing angles.
vec4 ocean_detail(vec2 p,float time,vec2 dx,vec2 dy,float distance_to_eye,float footprint){
    if(!ocean_detail_enabled || distance_to_eye>=4200.0 || footprint>=26.0)
        return vec4(0.0,0.0,.24,.5);
    const float wide_scale=1.0/39.7;
    vec4 wide=textureGrad(ocean_detail_map,p*wide_scale+vec2(.010,-.007)*time,dx*wide_scale,dy*wide_scale);
    float broad_fade=(1.0-smoothstep(1100.0,4200.0,distance_to_eye))*(1.0-smoothstep(7.0,26.0,footprint));
    // A second independent large-scale layer stays present in aerial
    // views even after the close ripples have faded. Combining rotated
    // incommensurate periods prevents a visible 39.7m tiling lattice.
    const mat2 cross_rotation=mat2(vec2(.438,.899),vec2(-.899,.438));
    const float cross_scale=1.0/63.1;
    vec4 cross_wave=textureGrad(ocean_detail_map,cross_rotation*p*cross_scale+vec2(-.006,.004)*time+vec2(.31,.73),
        cross_rotation*dx*cross_scale,cross_rotation*dy*cross_scale);
    vec2 slope=((wide.rg*2.0-1.0)*.30+
        transpose(cross_rotation)*(cross_wave.rg*2.0-1.0)*.27)*broad_fade;
    float lace=mix(wide.b,cross_wave.b,.42),group=mix(wide.a,cross_wave.a,.47);
    float fine_fade=(1.0-smoothstep(140.0,650.0,distance_to_eye))*(1.0-smoothstep(.65,2.5,footprint));
    if(fine_fade>.001){
        const mat2 rotation=mat2(vec2(.788,.616),vec2(-.616,.788));
        const float fine_scale=1.0/4.81;
        vec4 fine=textureGrad(ocean_detail_map,rotation*p*fine_scale+vec2(-.026,.019)*time,
            rotation*dx*fine_scale,rotation*dy*fine_scale);
        slope+=transpose(rotation)*(fine.rg*2.0-1.0)*.28*fine_fade;
        lace=mix(lace,fine.b,fine_fade*.87);
        group=mix(group,fine.a,.25*fine_fade);
    }
    // Smooth unresolved detail rather than letting sharp sparkles alias into
    // the grid or horizon. The large scale still moves at flight altitude.
    return vec4(slope,mix(lace,.24,smoothstep(1.1,6.0,footprint)),group);
}

vec2 ocean_surface_slope(vec4 detail,float footprint){
    float resolved=1.0-smoothstep(2.5,10.0,footprint);
    return ocean_geometry.yz*resolved+detail.xy*clamp(wave_height,0.0,2.0);
}
float ocean_whitecaps(vec4 detail,float distance_to_eye,float footprint){
    if(wave_height<=0.0)return 0.0;
    float fade=(1.0-smoothstep(95.0,260.0,distance_to_eye))*(1.0-smoothstep(.65,3.0,footprint));
    float crest=smoothstep(.38,.76,ocean_geometry.x);
    // Connected, varying crest patches, not pairs of identical sine dots.
    float patches=smoothstep(.43,.80,detail.w);
    return crest*patches*mix(.35,1.0,detail.z)*fade*.58;
}
float ocean_fresnel(vec3 normal,vec3 view){
    float f=1.0-clamp(dot(normal,view),0.0,1.0);
    return .0204+.9796*f*f*f*f*f;
}
vec3 ocean_body_color(vec3 color,vec4 detail,float fresnel){
    // Water's dark body absorbs light; the PBR specular lobe (including
    // the environment's sky radiance) supplies the grazing reflection.
    // No bright turquoise albedo boost at the horizon.
    float variation=mix(.84,1.16,detail.w);
    float crest_tint=smoothstep(.18,.70,ocean_geometry.x)*.085;
    return mix(color*variation,shallow_color,crest_tint)*(1.0-.22*fresnel);
}
float ocean_surface_roughness(float foam,float footprint,float distance_to_eye){
    // Gradually broaden highlights as the unresolved normal distribution
    // becomes subpixel; avoid a hard shiny/matte ring around the player.
    float unresolved=max(smoothstep(.35,4.5,footprint),smoothstep(180.0,1300.0,distance_to_eye));
    float base=clamp(water_roughness+unresolved*.16,.07,.85);
    return mix(base,.77,foam);
}
