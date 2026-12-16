#define OCEAN_DEPTH_AWARE
#include "res://shaders/ocean_surface.gdshaderinc"
#include "res://shaders/cave_ocean_mask.gdshaderinc"

uniform sampler2D coast_depth : hint_depth_texture,repeat_disable,filter_nearest;
uniform float ocean_camera_far = 0.0;
uniform float coast_foam_strength = .9;
uniform bool coast_foam_debug = false;
#ifdef OCEAN_REFRACTION
uniform sampler2D coast_screen : hint_screen_texture,repeat_disable,filter_linear;
uniform float coast_refraction_strength : hint_range(0.0,1.0) = 1.0;
uniform float coast_refractive_index : hint_range(1.0,1.5) = 1.333;
#endif

// Return mean vertical depth, actual optical path, and the lateral offset
// of the opaque hit. A background/clear sample is deep ocean, never surf.
// The depth-only variant does not request a screen-color copy.
vec3 ocean_bottom(vec2 screen_uv,mat4 inv_projection,mat4 inv_view,vec3 surface_view,vec3 surface_world){
    float raw_depth=textureLod(coast_depth,screen_uv,0.0).r;
    if(raw_depth<=.0000001)return vec3(80.0,80.0,80.0);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc=vec3(screen_uv,raw_depth)*2.0-1.0;
#else
    vec3 ndc=vec3(screen_uv*2.0-1.0,raw_depth);
#endif
    vec4 ground_view=inv_projection*vec4(ndc,1.0);
    if(abs(ground_view.w)<.0000001)return vec3(80.0,80.0,80.0);
    vec3 bottom_view=ground_view.xyz/ground_view.w;
    // Compare against actual displaced water, preserving legitimate swash
    // over mean sea level while rejecting opaque foreground depth samples.
    if(bottom_view.z>surface_view.z+max(.01,abs(surface_view.z)*.000002))
        return vec3(-81.0,0.0,0.0);
    vec3 bottom_world=(inv_view*vec4(bottom_view,1.0)).xyz;
    return vec3(clamp(surface_world.y-bottom_world.y,-5.0,80.0),
        min(length(bottom_view-surface_view),80.0),
        min(length(bottom_world.xz-surface_world.xz),80.0));
}

// Incoming packets move along depth contours, with world-space group delay
// and quiet gaps along the coast. Foam is continuous advected coverage, not
// the old closed cellular outlines or a global flashing shoreline ring.
// Travel toward the beach along signed shoreline distance, not a global
// XZ direction. A bounded phase gradient varies the angle and arrival time.
// Far outside the published field use a depth-gradient estimate instead.
float ocean_surf(vec2 p,float depth,float offshore,float t,vec4 detail,vec2 gradient,float footprint,float depth_span){
    // Age in cycles since the incoming physical crest. Foam stays with
    // its parent wave, then stretches, spreads and thins in the bore.
    float age=fract(ocean_shore_phase(p,t)+offshore*.10-1.20/6.2831853+1.0);
    float crest_age=min(age,1.0-age);
    float turbulence=ocean_foam_filtered(p*.31+vec2(-.07,.04)*t,footprint*.31);
    float packet=ocean_foam_filtered(p*.065+vec2(.019,-.023)*t,footprint*.065);
    float group=smoothstep(.24,.73,.60*packet+.40*ocean_shore_group(p,t));
    float secondary_age=fract(ocean_secondary_shore_phase(p,t,offshore)/6.2831853+1.0);
    float local_break=smoothstep(.10,.72,ocean_shore_group(p+vec2(7.0,-12.0),t*.94));
    float fresh=(1.0-smoothstep(.035,.20,crest_age))*group*mix(.32,.87,local_break)*mix(.30,1.0,turbulence);
    fresh=max(fresh,(1.0-smoothstep(.025,.105,min(secondary_age,1.0-secondary_age)))*local_break*.19*turbulence);
    float trail=smoothstep(.035,.14,age)*(1.0-smoothstep(.30,.82,age))*group;
    trail=max(trail,smoothstep(.05,.18,secondary_age)*(1.0-smoothstep(.32,.76,secondary_age))*local_break*.48);
    float depth_fade=(1.0-smoothstep(2.1,5.3,depth))*(1.0-smoothstep(38.0,64.0,offshore));
    float stability=1.0-smoothstep(.42,2.1,depth_span);
    float resolution=1.0-smoothstep(12.0,38.0,footprint);
    float energy=max(fresh,trail)*depth_fade*stability*resolution;
    if(energy<.003)return 0.0;
    vec2 flow=length(gradient)>.05?-normalize(gradient):vec2(0.0);
    vec2 q=p-flow*age*2.9;
    // Local backtrace only; fixed world phase is independent of the atlas origin.
    // Only the drained trailing film has a bubble network. A fresh
    // breaking crest is dense aerated water, not a cellular texture.
    float lace=0.0;
    if(trail>.003)lace=ocean_foam_web(q*2.7,t,footprint*2.7,.43);
    float fine=1.0-smoothstep(.6,2.4,footprint);
    float froth=ocean_foam_web(q*4.1,t,footprint*4.1,.82);
    float foam=fresh*mix(.64,.32+.68*froth,fine)+trail*mix(.18,lace*.72,fine);
    return clamp(foam*depth_fade*stability*resolution*coast_foam_strength,0.0,1.0);
}

void fragment(){
    vec2 p=world_position.xz;
    vec2 dx=dFdx(p),dy=dFdy(p);
    float footprint=max(length(dx),length(dy));
    float t=ocean_time(),distance_to_eye=length(VERTEX);
    float resolved=1.0-smoothstep(7000.0,11000.0,distance_to_eye);
    vec4 detail=vec4(0.0,0.0,.42,.5);
    if(resolved>0.0)detail=ocean_detail(p,t,dx,dy,distance_to_eye,footprint);
    float coast_detail=1.0-smoothstep(1500.0,3600.0,distance_to_eye);
    vec3 bottom=vec3(80.0,80.0,80.0);
    if(coast_detail>0.0)
        bottom=ocean_bottom(SCREEN_UV,INV_PROJECTION_MATRIX,INV_VIEW_MATRIX,VERTEX,world_position);
    // Calculate derivatives before divergent discard. Clear/depth edges
    // have a large span, naturally suppressing unresolved contour foam.
    float depth_dx=dFdx(bottom.x),depth_dy=dFdy(bottom.x);
    float depth_span=max(abs(depth_dx),abs(depth_dy));
    vec4 shore_field=ocean_shore_sample(p);
    vec2 signed_gradient=ocean_world_gradient(dx,dy,dFdx(-shore_field.g),dFdy(-shore_field.g));
    // Water above the mean coast is a thin beach film, rendered on the beach
    // itself. Peaks of the buried ocean must never reveal disconnected land
    // patches, including during a missing/refreshing coast atlas.
    if(dry_cave_ground(world_position)||bottom.x<-.005)discard;
    // Connectivity is independent of interpolated depth. A bilinear height
    // texel can disagree with the actual ground triangle near a basin rim;
    // testing depth first exposed thin disconnected water crescents there.
    // Distances through the six-metre runup band remain admissible, while
    // the sentinel for an unreachable basin is always excluded.
    float connectivity=shore_field.g>5.0?ocean_shore_water_coverage(p):1.0;
    if(connectivity<=.001)discard;
    // Keep the observed seabed depth where the atlas is uncertain.
    float depth=max(0.0,mix(bottom.x,shore_field.r,shore_field.a*smoothstep(.3,2.0,bottom.z)*.85));
    float atlas_weight=shore_field.a*(1.0-smoothstep(43.0,60.0,abs(shore_field.g)));
    float offshore=max(-shore_field.g,0.0);
    vec2 offshore_gradient=signed_gradient; // do not convert view-depth derivatives into wave phase
    vec4 surface=vec4(0.0);
    if(resolved>0.0){
        surface=ocean_surface_state(detail,footprint,shore_field,offshore,depth,offshore_gradient);
        surface.xyz*=resolved;
    }
    vec2 slope=surface.yz;
    NORMAL=normalize(mat3(VIEW_MATRIX)*vec3(-slope.x,1.0,-slope.y));
    float fresnel=ocean_fresnel(NORMAL,VIEW);
    // The shoreline is a depth contour. Widen only its coverage transition
    // by the local pixel footprint to soften steps without bleeding over land.
    float edge_limit=mix(.20,1.15,smoothstep(100.0,800.0,distance_to_eye));
    float edge_width=clamp(.055+depth_span*.65,.055,edge_limit);
    float edge_coverage=smoothstep(0.0,edge_width,max(bottom.x,0.0));
    float shore_foam=0.0;
    if(coast_detail>0.0 && depth<5.3 && coast_foam_strength>0.0){
        // In grazing views the opaque hit may be many metres beyond the
        // visible surface point. Do not paint that distant beach onto water.
        // Blend coverage, never phase coordinates, across the atlas edge.
        float locality=1.0-smoothstep(8.0,25.0,bottom.z);
        // Unknown shoreline: depth only controls coverage, never phase.
        // No screen-space depth contours or fabricated parallel breakers.
        float shoal=(1.0-smoothstep(.9,4.5,depth))*smoothstep(.015,.18,depth);
        float patches=ocean_foam_web(p*1.8,t,footprint*1.8,.58);
        float pulse=.42+.58*ocean_foam_filtered(p*.19+vec2(.05,-.07)*t,footprint*.19);
        // When the live spectrum is available, most of the shallow footprint
        // carries only residue. Local compression admits stronger aeration.
        float aeration=ocean_spectrum_dynamic
            ? mix(.35,1.0,smoothstep(.01,.18,surface.w/max(wave_height,.001))) : 1.0;
        float fallback=shoal*patches*pulse*.72*aeration*locality*coast_foam_strength*
            (1.0-smoothstep(.42,2.1,depth_span));
        float exact=0.0;
        if(atlas_weight>.001)exact=ocean_surf(p,depth,max(-shore_field.g,0.0),t,detail,signed_gradient,footprint,depth_span);
        shore_foam=mix(fallback,exact,atlas_weight)*coast_detail;
    }
    float absorption=1.0-exp(-depth*.32);
    vec3 water_color=mix(shallow_color,deep_color,mix(1.0,absorption,coast_detail));
    float through_crest=smoothstep(.15,.7,surface.x/max(wave_height,.001))*(1.0-smoothstep(1.0,5.0,depth));
    water_color=mix(water_color,shallow_color*vec3(.86,1.09,.99),through_crest*.18);
    water_color=ocean_body_color(water_color,detail,fresnel,surface.x);
    float offshore_cap=ocean_whitecaps(detail,surface,distance_to_eye,footprint)*smoothstep(1.8,5.6,depth);
    float foam=clamp(max(shore_foam,offshore_cap),0.0,1.0);
    // Foam is bright but not emissive; lighting and shadowing still apply.
    ALBEDO=mix(water_color,mix(vec3(.78,.85,.83),vec3(.86,.91,.89),coast_detail),foam);
    ROUGHNESS=ocean_surface_roughness(foam,footprint,distance_to_eye);
    SPECULAR=.5*(1.0-.62*foam);
    // Beer-Lambert-style optical-path opacity. A thin sheet is transparent
    // enough to see the wet sand, a grazing or deep ray remains reflective.
    // Clear intertidal water: retain the actual bed until the optical
    // path is long enough to absorb it. Turbulent foam remains opaque.
    float extinction=1.0-exp(-bottom.y*.18);
    float opacity=mix(1.0,mix(.035,.98,extinction),coast_detail);
    opacity=mix(opacity,1.0,fresnel);
    ALPHA=mix(opacity,1.0,smoothstep(.0,.85,foam));
    float horizon_coverage=1.0;
    if(ocean_camera_far>0.0){
        // Begin handing off to the atmospheric background before the flat
        // sea meets the camera's hard far clip. Eye depth is axial here.
        float axial_fraction=max(-VERTEX.z,0.0)/ocean_camera_far;
        float depression=max(dot(normalize(VIEW),mat3(VIEW_MATRIX)*vec3(0.0,1.0,0.0)),0.0);
        float angular_clearance=(1.0-axial_fraction)*depression;
        horizon_coverage=smoothstep(0.0,.006,angular_clearance);
    }
    ALPHA*=edge_coverage*horizon_coverage*connectivity;
#ifdef OCEAN_REFRACTION
    // One bounded screen-color sample and one additional depth lookup,
    // only for nearby shallow water with a real opaque seabed. Apply
    // Snell's law at the disturbed normal and project a bounded local
    // seabed intersection back into the opaque screen color.
    // Fade at the horizon, dry edge, depth discontinuities and screen edge.
    float refraction=coast_refraction_strength*
        (1.0-smoothstep(38.0,115.0,distance_to_eye))*
        smoothstep(.035,.18,depth)*(1.0-smoothstep(3.5,8.0,depth))*
        (1.0-smoothstep(9.0,22.0,bottom.y))*
        (1.0-smoothstep(5.0,16.0,bottom.z))*
        (1.0-smoothstep(.2,1.1,depth_span))*(1.0-foam);
    if(refraction>.001 && !coast_foam_debug && !ocean_debug_foam){
        vec2 pixel=1.0/max(VIEWPORT_SIZE,vec2(1.0));
        vec3 ray=refract(-VIEW,NORMAL,1.0/max(coast_refractive_index,1.0));
        vec3 up_view=mat3(VIEW_MATRIX)*vec3(0.0,1.0,0.0);
        float down=-dot(ray,up_view);
        // The opaque depth gives the local mean seabed elevation. Account
        // for actual wave displacement before estimating this intersection.
        float thickness=clamp(depth+ocean_geometry.x,.02,8.0);
        float distance_through=min(thickness/max(down,.08),22.0);
        vec4 projected=PROJECTION_MATRIX*vec4(VERTEX+ray*distance_through,1.0);
        vec2 refracted_uv=projected.xy/max(projected.w,.00001)*.5+.5;
        vec2 displacement=clamp((refracted_uv-SCREEN_UV)/pixel,
            vec2(-12.0),vec2(12.0))*pixel;
        vec2 warped_uv=SCREEN_UV+displacement*refraction;
        if(down<=.08||projected.w<=.00001)refraction=0.0;
        vec2 margin=pixel*2.0;
        if(refraction>.001&&all(greaterThan(warped_uv,margin))&&all(lessThan(warped_uv,vec2(1.0)-margin))){
            vec3 hit=ocean_bottom(warped_uv,INV_PROJECTION_MATRIX,INV_VIEW_MATRIX,VERTEX,world_position);
            // Never pull a rock, dry beach, foreground object, clear sky
            // or a discontinuous distant depth sample through the surface.
            if(hit.x>=.02&&hit.x<8.0&&hit.y<22.0&&hit.z<16.0&&
                abs(hit.x-bottom.x)<max(.38,min(1.8,depth*.65))){
                vec3 through=textureLod(coast_screen,warped_uv,0.0).rgb;
                through*=exp(-vec3(.18,.07,.025)*hit.y);
                // Composite the already-lit opaque scene with the lit water
                // layer, preserving its Fresnel and foam opacity. Do not
                // light the refracted background a second time or blend a
                // duplicate undistorted background through an opaque result.
                float original_alpha=ALPHA;
                float background_weight=(1.0-original_alpha)*refraction;
                float combined=max(.001,original_alpha+background_weight);
                float surface_weight=original_alpha/combined;
                ALBEDO*=surface_weight;
                SPECULAR*=surface_weight;
                EMISSION=through*(background_weight/combined);
                ALPHA=combined;
            }
        }
    }
#endif
    if(ocean_debug_foam){ALBEDO=vec3(0.0);EMISSION=vec3(foam);SPECULAR=0.0;ROUGHNESS=1.0;ALPHA=1.0;}
    if(coast_foam_debug){
        ALBEDO=vec3(0.0);EMISSION=vec3(0.0,0.0,4.0);SPECULAR=0.0;ROUGHNESS=1.0;ALPHA=1.0;
    }
}
