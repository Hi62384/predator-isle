shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// Real artist-authored UVs and the original MakeHuman skin atlas, cropped
// to the forearms and hands. The imported mesh supplies smooth normals,
// tangent space, and skeletal weights rather than generated tissue spheres.
uniform sampler2D skin_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D skin_anatomical_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D skin_detail : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D skin_micro_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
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
    vec3 skin=texture(skin_albedo,UV).rgb;
    vec3 anatomy=texture(skin_detail,UV).rgb;
    float vein=anatomy.r,flush=anatomy.g,nail_area=anatomy.b;
    skin*=vec3(.91,.88,.85);
    skin=mix(skin,skin*vec3(.73,.88,.92),vein*.48);
    skin=mix(skin,skin*vec3(1.06,.79,.77),flush*.62);
    float hair=forearm_hair(skin_local);
    vec2 relief_tex=texture(skin_anatomical_normal,UV).rg*2.0-1.0;
    // Separate microstructure at a readable scale and a weaker fine layer.
    vec2 pores=texture(skin_micro_normal,UV*vec2(5.0,18.0)).rg*2.0-1.0;
    vec2 micro2=texture(skin_micro_normal,UV*vec2(13.0,39.0)+vec2(.37,.61)).rg*2.0-1.0;
    vec2 gradient=relief_tex*1.12+(pores*.43+micro2*.18)*(1.0-.94*nail_area);
    vec3 relief=normalize(vec3(gradient,max(.40,sqrt(max(1.0-dot(relief_tex,relief_tex),.0)))));
    NORMAL_MAP=relief*.5+.5;
    NORMAL_MAP_DEPTH=1.0;
    float microTone=clamp(length(pores)*1.8,0.0,1.0);
    skin*=mix(1.025,.91,microTone*(1.0-nail_area));
    ALBEDO=mix(skin,skin*vec3(.43,.36,.30),hair*.70*(1.0-nail_area));
    float pale=smoothstep(.20,.46,luminance(skin));
    float rough=clamp(mix(.62,.45,pale)+.12*microTone+.10*flush-.06*vein,.35,.78);
    ROUGHNESS=mix(rough,.28+.09*microTone,nail_area*.92);
    SPECULAR=mix(.34+.06*vein,.50,nail_area);
    RIM=.09*(1.0-nail_area);
    RIM_TINT=.57;
    METALLIC=0.0;
}
