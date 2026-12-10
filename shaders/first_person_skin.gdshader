shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// Real artist-authored UVs and the original MakeHuman skin atlas, cropped
// to the forearms and hands. The imported mesh supplies smooth normals,
// tangent space, and skeletal weights rather than generated tissue spheres.
uniform sampler2D skin_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

void vertex() {
    // Keep world lighting and true relative viewmodel depth, but bring the
    // skinned surface in front of nearby walls (Godot 4.6 reverse-Z).
    POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
    POSITION.z = mix(POSITION.w * 0.975, POSITION.z, 0.02);
}

float luminance(vec3 c) {
    return dot(c, vec3(0.2126, 0.7152, 0.0722));
}

void fragment() {
    vec3 skin = texture(skin_albedo, UV).rgb;
    ALBEDO = skin;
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
    ROUGHNESS = mix(0.69, 0.53, pale);
    SPECULAR = 0.30;
    METALLIC = 0.0;
}
