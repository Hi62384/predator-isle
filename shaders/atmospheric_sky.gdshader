shader_type sky;
render_mode disable_fog;

// The main world owns these cheap global parameters. They affect only the
// background branch; the reflection branch uses its own slowly updated uniform.
// Never read TIME, POSITION or LIGHT0_* here: those invalidate sky radiance.
global uniform vec4 predator_sky_weather; // coverage, haze, low-cloud density, brightness
global uniform vec2 predator_sky_drift;
uniform vec4 radiance_weather = vec4(0.32, 0.2, 0.78, 1.0);
uniform vec3 sun_direction = vec3(-0.2890356, 0.7880107, 0.5435968);
uniform sampler2D cloud_noise : repeat_enable, filter_linear_mipmap, hint_default_black;

vec3 air_color(vec3 dir, vec4 weather) {
    float elevation = clamp(dir.y, 0.0, 1.0);
    float haze = weather.y;
    // A compact Rayleigh/Mie-inspired fit: saturated blue overhead, warmer
    // scattering near the sun, desaturated blue-gray at the distant horizon.
    vec3 zenith = mix(vec3(0.045, 0.165, 0.405), vec3(0.125, 0.225, 0.325), haze);
    vec3 horizon = mix(vec3(0.405, 0.545, 0.685), vec3(0.36, 0.42, 0.48), haze);
    vec3 air = mix(zenith, horizon, pow(1.0 - elevation, 3.8));
    float sun_dot = max(dot(dir, sun_direction), 0.0);
    float scatter = pow(sun_dot, 12.0) * 0.055 + pow(sun_dot, 96.0) * 0.17;
    air += vec3(1.0, 0.83, 0.59) * scatter * (1.0 - weather.x * 0.79);
    // Blend below the horizon instead of extending the cloud plane under it.
    air = mix(vec3(0.21, 0.265, 0.31), air, smoothstep(-0.20, -0.015, dir.y));
    return air * weather.w;
}

vec3 cloud_layer(vec3 air, vec3 dir, vec4 weather) {
    float coverage = weather.x;
    if (coverage <= 0.001 || dir.y <= 0.015) {
        return air;
    }
    // Dome projection with a bounded denominator (no horizon singularity).
    // Four filtered reads from one small tileable texture, no raymarch/loops,
    // no screen/depth sampling and no extra full-screen cloud pass.
    vec2 plane = dir.xz / (0.24 + dir.y);
    vec2 uv = plane * 0.175 + predator_sky_drift;
    float broad = texture(cloud_noise, uv).r;
    float detail = texture(cloud_noise, uv * 3.0 + vec2(0.31, 0.67)).r;
    float edge_noise = broad * 0.79 + detail * 0.21;
    float threshold = mix(0.83, 0.19, coverage);
    float density = smoothstep(threshold - 0.045, threshold + 0.105, edge_noise);
    float horizon_fade = smoothstep(0.018, 0.15, dir.y);

    // A higher, wind-stretched wispy layer. Low-density presets emphasize
    // this layer, thick cumulus presets emphasize the rounded lower deck.
    vec2 high_uv = plane * vec2(0.082, 0.29) + predator_sky_drift * 2.0 + vec2(0.57, 0.19);
    float high = texture(cloud_noise, high_uv).r;
    float cirrus = smoothstep(0.54, 0.79, high) * min(coverage * 2.2, 1.0);
    cirrus *= (1.0 - weather.z * 0.70) * horizon_fade * 0.48;
    vec3 result = mix(air, vec3(0.70, 0.77, 0.84) * weather.w, cirrus);

    // Approximate self-shadowing by looking a little toward the sun in the
    // same density field; darker cores and pale illuminated billowing edges.
    float toward_sun = texture(cloud_noise, uv + sun_direction.xz * 0.035).r;
    float facing = clamp(0.56 + (broad - toward_sun) * 4.0 + (1.0 - density) * 0.24, 0.0, 1.0);
    float storm = smoothstep(0.58, 0.98, coverage);
    vec3 underside = mix(vec3(0.29, 0.36, 0.45), vec3(0.19, 0.23, 0.29), storm);
    vec3 rim = mix(vec3(0.85, 0.87, 0.89), vec3(0.49, 0.54, 0.59), storm);
    vec3 cloud = mix(underside, rim, facing);
    float silver = pow(max(dot(dir, sun_direction), 0.0), 24.0);
    cloud += vec3(0.17, 0.13, 0.09) * silver * (1.0 - density) * (1.0 - storm);
    cloud = mix(cloud, air, (1.0 - horizon_fade) * 0.75);
    float opacity = density * weather.z * horizon_fade;
    return mix(result, cloud * weather.w, opacity);
}

void sky() {
    if (AT_CUBEMAP_PASS) {
        // Low-frequency reflection/ambient approximation. No cloud texture
        // reads, moving wind, tiny HDR disk, or view-dependent calculations.
        vec3 air = air_color(EYEDIR, radiance_weather);
        vec3 overcast = vec3(0.33, 0.39, 0.46) * radiance_weather.w;
        COLOR = mix(air, overcast, radiance_weather.x * radiance_weather.z *
            smoothstep(-0.08, 0.25, EYEDIR.y) * 0.72);
    } else {
        vec4 weather = predator_sky_weather;
        vec3 air = air_color(EYEDIR, weather);
        // Approximately 0.53-degree solar diameter, with a narrow soft edge.
        float solar = smoothstep(0.999983, 0.999991, dot(EYEDIR, sun_direction));
        float visibility = 1.0 - weather.x * 0.92;
        air += vec3(7.0, 5.8, 4.0) * solar * visibility * visibility;
        COLOR = cloud_layer(air, EYEDIR, weather);
    }
}
