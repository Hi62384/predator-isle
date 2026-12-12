// One world-anchored ocean surface. Geometry is bounded to the near grid;
// resolved broad swells continue as analytical normals in the distance.
// A band-limited linear-data tile adds much weaker wind/capillary waves.
uniform vec3 shallow_color : source_color = vec3(0.105, 0.37, 0.35);
uniform vec3 deep_color : source_color = vec3(0.026, 0.105, 0.18);
#include "res://shaders/ocean_wave_field.gdshaderinc"
#include "res://shaders/ocean_shore_field.gdshaderinc"
#include "res://shaders/ocean_foam_structure.gdshaderinc"
uniform float water_roughness = 0.20;
uniform float ocean_span = 0.0;
uniform float ocean_grid_intervals = 256.0;
uniform sampler2D ocean_detail_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool ocean_detail_enabled = false;
varying vec3 world_position;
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
float ocean_grid_axis(float value){
    float half_span=ocean_span*.5;
    float u=clamp(abs(value)/max(half_span,.001),0.0,1.0);
    float mapped;
    if(ocean_grid_intervals>192.0){
        float scale=min(1.0,half_span/128.0);
        float core=16.0*scale,middle=40.0*scale,outer=64.0*scale;
        if(u<=.5)mapped=u*core*2.0;
        else if(u<=.875)mapped=mix(core,middle,(u-.5)/.375);
        else if(u<=.96875)mapped=mix(middle,outer,(u-.875)/.09375);
        else mapped=mix(outer,half_span,(u-.96875)/.03125);
    }else{
        float core=min(32.0,half_span*.25),middle=min(64.0,half_span*.75);
        if(u<=.5)mapped=u*core*2.0;
        else if(u<=.75)mapped=mix(core,middle,(u-.5)*4.0);
        else mapped=mix(middle,half_span,(u-.75)*4.0);
    }
    return sign(value)*mapped;
}
// The surf-zone gravity wave bends with the actual signed coastline, not
// just its foam overlay. Near geometry and the distant analytic normal use
// this same phase, while the bounded lip mesh adds overturning white water.
float ocean_coast_blend(float offshore,float depth,vec2 gradient){
    return smoothstep(.03,.30,depth)*(1.0-smoothstep(3.0,8.0,depth))*
        (1.0-smoothstep(26.0,52.0,offshore))*smoothstep(.15,.45,length(gradient));
}
vec4 ocean_coast_wave(vec2 p,float t,float offshore,float depth,vec2 gradient){
    vec2 n=normalize(gradient);
    float phase=6.2831853*(ocean_shore_phase(p,t)+offshore*.10)-1.20;
    float c=cos(phase),s=sin(phase);
    // Steepen the crest as it shoals, while flattening the trough. The
    // harmonic changes actual displacement, not just its painted foam.
    float shoal=1.0-smoothstep(1.0,5.5,depth);
    float harmonic=mix(.15,.36,shoal);
    float envelope=mix(.56,.92,shoal)*mix(.40,1.0,ocean_shore_group(p,t));
    vec2 k=6.2831853*(.10*n+ocean_shore_phase_gradient(p));
    float shape=c+harmonic*(c*c-.5)+.035*cos(3.0*phase);
    float first=-s*(1.0+2.0*harmonic*c)-.105*sin(3.0*phase);
    float compression=c*(1.0+2.0*harmonic*c)-2.0*harmonic*s*s+.315*cos(3.0*phase);
    return envelope*vec4(shape,first*k,compression*dot(k,k));
}
vec2 ocean_world_gradient(vec2 dx,vec2 dy,float value_dx,float value_dy){
    float det=dx.x*dy.y-dx.y*dy.x;
    if(abs(det)<.000001)return vec2(0.0);
    return vec2(value_dx*dy.y-value_dy*dx.y,dx.x*value_dy-dy.x*value_dx)/det;
}
void vertex(){
    if(ocean_span>0.0){
        VERTEX.x=ocean_grid_axis(VERTEX.x);
        VERTEX.z=ocean_grid_axis(VERTEX.z);
    }
    world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    ocean_geometry=vec4(0.0);
    ocean_geometry_weight=0.0;
    ocean_chop_weight=0.0;
    if(ocean_span>0.0 && wave_height>0.0){
        float edge=max(abs(VERTEX.x),abs(VERTEX.z));
        float altitude=abs(CAMERA_POSITION_WORLD.y-world_position.y);
        float fade=(1.0-smoothstep(42.0,62.0,edge))*(1.0-smoothstep(110.0,260.0,altitude));
        ocean_geometry_weight=fade;
        if(fade>0.0){
            vec2 p=world_position.xz;
            float t=ocean_time(),amp=clamp(wave_height,0.0,5.0);
            vec4 shore=ocean_shore_sample(p);
            vec4 swell=ocean_swell(p,t);
            float chop=(ocean_grid_intervals>192.0?1.0:0.0)*(1.0-smoothstep(12.0,31.0,edge));
            ocean_chop_weight=chop*fade;
            if(chop>.001)swell+=ocean_chop(p,t,.25)*chop;
            // Two additional atlas taps only for shallow connected vertices.
            if(shore.a>.99&&shore.r>0.03&&shore.r<8.0&&shore.g<0.0&&shore.g>-52.0){
                vec4 sx=ocean_shore_sample(p+vec2(2.0,0.0)),sz=ocean_shore_sample(p+vec2(0.0,2.0));
                if(sx.a>.99&&sz.a>.99&&sx.g<=6.0&&sz.g<=6.0){
                    vec2 gradient=(shore.g-vec2(sx.g,sz.g))*.5;
                    float blend=ocean_coast_blend(-shore.g,shore.r,gradient);
                    if(blend>.001)swell=mix(swell,ocean_coast_wave(p,t,-shore.g,shore.r,gradient),blend);
                }
            }
            ocean_geometry=swell*amp*fade*ocean_shore_vertex_fade(shore,amp);
            // Modest Gerstner-like crest compression, bounded below half
            // a core grid interval so adjacent vertices cannot fold over.
            // Use the rendered horizontal position for cave/shore lookup,
            // but keep the canonical sea level in world_position.y.
            // Clamp crest compression on the dense lattice; no folding of adjacent vertices.
            float horizontal_limit=ocean_grid_intervals>192.0?.105:.24;
            VERTEX.xz+=clamp(ocean_geometry.yz*.60,vec2(-horizontal_limit),vec2(horizontal_limit));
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
    vec2 slope=((wide.rg*2.0-1.0)*.115+
        transpose(cross_rotation)*(cross_wave.rg*2.0-1.0)*.075)*broad_fade;
    float macro=.5+.25*sin(dot(p,vec2(.0073,.0091))-time*.019)+.25*sin(dot(p,vec2(-.012,.0057))+time*.013);
    float lace=mix(wide.b,cross_wave.b,.43),group=mix(mix(wide.a,cross_wave.a,.47),macro,.48);
    float fine_fade=(1.0-smoothstep(24.0,140.0,distance_to_eye))*(1.0-smoothstep(.045,.32,footprint));
    if(fine_fade>.001){
        const mat2 rotation=mat2(vec2(.788,.616),vec2(-.616,.788));
        const float fine_scale=1.0/2.13;
        vec4 fine=textureGrad(ocean_detail_map,rotation*p*fine_scale+vec2(-.036,.023)*time,
            rotation*dx*fine_scale,rotation*dy*fine_scale);
        slope+=transpose(rotation)*(fine.rg*2.0-1.0)*.054*fine_fade;
        // Fine foam breaks up broad patches without exposing a tiled web.
        lace=clamp(lace+(fine.b-.5)*.40*fine_fade,0.0,1.0);
    }
    return vec4(slope,mix(lace,.42,smoothstep(.35,2.0,footprint)),mix(.5,group,broad_fade));
}

// Height and slope use the same spectral state, even above the geometry
// fade. Whitecaps therefore survive aerial views rather than vanish abruptly.
vec4 ocean_surface_state(vec4 detail,float footprint,vec4 shore_field,float offshore,float depth,vec2 offshore_gradient){
    float shore=mix(1.0,smoothstep(.08,2.8,shore_field.r),shore_field.a);
    float geometry_resolved=1.0-smoothstep(1.5,6.0,footprint);
    vec4 surface=ocean_geometry*geometry_resolved;
    float distant=1.0-ocean_geometry_weight*geometry_resolved;
    if(distant>.001 && wave_height>0.0 && footprint<23.0){
        vec2 p=world_position.xz;
        float t=ocean_time(),amp=clamp(wave_height,0.0,5.0);
        vec4 swell=ocean_swell_low(p,t,footprint);
        float blend=ocean_coast_blend(offshore,depth,offshore_gradient)*(1.0-smoothstep(1.0,3.5,footprint));
        if(blend>.001){
            vec4 coast=ocean_coast_wave(p,t,offshore,depth,offshore_gradient);
            float safe=min(shore,max(depth,0.0)*.45/max(amp*1.2,.001));
            swell=mix(swell*shore,coast*safe,blend);
        }else swell*=shore;
        surface+=swell*amp*distant;
    }
    float unresolved_chop=(1.0-ocean_chop_weight*geometry_resolved)*(1.0-smoothstep(.14,.48,footprint));
    if(unresolved_chop>.001&&wave_height>0.0)
        surface+=ocean_chop(world_position.xz,ocean_time(),footprint)*unresolved_chop*shore*clamp(wave_height,0.0,2.0);
    surface.yz+=detail.xy*clamp(wave_height,0.0,2.0)*mix(.28,1.0,shore);
    return surface;
}
float ocean_whitecaps(vec4 detail,vec4 surface,float distance_to_eye,float footprint){
    if(wave_height<=0.0)return 0.0;
    float fade=(1.0-smoothstep(850.0,2600.0,distance_to_eye))*(1.0-smoothstep(.85,5.0,footprint));
    float amp=max(wave_height,.001);
    // Foam nucleates only at positive, compressed crests; the old white
    // texture stamped on top of any tall swell is deliberately removed.
    float compression=surface.w/amp;
    float crest=smoothstep(.16,.34,surface.x/amp);
    float energy=smoothstep(.032,.094,compression)*crest*
        smoothstep(.28,.69,detail.w)*fade;
    if(energy<.002)return 0.0;
    float lace=ocean_foam_web(world_position.xz,ocean_time(),footprint,.60);
    float fresh=smoothstep(.28,.66,energy);
    return energy*mix(lace*.84,.78+.22*lace,fresh);
}
float ocean_fresnel(vec3 normal,vec3 view){
    float f=1.0-clamp(dot(normal,view),0.0,1.0);
    return .0204+.9796*f*f*f*f*f;
}
vec3 ocean_body_color(vec3 color,vec4 detail,float fresnel,float height){
    // Water's dark body absorbs light; the PBR specular lobe (including
    // the environment's sky radiance) supplies the grazing reflection.
    // No bright turquoise albedo boost at the horizon.
    float variation=mix(.89,1.10,detail.w);
    float crest_tint=smoothstep(.14,.58,height/max(wave_height,.001))*.15;
    return mix(color*variation,shallow_color,crest_tint)*(1.0-.22*fresnel);
}
float ocean_surface_roughness(float foam,float footprint,float distance_to_eye){
    // Gradually broaden highlights as the unresolved normal distribution
    // becomes subpixel; avoid a hard shiny/matte ring around the player.
    float unresolved=max(smoothstep(.08,1.8,footprint),smoothstep(240.0,1800.0,distance_to_eye));
    float base=clamp(water_roughness*.64+unresolved*.10,.095,.85);
    return mix(base,.77,foam);
}
