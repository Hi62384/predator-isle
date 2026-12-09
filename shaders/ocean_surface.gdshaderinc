// Shared world-space ocean model. The depth-reading and cheap opaque variants
// use the same spectrum, normals and whitecaps. No screen-color copy, simulation
// textures, tessellation stage or per-frame mesh generation is needed.
uniform vec3 shallow_color : source_color = vec3(0.09, 0.48, 0.43);
uniform vec3 deep_color : source_color = vec3(0.025, 0.15, 0.24);
uniform float wave_height = 1.0;
uniform float wave_speed = 1.0;
uniform float water_roughness = 0.14;
// Zero preserves the flat legacy plane. Runtime supplies the actual plane span.
uniform float ocean_span = 0.0;
// Deterministic captures can freeze or step the entire spectrum.
uniform float ocean_time_override = -1.0;
varying vec3 world_position;

float ocean_time(){
    return (ocean_time_override >= 0.0 ? ocean_time_override : TIME) * clamp(wave_speed,0.0,5.0);
}

// Three directional gravity-wave bands (wavelengths about 22, 13 and 38 m).
// Return height and its exact horizontal derivatives. Phase is world anchored.
vec3 ocean_swell(vec2 p,float time){
    vec2 a=vec2(.97014,.24254),b=vec2(-.454,.891),c=vec2(.32,.9474);
    float u=dot(p,a)*.2856-time*1.674;
    float v=dot(p,b)*.4833-time*2.178+1.7;
    float w=dot(p,c)*.1653-time*1.273+3.1;
    float height=.48*sin(u)+.18*sin(v)+.22*sin(w);
    vec2 slope=.137088*a*cos(u)+.086994*b*cos(v)+.036366*c*cos(w);
    return vec3(height,slope);
}

// Map one uniform 128-interval PlaneMesh to a dense 192m square around
// the observer and a coarse outer ocean. The mapping is continuous, ends
// exactly at the original plane bounds, and keeps the same single draw.
float ocean_grid_axis(float value){
    float half_span=ocean_span*.5;
    float u=clamp(abs(value)/half_span,0.0,1.0);
    float inner=min(96.0,half_span*.75);
    float mapped=u<=.75 ? u*inner/.75 : mix(inner,half_span,(u-.75)*4.0);
    return sign(value)*mapped;
}

void vertex(){
    if(ocean_span>0.0){
        VERTEX.x=ocean_grid_axis(VERTEX.x);
        VERTEX.z=ocean_grid_axis(VERTEX.z);
    }
    // Keep the canonical sea-level position for cave exclusions and bathymetry.
    world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
    if(ocean_span>0.0 && wave_height>0.0){
        float edge=max(abs(VERTEX.x),abs(VERTEX.z));
        float altitude=abs(CAMERA_POSITION_WORLD.y-world_position.y);
        float fade=(1.0-smoothstep(62.0,94.0,edge))*(1.0-smoothstep(110.0,260.0,altitude));
        if(fade>0.0){
            VERTEX.y+=ocean_swell(world_position.xz,ocean_time()).x*clamp(wave_height,0.0,5.0)*fade;
        }
    }
}

// Two smaller, crossed capillary bands. Explicit footprint filtering keeps
// distant horizons from sparkling or producing repetitive pixel stripes.
vec2 ocean_ripple_slope(vec2 p,float time,float footprint){
    vec2 a=vec2(.61,.7924),b=vec2(-.89,.456);
    float u=dot(p,a)*3.7+time*3.0;
    float v=dot(p,b)*7.1-time*4.4+.55*sin(dot(p,a)*.37);
    return a*cos(u)*.095*(1.0-smoothstep(.22,.65,footprint))
          +b*cos(v)*.050*(1.0-smoothstep(.10,.33,footprint));
}

float ocean_footprint(vec2 p){
    return max(length(dFdx(p)),length(dFdy(p)));
}

// Far ocean is deliberately calm at pixel scale. Skip the wave spectrum
// completely when neither geometry-scale shading nor whitecaps can resolve.
vec3 ocean_fragment_swell(vec2 p,float time,float distance_to_eye,float footprint){
    if(wave_height<=0.0 || distance_to_eye>=3500.0 || footprint>=9.0)return vec3(0.0);
    return ocean_swell(p,time);
}

vec2 ocean_surface_slope(vec2 p,float time,vec3 swell,float distance_to_eye,float footprint){
    if(wave_height<=0.0 || distance_to_eye>=3500.0 || footprint>=9.0)return vec2(0.0);
    float far_fade=(1.0-smoothstep(600.0,3500.0,distance_to_eye))*(1.0-smoothstep(2.0,9.0,footprint));
    vec2 slope=swell.yz*far_fade;
    float near_fade=1.0-smoothstep(75.0,330.0,distance_to_eye);
    if(near_fade>0.0) slope+=ocean_ripple_slope(p,time,footprint)*near_fade;
    return slope*clamp(wave_height,0.0,5.0);
}

float ocean_whitecaps(vec2 p,vec3 swell,float time,float distance_to_eye,float footprint){
    float fade=(1.0-smoothstep(120.0,950.0,distance_to_eye))*(1.0-smoothstep(.6,3.0,footprint));
    if(fade<=0.0 || wave_height<=0.0)return 0.0;
    float crest=smoothstep(.52,.82,swell.x*min(wave_height,1.8));
    if(crest<=0.0)return 0.0;
    float breakup=smoothstep(-.15,.85,sin(dot(p,vec2(.81,-.57))*1.9+time*.8)+.55*sin(dot(p,vec2(.31,.95))*3.2-time*.35));
    return crest*breakup*fade*.45;
}

float ocean_fresnel(vec3 normal,vec3 view){
    float f=1.0-clamp(dot(normal,view),0.0,1.0);
    return f*f*f*f*f;
}
