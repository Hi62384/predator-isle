shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// Real artist-authored UVs and the original MakeHuman skin atlas, cropped
// to the forearms and hands. The imported mesh supplies smooth normals,
// tangent space, and skeletal weights rather than generated tissue spheres.
uniform sampler2D skin_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float hand_side = 1.0;
varying vec3 skin_local;

void vertex() {
    skin_local = VERTEX;
    // Keep world lighting and true relative viewmodel depth, but bring the
    // skinned surface in front of nearby walls (Godot 4.6 reverse-Z).
    POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
    POSITION.z = mix(POSITION.w * 0.975, POSITION.z, 0.02);
}

float luminance(vec3 c) {
    return dot(c, vec3(0.2126, 0.7152, 0.0722));
}

float hair_random(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

// Sparse, short tapered hairs on the forearm only. The cylindrical
// coordinates follow the arm and remain fixed as the whole hand moves.
// Analytic antialiasing keeps them from turning into screen-space noise.
float forearm_hair(vec3 p) {
    vec2 around = vec2(p.x + hand_side * p.z * 0.08, p.y + p.z * 0.045);
    float angle = atan(around.y, around.x);
    vec2 grid = vec2(angle * 8.0, p.z * 102.0);
    vec2 cell = floor(grid);
    vec2 f = fract(grid);
    float seed = hair_random(cell);
    float offset = 0.23 + 0.54 * hair_random(cell + vec2(13.7, 41.1));
    float start = 0.12 + seed * 0.16;
    float len = 0.38 + 0.34 * hair_random(cell + vec2(3.1, 7.9));
    float t = clamp((f.y - start) / len, 0.0, 1.0);
    float curve = (seed - 0.5) * (0.22 * t + 0.20 * t * t);
    float width = mix(0.024, 0.006, t);
    float aa = max(0.009, fwidth(grid.x) * 0.60);
    float coverage = min(1.0, width / aa);
    float stroke = (1.0 - smoothstep(width, width + aa, abs(f.x - offset - curve))) * coverage;
    float longitudinal = smoothstep(start - 0.03, start + 0.04, f.y) *
        (1.0 - smoothstep(start + len - 0.07, start + len + 0.01, f.y));
    float density = step(0.22, seed);
    float arm = smoothstep(0.018, 0.10, p.z);
    return stroke * longitudinal * density * arm;
}

void fragment() {
    vec3 skin = texture(skin_albedo, UV).rgb;
    skin *= vec3(0.93, 0.88, 0.82);
    float hair = forearm_hair(skin_local);
    ALBEDO = mix(skin, skin * vec3(0.42, 0.36, 0.31), hair * 0.72);
    // Very restrained relief from the original skin's fine pigmentation.
    // This is a texture-derived microdetail approximation, not a scanned
    // displacement map. The large forms are the actual sculpted mesh.
    vec2 texel = 1.0 / vec2(textureSize(skin_albedo, 0));
    float l = luminance(texture(skin_albedo, UV - vec2(texel.x, 0.0)).rgb);
    float r = luminance(texture(skin_albedo, UV + vec2(texel.x, 0.0)).rgb);
    float t = luminance(texture(skin_albedo, UV - vec2(0.0, texel.y)).rgb);
    float b = luminance(texture(skin_albedo, UV + vec2(0.0, texel.y)).rgb);
    vec3 relief = normalize(vec3(clamp((l-r)*1.5, -0.24, 0.24),
        clamp((b-t)*1.5, -0.24, 0.24), 1.0));
    NORMAL_MAP = relief * 0.5 + 0.5;
    NORMAL_MAP_DEPTH = 0.7;
    // Low dielectric specular, variable matte finish. The actual photo
    // atlas carries the nail beds, fine creases, and skin pigmentation.
    float pale = smoothstep(0.20, 0.46, luminance(skin));
    ROUGHNESS = mix(0.71, 0.57, pale);
    SPECULAR = 0.30;
    METALLIC = 0.0;
}
