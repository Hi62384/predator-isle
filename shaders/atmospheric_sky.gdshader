shader_type sky;
render_mode disable_fog;

// Wind and visible weather are global: cubemap updates remain throttled
// by WorldWeather and never evaluate the expensive background cloud path.
global uniform vec4 predator_sky_weather;
global uniform vec2 predator_sky_drift;
uniform vec4 radiance_weather = vec4(0.32, 0.2, 0.78, 1.0);
uniform vec3 sun_direction = vec3(-0.2890356, 0.7880107, 0.5435968);
uniform bool sky_cloud_shafts = true;
uniform sampler2D cloud_noise : repeat_enable, filter_linear_mipmap, hint_default_black;
uniform sampler3D cloud_volume : repeat_enable, filter_linear;

#include "res://shaders/predator_daylight_clouds.gdshaderinc"

vec3 air_color(vec3 dir, vec4 weather) {
    float elevation = clamp(dir.y, 0.0, 1.0);
    float haze = weather.y;
    vec3 zenith = mix(vec3(0.025, 0.084, 0.245), vec3(0.095, 0.16, 0.26), haze);
    vec3 horizon = mix(vec3(0.32, 0.43, 0.55), vec3(0.29, 0.35, 0.42), haze);
    vec3 air = mix(zenith, horizon, exp(-elevation * 5.2));
    float alignment = max(dot(dir, sun_direction), 0.0);
    air += vec3(0.94, 0.86, 0.73) *
        (pow(alignment, 12.0) * 0.045 + pow(alignment, 90.0) * 0.10) *
        (1.0 - weather.x * 0.7);
    air = mix(vec3(0.21, 0.265, 0.31), air, smoothstep(-0.20, -0.015, dir.y));
    return air * weather.w;
}

// Keep the same linear lighting model on GLES3 and RenderingDevice.
vec3 sky_output(vec3 linear_color) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 c = max(linear_color, vec3(0.0));
    vec3 encoded = max(vec3(1.055) * pow(c, vec3(0.416666667)) - vec3(0.055), vec3(0.0));
    return mix(sqrt(c), encoded, smoothstep(vec3(0.01), vec3(0.06), c));
#else
    return linear_color;
#endif
}

void sky() {
    if (AT_CUBEMAP_PASS) {
        vec3 air = air_color(EYEDIR, radiance_weather);
        vec3 overcast = vec3(0.33, 0.39, 0.46) * radiance_weather.w;
        COLOR = sky_output(mix(air, overcast, radiance_weather.x * radiance_weather.z *
            smoothstep(-0.08, 0.25, EYEDIR.y) * 0.72));
    } else {
        vec4 weather = predator_sky_weather;
        vec3 air = air_color(EYEDIR, weather);
        COLOR = sky_output(predator_clouds(air, EYEDIR, weather, sun_direction, 1.0));
    }
}
