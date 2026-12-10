// Shared daylight cloud model. Coordinates are in normalized cloud-deck units;
// the same advected field drives the silhouettes, sunlight and atmospheric shafts.
// No screen-space pass, geometry, 3D texture allocation or per-chunk work.
float cloud_field(vec2 uv, float lod, float detail_weight) {
    float broad = textureLod(cloud_noise, uv, lod).r;
    if (detail_weight <= 0.0) return broad;
    float billows = textureLod(cloud_noise, uv * 3.0 + vec2(0.31, 0.67), lod).r;
    return mix(broad, billows, detail_weight);
}

float solar_visibility(vec3 sun_dir, vec4 weather) {
    return smoothstep(-0.02, 0.015, sun_dir.y) *
        (1.0 - smoothstep(0.65, 1.0, weather.x) * 0.85);
}

vec3 solar_glow(vec3 dir, vec3 sun_dir, vec4 weather) {
    float alignment = max(dot(dir, sun_dir), 0.0);
    float inner = pow(alignment, 1600.0);
    float corona = pow(alignment, 175.0);
    return solar_visibility(sun_dir, weather) *
        (vec3(1.0, 0.84, 0.64) * inner * 0.24 +
         vec3(0.24, 0.20, 0.14) * corona * 0.8);
}

vec3 solar_disk(vec3 dir, vec3 sun_dir, vec4 weather) {
    // The disk is the only deliberately HDR-white part of the sky.
    float alignment = max(dot(dir, sun_dir), 0.0);
    float disk = smoothstep(0.999875, 0.999918, alignment);
    return vec3(7.0, 6.6, 5.8) * disk * solar_visibility(sun_dir, weather);
}

// Keep diffuse scattering below the scene's display-white shoulder without
// clipping individual channels. Preserve hue, cloud detail, and the HDR sun.
// This is a radiance rolloff, not an exposure change to the terrain or HUD.
vec3 diffuse_sky_shoulder(vec3 color) {
    float peak = max(color.r, max(color.g, color.b));
    float knee = 0.53;
    float span = 0.17;
    if (peak <= knee) return color;
    float mapped = knee + span * (1.0 - exp(-(peak - knee) / span));
    return color * (mapped / peak);
}

// Integrate cloud-shadowed sunlight through the air below the deck. Every
// tap projects toward the real sun and samples the same cloud field.
// The resulting crepuscular rays move with wind and solar direction,
// rather than being painted rays attached to the screen or a lens flare.
float cloud_light_shafts(vec2 view_slope, vec2 light_slope, float threshold, float lod, float quality) {
    float light = 0.0;
    int taps = quality >= 1.5 ? 6 : 4;
    for (int j = 0; j < 6; j++) {
        if (j >= taps) break;
        float h = (float(j) + 0.5) / float(taps);
        vec2 uv = (view_slope * h + light_slope * (1.0 - h)) * 0.105 + predator_sky_drift;
        float mass = textureLod(cloud_noise, uv, lod + 0.5).r;
        light += 1.0 - smoothstep(threshold - 0.045, threshold + 0.055, mass);
    }
    return light / float(taps);
}

vec3 predator_clouds(vec3 air, vec3 dir, vec4 weather, vec3 sun_dir, float quality) {
    float coverage = weather.x;
    vec3 direct_sun = solar_disk(dir, sun_dir, weather);
    air += solar_glow(dir, sun_dir, weather);
    if (coverage <= 0.001 || dir.y <= 0.012)
        return diffuse_sky_shoulder(air) + direct_sun;
    float cirrus_transmittance = 1.0;
    float horizon = smoothstep(0.012, 0.115, dir.y);
    float lod = mix(2.0, 0.0, smoothstep(0.05, 0.55, dir.y));
    vec2 slope = dir.xz / max(dir.y, 0.095);
    vec2 light_slope = sun_dir.xz / max(sun_dir.y, 0.16);
    float threshold = mix(0.78, 0.31, coverage);
    float storm = smoothstep(0.65, 0.98, coverage);
    float day = smoothstep(-0.18, 0.20, sun_dir.y);
    float twilight = (1.0 - smoothstep(0.02, 0.35, sun_dir.y)) *
        smoothstep(-0.22, -0.02, sun_dir.y);
    float alignment = max(dot(dir, sun_dir), 0.0);

    // High ice clouds: independent elongated texture, no broad white streaks.
    if (quality >= 0.5) {
        vec2 high_uv = slope * vec2(0.060, 0.23) + predator_sky_drift * 2.0 + vec2(0.57, 0.19);
        float ice = textureLod(cloud_noise, high_uv, lod).r;
        float wisps = textureLod(cloud_noise, high_uv * 3.0 + vec2(0.17, 0.43), lod).r;
        float cirrus = smoothstep(0.48, 0.78, ice * 0.72 + wisps * 0.28) *
            min(coverage * 2.0, 1.0) * (1.0 - weather.z * 0.65) * horizon * 0.56;
        vec3 ice_color = mix(vec3(0.012, 0.018, 0.034), vec3(0.62, 0.70, 0.79), day);
        ice_color = mix(ice_color, vec3(0.52, 0.27, 0.18), twilight);
        air = mix(air, ice_color * weather.w, cirrus);
        cirrus_transmittance = 1.0 - cirrus;
    }

    // Sample a finite-thickness cumulus deck front-to-back. Large coherent
    // weather shapes are eroded with smaller billows; the height profile
    // rounds cloud tops and gives a darker, comparatively flat underside.
    int steps = quality < 0.5 ? 2 : (quality < 1.5 ? 5 : 7);
    float detail_weight = quality < 0.5 ? 0.0 : 0.25;
    float transmittance = 1.0;
    vec3 integrated = vec3(0.0);
    vec3 illuminant = sun_dir.y >= 0.0 ? sun_dir : -sun_dir;
    vec2 light_offset = illuminant.xz * 0.027;
    float grazing = mix(1.45, 1.0, smoothstep(0.0, 0.55, dir.y));
    for (int i = 0; i < 7; i++) {
        if (i >= steps || transmittance < 0.035) break;
        float h = (float(i) + 0.5) / float(steps);
        vec2 uv = slope * (0.105 * (0.88 + 0.28 * h)) + predator_sky_drift;
        uv += vec2(0.009, -0.006) * h;
        float mass = cloud_field(uv, lod, detail_weight);
        float shape = 0.15 * pow(abs(h - 0.46) * 2.0, 2.0);
        float density = smoothstep(threshold - 0.045, threshold + 0.105, mass - shape);
        if (density <= 0.002) continue;
        float upstream = textureLod(cloud_noise, uv + light_offset, lod).r;
        float light = clamp(0.39 + (mass - upstream) * 3.8 + h * 0.26 - density * 0.21, 0.0, 1.0);
        vec3 underside = mix(vec3(0.17, 0.23, 0.32), vec3(0.11, 0.14, 0.19), storm);
        vec3 lit = mix(vec3(0.75, 0.74, 0.70), vec3(0.43, 0.47, 0.52), storm);
        vec3 cloud = mix(underside, lit, light);
        // Concentrate silver linings at optically thin, illuminated billows
        // instead of adding unbounded light across the whole cloud deck.
        float edge = smoothstep(0.02, 0.25, density) * (1.0 - smoothstep(0.25, 0.72, density));
        cloud += vec3(0.31, 0.28, 0.22) * pow(alignment, 19.0) *
            edge * light * (1.0 - storm);
        cloud = mix(vec3(0.008, 0.013, 0.025) + vec3(0.022, 0.031, 0.052) * light, cloud, day);
        cloud = mix(cloud, vec3(0.43, 0.19, 0.11) * (0.4 + light * 0.6), twilight * 0.75);
        float opacity = 1.0 - exp(-density * weather.z * grazing * horizon * 5.8 / float(steps));
        integrated += cloud * weather.w * opacity * transmittance;
        transmittance *= 1.0 - opacity;
    }

    vec3 result = air * transmittance + integrated;
    // Air perspective at distant cloud bases (not a hard horizon seam).
    float deck_visibility = mix(0.48, 1.0, smoothstep(0.03, 0.25, dir.y));
    result = mix(air, result, deck_visibility);
    if (sky_cloud_shafts && quality >= 0.5 && sun_dir.y > 0.04 && alignment > 0.48 && weather.z > 0.32) {
        float beam = cloud_light_shafts(slope, light_slope, threshold, lod, quality);
        float forward_scatter = pow(alignment, 5.5) * smoothstep(0.48, 0.69, alignment);
        float ray_strength = forward_scatter * horizon * day * (1.0 - storm) *
            smoothstep(0.08, 0.30, coverage) * (0.56 + weather.y * 0.65);
        // Shadowed air is slightly darker; clear gaps illuminate haze.
        // This contrast makes shafts visible below cloud edges without
        // drawing opaque white stripes across the sky.
        result *= 1.0 - (1.0 - beam) * ray_strength * 0.16;
        result += vec3(0.30, 0.28, 0.24) * beam * ray_strength *
            mix(0.35, 1.0, transmittance);
    }
    // Keep the core emissive and occlude it with the same cloud integration.
    // The diffuse shoulder cannot flatten or shrink the solar disk.
    float sun_transmittance = cirrus_transmittance * mix(1.0, transmittance, deck_visibility);
    return diffuse_sky_shoulder(result) + direct_sun * sun_transmittance;
}
