shader_type sky;
render_mode disable_fog;

// The main world owns these cheap global parameters. They affect only the
// background branch; the reflection branch uses its own slowly updated uniform.
// Never read TIME, POSITION or LIGHT0_* here: those invalidate sky radiance.
global uniform vec4 predator_sky_weather; // coverage, haze, low-cloud density, brightness
global uniform vec2 predator_sky_drift;
global uniform vec3 predator_sky_sun;
global uniform vec4 predator_meteor_head;
global uniform vec4 predator_meteor_tail;
global uniform float predator_sky_quality; // 0 economy, 1 balanced, 2 detailed
uniform vec4 radiance_weather = vec4(0.32, 0.2, 0.78, 1.0);
uniform vec3 sun_direction = vec3(-0.2890356, 0.7880107, 0.5435968);
uniform sampler2D cloud_noise : repeat_enable, filter_linear_mipmap, hint_default_black;

vec3 air_color(vec3 dir, vec4 weather, vec3 sun_dir) {
    float elevation = clamp(dir.y, 0.0, 1.0);
    float haze = weather.y;
    // A compact Rayleigh/Mie-inspired fit: saturated blue overhead, warmer
    // scattering near the sun, desaturated blue-gray at the distant horizon.
    vec3 zenith = mix(vec3(0.045, 0.165, 0.405), vec3(0.125, 0.225, 0.325), haze);
    vec3 horizon = mix(vec3(0.405, 0.545, 0.685), vec3(0.36, 0.42, 0.48), haze);
    vec3 air = mix(zenith, horizon, pow(1.0 - elevation, 3.8));
    float sun_dot = max(dot(dir, sun_dir), 0.0);
    float scatter = pow(sun_dot, 12.0) * 0.055 + pow(sun_dot, 96.0) * 0.17;
    air += vec3(1.0, 0.83, 0.59) * scatter * (1.0 - weather.x * 0.79);
    // Blend below the horizon instead of extending the cloud plane under it.
    air = mix(vec3(0.21, 0.265, 0.31), air, smoothstep(-0.20, -0.015, dir.y));
    float daylight = smoothstep(-0.19, 0.22, sun_dir.y);
    float sunset = (1.0 - smoothstep(0.02, 0.34, sun_dir.y)) * smoothstep(-0.23, -0.02, sun_dir.y);
    float horizon_glow = pow(1.0 - elevation, 5.0) * (0.24 + 0.76 * pow(sun_dot, 5.0));
    air = mix(air, vec3(0.52, 0.16, 0.055), sunset * horizon_glow * 0.85);
    air += vec3(0.36, 0.09, 0.025) * sunset * pow(sun_dot, 20.0);
    vec3 night = mix(vec3(0.0017, 0.0032, 0.009), vec3(0.012, 0.022, 0.045),
        pow(1.0 - elevation, 4.0));
    night += vec3(0.012, 0.019, 0.035) * pow(max(dot(dir, -sun_dir), 0.0), 24.0);
    return mix(night, air * weather.w, daylight);
}

vec3 cloud_layer(vec3 air, vec3 dir, vec4 weather, vec3 sun_dir) {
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
    float detail = broad;
    if (predator_sky_quality >= 0.5) {
        detail = texture(cloud_noise, uv * 3.0 + vec2(0.31, 0.67)).r;
    }
    float edge_noise = broad * 0.79 + detail * 0.21;
    if (predator_sky_quality >= 1.5) {
        float fine = texture(cloud_noise, uv * 6.0 + vec2(0.72, 0.43)).r;
        edge_noise = edge_noise * 0.92 + fine * 0.08;
    }
    float threshold = mix(0.83, 0.19, coverage);
    float density = smoothstep(threshold - 0.045, threshold + 0.105, edge_noise);
    float horizon_fade = smoothstep(0.018, 0.15, dir.y);

    // A higher, wind-stretched wispy layer. Low-density presets emphasize
    // this layer, thick cumulus presets emphasize the rounded lower deck.
    vec2 high_uv = plane * vec2(0.082, 0.29) + predator_sky_drift * 2.0 + vec2(0.57, 0.19);
    float high = 0.0;
    if (predator_sky_quality >= 0.5) { high = texture(cloud_noise, high_uv).r; }
    float cirrus = smoothstep(0.54, 0.79, high) * min(coverage * 2.2, 1.0);
    cirrus *= (1.0 - weather.z * 0.70) * horizon_fade * 0.48;
    float day = smoothstep(-0.18, 0.20, sun_dir.y);
    float twilight = (1.0 - smoothstep(0.02, 0.35, sun_dir.y)) * smoothstep(-0.22, -0.02, sun_dir.y);
    vec3 cirrus_color = mix(vec3(0.012, 0.018, 0.034), vec3(0.70, 0.77, 0.84) * weather.w, day);
    cirrus_color = mix(cirrus_color, vec3(0.55, 0.25, 0.16), twilight * 0.7);
    vec3 result = mix(air, cirrus_color, cirrus);

    // Approximate self-shadowing by looking a little toward the sun in the
    // same density field; darker cores and pale illuminated billowing edges.
    vec3 illuminant = sun_dir.y >= 0.0 ? sun_dir : -sun_dir;
    float toward_sun = broad;
    if (predator_sky_quality >= 0.5) { toward_sun = texture(cloud_noise, uv + illuminant.xz * 0.035).r; }
    float facing = clamp(0.56 + (broad - toward_sun) * 4.0 + (1.0 - density) * 0.24, 0.0, 1.0);
    float storm = smoothstep(0.58, 0.98, coverage);
    vec3 underside = mix(vec3(0.29, 0.36, 0.45), vec3(0.19, 0.23, 0.29), storm);
    vec3 rim = mix(vec3(0.85, 0.87, 0.89), vec3(0.49, 0.54, 0.59), storm);
    vec3 cloud = mix(underside, rim, facing);
    float silver = pow(max(dot(dir, illuminant), 0.0), 24.0);
    cloud += vec3(0.17, 0.13, 0.09) * silver * (1.0 - density) * (1.0 - storm);
    cloud = mix(vec3(0.008, 0.013, 0.025) + vec3(0.022, 0.031, 0.052) * facing, cloud, day);
    cloud = mix(cloud, vec3(0.43, 0.19, 0.11) * (0.4 + 0.6 * facing), twilight * 0.75);
    cloud = mix(cloud, air, (1.0 - horizon_fade) * 0.75);
    float opacity = density * weather.z * horizon_fade;
    return mix(result, cloud * weather.w, opacity);
}

// Cube-face projection keeps the stellar distribution free of polar pinching.
// One stable hash per cell, no star meshes or particle emitters.
vec3 star_hash(vec2 p, float face) {
    vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.11369, 0.13787) + face * 0.173);
    q += dot(q, q.yzx + 19.19);
    return fract((q.xxy + q.yzz) * q.zyx);
}

vec3 stars(vec3 dir, vec3 sun_dir) {
    // Rotate the entire sky about the same tilted celestial pole as the sun.
    vec3 axis = normalize(vec3(0.0, -0.475, 0.88));
    float c = sun_dir.x;
    float s = dot(sun_dir, normalize(vec3(0.0, 0.88, 0.475)));
    vec3 p = dir * c - cross(axis, dir) * s + axis * dot(axis, dir) * (1.0 - c);
    vec3 a = abs(p);
    vec2 uv;
    float face;
    if (a.x >= a.y && a.x >= a.z) {
        uv = p.zy / a.x;
        face = p.x > 0.0 ? 0.0 : 1.0;
    } else if (a.y >= a.z) {
        uv = p.xz / a.y;
        face = p.y > 0.0 ? 2.0 : 3.0;
    } else {
        uv = p.xy / a.z;
        face = p.z > 0.0 ? 4.0 : 5.0;
    }
    vec2 grid = (uv * 0.5 + 0.5) * 112.0;
    vec3 h = star_hash(floor(grid), face);
    float chance = predator_sky_quality < 0.5 ? 0.016 : (predator_sky_quality < 1.5 ? 0.042 : 0.065);
    vec3 result = vec3(0.0);
    if (h.z < chance) {
        vec2 offset = 0.23 + h.xy * 0.54;
        float bright = fract(h.x * 31.17 + h.y * 17.32);
        float radius = mix(0.065, 0.18, pow(bright, 5.0));
        float star = 1.0 - smoothstep(radius * 0.25, radius + 0.04, length(fract(grid) - offset));
        vec3 tint = mix(vec3(0.61, 0.76, 1.0), vec3(1.0, 0.83, 0.65), h.y);
        result = tint * star * (0.18 + 1.6 * pow(bright, 4.0));
    }
    if (predator_sky_quality >= 0.5) {
        // Broad faint galactic dust, with an irregular soft band.
        float band = exp(-pow(abs(dot(p, normalize(vec3(0.43, 0.79, 0.44)))) * 8.0, 2.0));
        if (band > 0.015) {
            float dust = texture(cloud_noise, p.xz * 0.8 + p.y * vec2(0.4, -0.3)).r;
            if (predator_sky_quality >= 1.5) {
                dust *= 0.6 + texture(cloud_noise, p.xz * 2.5 + p.y * vec2(-0.7, 0.9)).r;
            }
            result += vec3(0.007, 0.010, 0.019) * band * (0.35 + dust);
        }
    }
    return result;
}

vec3 moon_color(vec3 dir, vec3 moon_dir) {
    float md = max(dot(dir, moon_dir), 0.0);
    float disk = smoothstep(0.999966, 0.999979, md);
    vec3 result = vec3(0.12, 0.18, 0.32) * pow(md, 800.0);
    if (disk > 0.0) {
        vec3 east = normalize(cross(vec3(0.0, 1.0, 0.0), moon_dir));
        vec3 north = cross(moon_dir, east);
        vec2 uv = vec2(dot(dir, east), dot(dir, north)) / 0.00825;
        float sphere = sqrt(max(0.0, 1.0 - dot(uv, uv)));
        float phase = smoothstep(-0.07, 0.09, sphere * 0.78 + uv.x * 0.63);
        float maria = texture(cloud_noise, uv * 0.67 + vec2(0.3, 0.5)).r;
        result += disk * vec3(1.1, 1.19, 1.28) * (0.14 + 0.86 * phase) * (0.65 + 0.35 * maria);
    }
    return result;
}

vec3 meteor_color(vec3 dir) {
    if (predator_meteor_head.w <= 0.0) { return vec3(0.0); }
    vec3 head = predator_meteor_head.xyz;
    vec3 tangent = predator_meteor_tail.xyz;
    float along = -dot(dir, tangent);
    if (dot(dir, head) < 0.98 || along < -0.003 || along > predator_meteor_tail.w) { return vec3(0.0); }
    float cross_track = abs(dot(dir, cross(head, tangent)));
    float tail = clamp(1.0 - max(along, 0.0) / max(predator_meteor_tail.w, 0.001), 0.0, 1.0);
    float core = (1.0 - smoothstep(0.00045, 0.0019, cross_track)) * tail * tail;
    float glow = (1.0 - smoothstep(0.001, 0.004, cross_track)) * tail * 0.16;
    return vec3(1.55, 1.82, 2.1) * (core + glow) * predator_meteor_head.w;
}

// The lighting model above is linear. GLES3 sky.glsl converts its material
// output from sRGB to linear before tone mapping, unlike the RD sky path.
// Encode only for that renderer. The engine uses a cubic approximation to
// decode sRGB, so use a square-root approximation near black where the
// standard sRGB toe would crush the darkest colors a second time.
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
        // Incremental low-frequency lighting only; no animated global state.
        vec3 air = air_color(EYEDIR, radiance_weather, sun_direction);
        float daylight = smoothstep(-0.19, 0.22, sun_direction.y);
        vec3 overcast = mix(vec3(0.009, 0.014, 0.028), vec3(0.33, 0.39, 0.46) * radiance_weather.w, daylight);
        COLOR = sky_output(mix(air, overcast, radiance_weather.x * radiance_weather.z *
            smoothstep(-0.08, 0.25, EYEDIR.y) * 0.72));
    } else {
        vec4 weather = predator_sky_weather;
        vec3 sun_dir = normalize(predator_sky_sun);
        vec3 air = air_color(EYEDIR, weather, sun_dir);
        float solar = smoothstep(0.999983, 0.999991, dot(EYEDIR, sun_dir));
        float visibility = 1.0 - weather.x * 0.92;
        air += vec3(7.0, 5.8, 4.0) * solar * visibility * visibility * smoothstep(-0.02, 0.015, sun_dir.y);
        float darkness = 1.0 - smoothstep(-0.19, -0.045, sun_dir.y);
        if (darkness > 0.001 && EYEDIR.y > 0.0) {
            float fade = smoothstep(0.0, 0.18, EYEDIR.y);
            float cloud_dimming = 1.0 - smoothstep(0.55, 1.0, weather.x) * 0.90;
            float moon_glare = 1.0 - 0.75 * pow(max(dot(EYEDIR, -sun_dir), 0.0), 48.0);
            air += (stars(EYEDIR, sun_dir) * moon_glare + meteor_color(EYEDIR)) * darkness * fade * cloud_dimming;
            air += moon_color(EYEDIR, -sun_dir) * darkness * fade * cloud_dimming;
        }
        COLOR = sky_output(cloud_layer(air, EYEDIR, weather, sun_dir));
    }
}
