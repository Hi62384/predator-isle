// Continuous finite-thickness cloud field with an analytic distant-deck
// approximation. No repeated 2D sheets at discrete heights, no hard
// horizon denominator clamp, and no screen-space light-ray curtains.
// Distances are expressed in units of nominal cloud-base altitude.
float solar_visibility(vec3 sun_dir, vec4 weather) {
    return smoothstep(-0.02, 0.015, sun_dir.y) *
        (1.0 - smoothstep(0.72, 1.0, weather.x) * 0.92);
}

vec3 solar_glow(vec3 dir, vec3 sun_dir, vec4 weather) {
    float a = max(dot(dir, sun_dir), 0.0);
    return solar_visibility(sun_dir, weather) *
        (vec3(1.0, 0.87, 0.69) * pow(a, 1050.0) * 0.30 +
         vec3(0.20, 0.17, 0.13) * pow(a, 95.0) * 0.65);
}

vec3 solar_disk(vec3 dir, vec3 sun_dir, vec4 weather) {
    float a = dot(dir, sun_dir);
    // About 2.0 degrees apparent diameter, with a feathered edge.
    float disk = smoothstep(0.999790, 0.999855, a);
    return vec3(7.0, 6.5, 5.5) * disk * solar_visibility(sun_dir, weather);
}

vec3 diffuse_sky_shoulder(vec3 color) {
    float peak = max(color.r, max(color.g, color.b));
    if (peak <= 0.53) return color;
    float mapped = 0.53 + 0.17 * (1.0 - exp(-(peak - 0.53) / 0.17));
    return color * (mapped / peak);
}

// All drift multipliers are integers so the shared wind clock can wrap
// at an entire texture period without any motion discontinuity.
float weather_mass(vec2 position, float lod) {
    vec2 uv = position * 0.091 + predator_sky_drift;
    float macro = textureLod(cloud_noise, uv, lod).r;
    float breakup = textureLod(cloud_noise, position * 0.035 +
        predator_sky_drift + vec2(0.37, 0.68), lod).r;
    return macro * 0.83 + breakup * 0.17;
}

float threshold_for(float coverage) {
    return mix(0.77, 0.29, pow(clamp(coverage, 0.0, 1.0), 0.88));
}

float density_at(vec3 p, float threshold, float lod) {
    // A true three-dimensional trilinear noise volume gives independent
    // billows at different heights and along the view ray.
    float h = (p.y - 1.0) / 0.48;
    if (h <= 0.0 || h >= 1.0) return 0.0;
    float macro = weather_mass(p.xz, lod);
    float top = clamp(0.45 + (macro - threshold) * 3.2, 0.26, 1.0);
    float profile = smoothstep(0.0, 0.14, h) *
        (1.0 - smoothstep(top * 0.64, top, h));
    if (profile <= 0.001 || macro < threshold - 0.13) return 0.0;
    vec3 uvw = vec3(p.xz * 0.34 + predator_sky_drift * 2.0,
        0.17 + h * 0.55);
    float billow = textureLod(cloud_volume, uvw, 0.0).r;
    float edge = 0.11 * (billow - 0.5);
    float mass = macro + edge - 0.09 * h * h;
    return smoothstep(threshold - 0.055, threshold + 0.095, mass) * profile;
}

// A prefiltered column opacity is the distant representation of the
// same weather field. Its bounded smooth projection approaches a finite
// radius rather than ever producing a strip of constant clamped UVs.
float column_opacity(vec2 position, float threshold, float lod, float thickness) {
    float mass = weather_mass(position, lod);
    return (1.0 - exp(-smoothstep(threshold - 0.04, threshold + 0.12, mass)
        * thickness * 3.4));
}

vec3 cloud_color(float illumination, float density, float alignment, float storm,
    float day, float twilight) {
    vec3 shadow = mix(vec3(0.085, 0.126, 0.192), vec3(0.105, 0.123, 0.15), storm);
    vec3 lit = mix(vec3(0.73, 0.72, 0.69), vec3(0.42, 0.46, 0.51), storm);
    vec3 color = mix(shadow, lit, clamp(illumination, 0.0, 1.0));
    // Silver linings confined to the sun-facing translucent cloud edge.
    float edge = smoothstep(0.0, 0.16, density) *
        (1.0 - smoothstep(0.19, 0.63, density));
    color += vec3(0.37, 0.31, 0.23) * edge * illumination *
        pow(alignment, 18.0) * (1.0 - storm);
    color = mix(vec3(0.006, 0.011, 0.021) +
        vec3(0.021, 0.030, 0.051) * illumination, color, day);
    return mix(color, vec3(0.39, 0.17, 0.095) *
        (0.35 + 0.65 * illumination), twilight * 0.72);
}

// Return premultiplied scattered radiance + remaining transmittance.
vec4 distant_clouds(vec2 slope, float lod, float threshold, vec4 weather,
    vec3 light_dir, float alignment, float storm, float day, float twilight) {
    vec2 p = slope * 1.20;
    float opacity = column_opacity(p, threshold, lod, weather.z);
    float facing = column_opacity(p + light_dir.xz * 0.35, threshold, lod, weather.z);
    float illumination = clamp(0.66 - opacity * 0.30 + (opacity - facing) * 0.65, 0.0, 1.0);
    vec3 color = cloud_color(illumination, opacity, alignment, storm, day, twilight);
    return vec4(color * weather.w * opacity, 1.0 - opacity);
}

vec4 volume_clouds(vec3 dir, float lod, float threshold, vec4 weather,
    vec3 light_dir, float alignment, float storm, float day, float twilight, float quality) {
    float start = 1.0 / dir.y;
    float end = 1.48 / dir.y;
    // Only used at elevations where these step lengths resolve the density
    // field; distant pixels never use these discrete integration samples.
    int steps = quality < 1.5 ? 12 : 18;
    float ds = (end - start) / float(steps);
    // Smooth, direction-stable quadrature offset, not per-pixel grain
    // or a time-varying random number that flickers while moving.
    float phase = 0.25 + 0.50 * textureLod(cloud_noise,
        dir.xz * 0.21 + vec2(0.41, 0.13), 1.0).r;
    vec3 accumulated = vec3(0.0);
    float transmittance = 1.0;
    for (int i = 0; i < 18; i++) {
        if (i >= steps || transmittance < 0.018) break;
        vec3 p = dir * (start + (float(i) + phase) * ds);
        float density = density_at(p, threshold, lod);
        if (density <= 0.003) continue;
        float shadow = density_at(p + light_dir * 0.17, threshold, lod);
        if (quality >= 1.5) {
            shadow = shadow * 0.65 + density_at(p + light_dir * 0.32,
                threshold, lod) * 0.35;
        }
        float height = (p.y - 1.0) / 0.48;
        float illumination = clamp(0.17 + 0.64 * exp(-shadow * 2.7) +
            height * 0.13 - density * 0.11, 0.0, 1.0);
        vec3 color = cloud_color(illumination, density, alignment, storm, day, twilight);
        float alpha = 1.0 - exp(-density * weather.z * 6.6 * ds);
        accumulated += transmittance * alpha * color * weather.w;
        transmittance *= 1.0 - alpha;
    }
    return vec4(accumulated, transmittance);
}

float shaft_visibility(vec2 slope, vec2 solar_slope, float threshold, float thickness, float quality) {
    float light = 0.0;
    int taps = quality >= 1.5 ? 8 : 6;
    for (int i = 0; i < 8; i++) {
        if (i >= taps) break;
        float h = (float(i) + 0.5) / float(taps);
        vec2 shadow_point = mix(solar_slope, slope, h) * 1.20;
        // Large soft occluders only: high-frequency noise here creates
        // artificial narrow light bars rather than broad crepuscular rays.
        light += 1.0 - column_opacity(shadow_point, threshold, 2.2, thickness);
    }
    return light / float(taps);
}

vec3 predator_clouds(vec3 air, vec3 dir, vec4 weather, vec3 sun_dir, float quality) {
    vec3 direct_sun = solar_disk(dir, sun_dir, weather);
    air += solar_glow(dir, sun_dir, weather);
    if (weather.x <= 0.001 || dir.y <= 0.002)
        return diffuse_sky_shoulder(air) + direct_sun;

    float elevation = dir.y;
    float horizon = smoothstep(0.018, 0.19, elevation);
    float lod = mix(4.0, 0.0, smoothstep(0.06, 0.36, elevation));
    // Smooth Earth-curvature-inspired bounded projection; no max(y,...)
    // plateau or angular derivative discontinuity at the horizon.
    vec2 slope = dir.xz / sqrt(elevation * elevation + 0.0036);
    float threshold = threshold_for(weather.x);
    float storm = smoothstep(0.65, 0.98, weather.x);
    float day = smoothstep(-0.18, 0.20, sun_dir.y);
    float twilight = (1.0 - smoothstep(0.02, 0.35, sun_dir.y)) *
        smoothstep(-0.22, -0.02, sun_dir.y);
    float alignment = max(dot(dir, sun_dir), 0.0);
    vec3 light_dir = sun_dir.y >= 0.0 ? sun_dir : -sun_dir;
    float cirrus_transmittance = 1.0;

    // Thin ice clouds have separate, gently stretched coverage and
    // fade well before the horizon; they never duplicate the cumulus deck.
    if (quality >= 0.5) {
        vec2 uv = slope * vec2(0.049, 0.16) + predator_sky_drift * 2.0 + vec2(0.57, 0.19);
        float wisps = textureLod(cloud_noise, uv, lod + 0.7).r;
        float filament = textureLod(cloud_noise, uv * 3.0 + vec2(0.21, 0.57), lod + 1.0).r;
        float cirrus = smoothstep(0.53, 0.81, wisps * 0.79 + filament * 0.21) *
            min(weather.x * 2.2, 1.0) * (1.0 - weather.z * 0.72) *
            smoothstep(0.12, 0.32, elevation) * 0.62;
        vec3 ice = mix(vec3(0.012, 0.018, 0.034), vec3(0.64, 0.70, 0.79), day);
        ice = mix(ice, vec3(0.52, 0.27, 0.18), twilight);
        air = mix(air, ice * weather.w, cirrus);
        cirrus_transmittance -= cirrus;
    }

    float volume_weight = quality >= 0.5 ? smoothstep(0.24, 0.43, elevation) : 0.0;
    vec4 clouds = vec4(0.0, 0.0, 0.0, 1.0);
    if (volume_weight < 0.999) {
        clouds = distant_clouds(slope, lod, threshold, weather, light_dir,
            alignment, storm, day, twilight);
    }
    if (volume_weight > 0.001) {
        vec4 near_clouds = volume_clouds(dir, lod, threshold, weather,
            light_dir, alignment, storm, day, twilight, quality);
        clouds = mix(clouds, near_clouds, volume_weight);
    }
    // Strong atmospheric perspective: no near-horizon stacked silhouettes
    // and no fixed seam when looking horizontally or flying high.
    float cloud_visibility = horizon * mix(0.76, 1.0, smoothstep(0.10, 0.40, elevation));
    vec3 result = mix(air, air * clouds.a + clouds.rgb, cloud_visibility);
    float transmittance = mix(1.0, clouds.a, cloud_visibility);

    // Broad crepuscular scattering only near a partially obscured sun.
    // No shafts at <= 0.12 elevation, where the previous shader produced
    // a conspicuous continuous curtain. The same weather field casts them.
    if (sky_cloud_shafts && quality >= 0.5 && sun_dir.y > 0.05 &&
        elevation > 0.12 && alignment > 0.60 && weather.z > 0.32) {
        vec2 solar_slope = sun_dir.xz / sqrt(sun_dir.y * sun_dir.y + 0.0036);
        float sun_occlusion = column_opacity(solar_slope * 1.20, threshold, 1.2, weather.z);
        float local_occlusion = column_opacity(slope * 1.20, threshold, 1.8, weather.z);
        float contrast = shaft_visibility(slope, solar_slope, threshold, weather.z, quality);
        float proximity = smoothstep(0.03, 0.27, max(sun_occlusion, local_occlusion));
        float envelope = smoothstep(0.12, 0.30, elevation) *
            pow(alignment, 7.0) * smoothstep(0.60, 0.82, alignment) *
            proximity * (1.0 - storm) * smoothstep(0.15, 0.40, weather.x) * day;
        result *= 1.0 - (1.0 - contrast) * envelope * 0.14;
        result += vec3(0.29, 0.27, 0.23) * contrast * envelope *
            mix(0.25, 1.0, transmittance);
    }
    return diffuse_sky_shoulder(result) + direct_sun * transmittance * cirrus_transmittance;
}
