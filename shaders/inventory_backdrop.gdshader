shader_type canvas_item;
render_mode unshaded;
uniform sampler2D world_screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
void fragment() {
    // A single low mip lookup only while the inventory is visible.
    vec3 scene = textureLod(world_screen, SCREEN_UV, 3.0).rgb;
    COLOR = vec4(mix(scene * 0.48, vec3(0.025, 0.043, 0.056), 0.34), 1.0);
}
