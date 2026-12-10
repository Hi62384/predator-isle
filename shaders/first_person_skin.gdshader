shader_type spatial;
render_mode cull_back;

varying vec3 skin_position;
varying vec4 skin_tint;

void vertex() {
    skin_position = VERTEX;
    skin_tint = COLOR;
    // A viewmodel depth range prevents walls and terrain from slicing the
    // hands. Preserve perspective and relative hand/arm depth. Godot 4.6
    // uses reverse Z (near = 1) in both Compatibility and RD renderers.
    POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
    POSITION.z = mix(POSITION.w * 0.975, POSITION.z, 0.02);
}

float hash3(vec3 p) {
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

void fragment() {
    float nail = clamp(skin_tint.a, 0.0, 1.0);
    // Fine pigment and pore-scale variation, softened on nail plates. No
    // textures or additional render passes, and normal scene lighting applies.
    float mottling = sin(skin_position.x * 143.0 + skin_position.z * 91.0)
        * sin(skin_position.y * 117.0 - skin_position.z * 73.0);
    float pore = hash3(floor(skin_position * 1250.0)) - 0.5;
    float detail = (mottling * 0.025 + pore * 0.022) * (1.0 - nail);
    ALBEDO = max(skin_tint.rgb * (1.0 + detail), vec3(0.0));
    ROUGHNESS = mix(0.64 + pore * 0.035, 0.37, nail);
    SPECULAR = mix(0.29, 0.43, nail);
}
