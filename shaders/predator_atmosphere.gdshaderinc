// Spherical 100 km atmosphere. Lookup axes match the offline bake:
// angular view and sun elevation (quadratic toward horizon), relative
// azimuth cosine, and altitude (quadratic 0..16 km).
uniform sampler2D atmosphere_transmittance : filter_linear, repeat_disable;
uniform sampler2D atmosphere_rayleigh : filter_linear, repeat_disable;
uniform sampler2D atmosphere_mie : filter_linear, repeat_disable;
global uniform vec3 predator_sky_camera;

float atmosphere_angle_coord(float mu) {
    float angle = asin(clamp(mu,-1.0,1.0)) / 1.57079632679;
    return 0.5 + 0.5 * sign(angle) * sqrt(abs(angle));
}

vec3 atmosphere_transmission(float km, float mu) {
    vec2 p = vec2(atmosphere_angle_coord(mu)*127.0+0.5,
        sqrt(clamp(km/100.0,0.0,1.0))*47.0+0.5);
    vec3 encoded = textureLod(atmosphere_transmittance,p/vec2(128.0,48.0),0.0).rgb;
    return encoded*encoded;
}

vec2 atmosphere_atlas_uv(float view_u,float sun_u,float az,float altitude) {
    return vec2(view_u*47.0+0.5,
        (altitude*6.0+az)*24.0+sun_u*23.0+0.5) / vec2(48.0,576.0);
}

vec3 scattering_lut(sampler2D lut,float view_u,float sun_u,float az,float altitude,float scale) {
    float a0=floor(az),a1=min(a0+1.0,5.0),h0=floor(altitude),h1=min(h0+1.0,3.0);
    vec3 c00=textureLod(lut,atmosphere_atlas_uv(view_u,sun_u,a0,h0),0.0).rgb;
    vec3 c10=textureLod(lut,atmosphere_atlas_uv(view_u,sun_u,a1,h0),0.0).rgb;
    vec3 c01=textureLod(lut,atmosphere_atlas_uv(view_u,sun_u,a0,h1),0.0).rgb;
    vec3 c11=textureLod(lut,atmosphere_atlas_uv(view_u,sun_u,a1,h1),0.0).rgb;
    return mix(mix(c00*c00,c10*c10,fract(az)),mix(c01*c01,c11*c11,fract(az)),fract(altitude))*scale;
}

vec3 physical_atmosphere(vec3 dir,vec3 sun_dir,float km,float haze) {
    float view_u=atmosphere_angle_coord(dir.y),sun_u=atmosphere_angle_coord(sun_dir.y);
    float azimuth=dot(dir.xz,sun_dir.xz)/max(length(dir.xz)*length(sun_dir.xz),0.0001);
    float az=(clamp(azimuth,-1.0,1.0)*0.5+0.5)*5.0;
    float altitude=sqrt(clamp(km/16.0,0.0,1.0))*3.0;
    float mu=clamp(dot(dir,sun_dir),-1.0,1.0);
    float phase_r=0.75*(1.0+mu*mu);
    float g=0.76;
    float phase_m=(1.0-g*g)/pow(max(1.0+g*g-2.0*g*mu,0.03),1.5);
    vec3 ray=scattering_lut(atmosphere_rayleigh,view_u,sun_u,az,altitude,1.5)*phase_r;
    vec3 mie=scattering_lut(atmosphere_mie,view_u,sun_u,az,altitude,0.5)*phase_m;
    return ray*(1.0-0.12*haze)+mie*(0.78+1.1*haze);
}
