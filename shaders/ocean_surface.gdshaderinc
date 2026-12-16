// One world-anchored ocean surface. Geometry is bounded to the near grid;
// resolved broad swells continue as analytical normals in the distance.
// A band-limited linear-data tile adds much weaker wind/capillary waves.
uniform vec3 shallow_color : source_color = vec3(0.105, 0.37, 0.35);
uniform vec3 deep_color : source_color = vec3(0.026, 0.105, 0.18);
#include "res://shaders/ocean_wave_field.gdshaderinc"
#include "res://shaders/ocean_shore_field.gdshaderinc"
#include "res://shaders/ocean_shore_wave.gdshaderinc"
#include "res://shaders/ocean_foam_structure.gdshaderinc"
uniform float water_roughness = 0.20;
uniform bool ocean_whitecaps_enabled=true;
uniform bool ocean_debug_foam=false;
uniform float ocean_span = 0.0;
uniform float ocean_grid_intervals = 256.0;
uniform sampler2D ocean_detail_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool ocean_detail_enabled = false;
varying vec3 world_position;
// Wave shading uses the original Fourier parameterization even when the
// rendered vertex receives physical horizontal choppy displacement.
varying vec2 ocean_reference_xz;
// x = actual vertical displacement, yz = world-space slope. Interpolated
// only in the dense part of the grid; both height and slope fade to zero
// before the large outer triangles. No high-frequency vertex aliasing.
varying vec4 ocean_geometry;
varying float ocean_geometry_weight;
varying float ocean_chop_weight;

// World-aligned, graded near mesh: 0.25m to 16m, 0.5m to 40m,
// 2m to 64m, then four horizon intervals per side. The 128-interval
// middle-altitude tier retains the old one/two-metre lattice. Both snap
// on the original two-metre world grid; there are no separate tiled meshes.
float ocean_grid_axis(float value,float altitude){
    float half_span=ocean_span*.5;
    float u=clamp(abs(value)/max(half_span,.001),0.0,1.0);
    // The 256 and 128 vertex tiers sample precisely the same *continuous*
    // coordinate mapping. The previous branch on ocean_grid_intervals
    // remapped the entire ocean abruptly at the 28-38m camera threshold,
    // shifting wave crests directly below the player despite a world-anchored
    // spectrum. Morph only as altitude changes, never when mesh LOD changes.
    float scale=min(1.0,half_span/128.0);
    float core=16.0*scale,middle=40.0*scale,outer=64.0*scale;
    float near_mapped;
    if(u<=.5)near_mapped=u*core*2.0;
    else if(u<=.875)near_mapped=mix(core,middle,(u-.5)/.375);
    else if(u<=.96875)near_mapped=mix(middle,outer,(u-.875)/.09375);
    else near_mapped=mix(outer,half_span,(u-.96875)/.03125);
    float aerial_core=min(max(32.0,altitude*.68),half_span*.35);
    float aerial_middle=min(max(64.0,altitude*2.35),half_span*.75);
    float aerial_mapped;
    if(u<=.5)aerial_mapped=u*aerial_core*2.0;
    else if(u<=.75)aerial_mapped=mix(aerial_core,aerial_middle,(u-.5)*4.0);
    else aerial_mapped=mix(aerial_middle,half_span,(u-.75)*4.0);
    return sign(value)*mix(near_mapped,aerial_mapped,smoothstep(40.0,100.0,altitude));
}
vec2 ocean_world_gradient(vec2 dx,vec2 dy,float value_dx,float value_dy){
    float det=dx.x*dy.y-dx.y*dy.x;
    if(abs(det)<.000001)return vec2(0.0);
    return vec2(value_dx*dy.y-value_dy*dx.y,dx.x*value_dy-dy.x*value_dx)/det;
}
void vertex(){
    float altitude=abs(CAMERA_POSITION_WORLD.y-MODEL_MATRIX[3].y);
    if(ocean_span>0.0){
        VERTEX.x=ocean_grid_axis(VERTEX.x,altitude);
        VERTEX.z=ocean_grid_axis(VERTEX.z,altitude);
    }
    world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    ocean_reference_xz=world_position.xz;
    ocean_geometry=vec4(0.0);
    ocean_geometry_weight=0.0;
    ocean_chop_weight=0.0;
    if(ocean_span>0.0 && wave_height>0.0){
        float edge=max(abs(VERTEX.x),abs(VERTEX.z));
        float aerial=smoothstep(45.0,95.0,altitude);
        float reach=mix(62.0,min(1450.0,altitude*2.2),aerial);
        float fade=(1.0-smoothstep(reach*.68,reach,edge))*(1.0-smoothstep(650.0,900.0,altitude));
        ocean_geometry_weight=fade;
        if(fade>0.0){
            vec2 p=world_position.xz;
            float t=ocean_time(),amp=clamp(wave_height,0.0,5.0);
            vec4 shore=ocean_shore_sample(p);
            // Filter displaced geometry to its actual vertex spacing, especially
            // when the aerial grid spans hundreds of metres.
            float mesh_footprint=mix(.0,max(1.0,altitude*.02125),aerial);
            vec4 swell=ocean_swell_low(p,t,mesh_footprint);
            // For unknown near-shore columns the existing attenuation still
            // suppresses displacement. The depth-aware aerial path can use
            // broad swell in the open water outside the local atlas.
            float swell_depth=shore.r;
#ifdef OCEAN_DEPTH_AWARE
            swell_depth=mix(shore.r,80.0,aerial*(1.0-shore.a));
#endif
            swell+=ocean_deep_swell(p,t,mesh_footprint,swell_depth,amp);
            float chop=(1.0-smoothstep(18.0,52.0,altitude))*(1.0-smoothstep(12.0,31.0,edge));
            ocean_chop_weight=chop*fade;
            if(chop>.001){vec4 wavelet=ocean_chop(p,t,.25);wavelet.w*=.10;swell+=wavelet*chop;}
            // Two additional atlas taps only for shallow connected vertices.
            if(shore.a>.99&&shore.r>0.03&&shore.r<8.0&&shore.g<0.0&&shore.g>-52.0){
                vec4 sx=ocean_shore_sample(p+vec2(2.0,0.0)),sz=ocean_shore_sample(p+vec2(0.0,2.0));
                if(sx.a>.99&&sz.a>.99&&sx.g<=6.0&&sz.g<=6.0){
                    vec2 gradient=(shore.g-vec2(sx.g,sz.g))*.5;
                    float blend=ocean_coast_blend(-shore.g,shore.r,gradient);
                    if(blend>.001)swell=mix(swell,ocean_coast_wave(p,t,-shore.g,shore.r,gradient),blend*.83);
                }
            }
            float attenuation=ocean_shore_vertex_fade(shore,amp);
#ifdef OCEAN_DEPTH_AWARE
            // The coastal fragment rejects above-sea terrain using real
            // opaque depth; it is safe to retain broad distant swell where
            // the local 160m terrain atlas no longer has published samples.
            attenuation=mix(attenuation,.82,aerial*(1.0-shore.a));
#endif
            ocean_geometry_weight=fade*mix(shore.a,1.0,aerial);
            if(!ocean_shore_enabled&&!ocean_shore_required)ocean_geometry_weight=fade;
            ocean_geometry=swell*amp*fade*attenuation;
            // Height displacement retains fixed horizontal sampling coordinates.
            // Camera-dependent grid/slope offsets previously shifted the
            // foam itself at every grid snap. Keep foam attached to world XZ.
            VERTEX.y+=ocean_geometry.x;
            // Horizontal orbital wave motion sharpens leading crests and
            // compresses surface foam without stretching normal-map UVs.
            // Fade with the same geometry and seabed clearance as height,
            // and omit unresolved large outer grid intervals.
            if(ocean_orbit_enabled&&mesh_footprint<1.75){
                float lateral=1.0-smoothstep(24.0,57.0,edge);
                if(lateral>.001)
                    VERTEX.xz+=ocean_spectral_orbit(p,mesh_footprint)*
                        amp*fade*attenuation*lateral;
            }
        }
    }
    // The fragment compares scene depth to the displaced water surface.
    // The old vertex stage published world_position BEFORE applying swell;
    // shallow-water thickness, occlusion and refractive edges consequently
    // followed an invisible flat sea plane rather than rendered wave crests.
    // Keep XZ sampling stationary above, then publish the true position.
    world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
}

// Packed linear-data tile: RG signed smooth wave slopes; B continuous foam
// coverage, never cell boundaries; A slow group variation. Gradients choose
// mipmaps at grazing angles. The baked Fourier bands have no grid-scale
// detail and the close ripple layer is deliberately subordinate to swell.
vec4 ocean_detail(vec2 p,float time,vec2 dx,vec2 dy,float distance_to_eye,float footprint){
    if(!ocean_detail_enabled || distance_to_eye>=4800.0 || footprint>=9.0)
        return vec4(0.0,0.0,.42,.5);
    const float wide_scale=1.0/23.9;
    // A slow, non-tile-period coordinate bend. Analytic derivatives follow
    // the bend, so the perturbation cannot break mip filtering at distance.
    vec2 kx=vec2(.016,.023),ky=vec2(-.019,.013);
    float wx=dot(p,kx)+time*.027,wy=dot(p,ky)-time*.019;
    vec2 warped=p+vec2(3.6*sin(wx),3.1*sin(wy));
    vec2 wx_grad=3.6*cos(wx)*kx,wy_grad=3.1*cos(wy)*ky;
    vec2 warp_dx=dx+vec2(dot(wx_grad,dx),dot(wy_grad,dx));
    vec2 warp_dy=dy+vec2(dot(wx_grad,dy),dot(wy_grad,dy));
    vec4 wide=textureGrad(ocean_detail_map,warped*wide_scale+vec2(-.017,-.009)*time,warp_dx*wide_scale,warp_dy*wide_scale);
    float broad_fade=(1.0-smoothstep(1600.0,4800.0,distance_to_eye))*(1.0-smoothstep(.8,9.0,footprint));
    // Rotated, unequal periods and velocities prevent lattice alignment.
    const mat2 cross_rotation=mat2(vec2(.438,.899),vec2(-.899,.438));
    const float cross_scale=1.0/37.7;
    vec4 cross_wave=textureGrad(ocean_detail_map,cross_rotation*warped*cross_scale+vec2(-.011,.006)*time+vec2(.31,.73),
        cross_rotation*warp_dx*cross_scale,cross_rotation*warp_dy*cross_scale);
    float spectral_detail=ocean_spectrum_enabled?.28:1.0;
    vec2 slope=((wide.rg*2.0-1.0)*.115+
        transpose(cross_rotation)*(cross_wave.rg*2.0-1.0)*.075)*broad_fade*spectral_detail;
    float macro=.5+.25*sin(dot(p,vec2(.0073,.0091))-time*.019)+.25*sin(dot(p,vec2(-.012,.0057))+time*.013);
    float lace=mix(wide.b,cross_wave.b,.43),group=mix(mix(wide.a,cross_wave.a,.47),macro,.48);
    float fine_fade=(1.0-smoothstep(90.0,440.0,distance_to_eye))*(1.0-smoothstep(.045,.60,footprint));
    if(fine_fade>.001){
        const mat2 rotation=mat2(vec2(.788,.616),vec2(-.616,.788));
        const float fine_scale=1.0/2.13;
        vec4 fine=textureGrad(ocean_detail_map,rotation*p*fine_scale+vec2(-.036,.023)*time,
            rotation*dx*fine_scale,rotation*dy*fine_scale);
        slope+=transpose(rotation)*(fine.rg*2.0-1.0)*.025*fine_fade;
        // Fine foam breaks up broad patches without exposing a tiled web.
        lace=clamp(lace+(fine.b-.5)*.40*fine_fade,0.0,1.0);
    }
    return vec4(slope,mix(lace,.42,smoothstep(.35,2.0,footprint)),mix(.5,group,broad_fade));
}

// Height and slope use the same spectral state, even above the geometry
// fade. Whitecaps therefore survive aerial views rather than vanish abruptly.
vec4 ocean_surface_state(vec4 detail,float footprint,vec4 shore_field,float offshore,float depth,vec2 offshore_gradient){
    float amp=clamp(wave_height,0.0,5.0);
    float safe_depth=mix(depth,shore_field.r,shore_field.a);
    float attenuation=min(smoothstep(.08,1.65,safe_depth),max(safe_depth,0.0)*.68/max(amp*1.2,.001));
    attenuation=clamp(attenuation,0.0,1.0);
    vec2 p=ocean_reference_xz;
    float t=ocean_time();
    vec4 surface=vec4(0.0);
    if(amp>0.0){
        // Shade the actual world spectrum, never a rectangular region of
        // interpolated zero normals caused by missing near-geometry samples.
        vec4 swell=ocean_swell_low(p,t,footprint);
        float whitewater=swell.w;
        swell+=ocean_deep_swell(p,t,footprint,safe_depth,amp);
        float blend=shore_field.a*ocean_coast_blend(offshore,depth,offshore_gradient)*(1.0-smoothstep(2.5,6.0,footprint));
        if(blend>.001){
            vec4 coast=ocean_coast_wave(p,t,offshore,depth,offshore_gradient);
            float safe=min(attenuation,max(depth,0.0)*.68/max(amp*1.2,.001));
            swell=mix(swell*attenuation,coast*safe,blend*.83);
        }else swell*=attenuation;
        surface=swell*amp;
        if(ocean_spectrum_enabled)surface.w=whitewater*amp;
        // Actual resolved crest geometry supplies height near the player;
        // its shading follows the same spectral field at pixel resolution.
        float geometry_resolved=ocean_geometry_weight*(1.0-smoothstep(1.5,6.0,footprint));
        surface.x=mix(surface.x,ocean_geometry.x,geometry_resolved*.65);
        float chop_filter=1.0-smoothstep(.14,.48,footprint);
        if(chop_filter>.001){
            vec4 wavelet=ocean_chop(p,t,footprint);
            surface.yz+=wavelet.yz*chop_filter*attenuation*min(amp,2.0);
        }
    }
    // Resolved sub-metre ripples are slope, not a white noise overlay.
    surface.yz+=(detail.xy+ocean_capillary_slope(p,t,footprint)*.38*smoothstep(.015,.30,amp))
        *min(amp,2.0)*mix(.28,1.0,attenuation);
    return surface;
}
float ocean_whitecaps(vec4 detail,vec4 surface,float distance_to_eye,float footprint){
    if(wave_height<=0.0||!ocean_whitecaps_enabled)return 0.0;
    float amp=max(wave_height,.001),energy;
    if(ocean_spectrum_enabled){
        // Coverage has already been evaluated before mip filtering. Treat
        // it linearly (Dupuy/Bruneton prefiltered whitecap principle):
        // thresholding averaged height/curvature causes apparent popping.
        // The baked fallback combines independently filtered legacy wakes.
        // Reduce their integrated brightness, retaining the physically evolved
        // FFT's gain and linear prefiltered coverage at every distance.
        float coverage_gain=ocean_spectrum_dynamic?.44:.20;
        energy=clamp(max(surface.w/amp,0.0)*coverage_gain,0.0,coverage_gain);
    }else{
        energy=.44*smoothstep(.032,.094,surface.w/amp)*smoothstep(.16,.34,surface.x/amp)*
            smoothstep(.28,.69,detail.w);
    }
    float fade=(1.0-smoothstep(4200.0,11000.0,distance_to_eye))*(1.0-smoothstep(30.0,95.0,footprint));
    return clamp(energy*fade,0.0,1.0);
}
float ocean_fresnel(vec3 normal,vec3 view){
    float f=1.0-clamp(dot(normal,view),0.0,1.0);
    return .0204+.9796*f*f*f*f*f;
}
vec3 ocean_body_color(vec3 color,vec4 detail,float fresnel,float height){
    // Water's dark body absorbs light; the PBR specular lobe (including
    // the environment's sky radiance) supplies the grazing reflection.
    // No bright turquoise albedo boost at the horizon.
    float variation=mix(.88,1.08,detail.w);
    float crest_tint=smoothstep(.21,.67,height/max(wave_height,.001))*.12;
    return mix(color*variation,shallow_color,crest_tint)*(1.0-.28*fresnel);
}
float ocean_surface_roughness(float foam,float footprint,float distance_to_eye){
    // Gradually broaden highlights as the unresolved normal distribution
    // becomes subpixel; avoid a hard shiny/matte ring around the player.
    float unresolved=max(smoothstep(.08,1.8,footprint),smoothstep(240.0,1800.0,distance_to_eye));
    float base=clamp(water_roughness*.94+unresolved*.25,.175,.85);
    return mix(base,.77,foam);
}
