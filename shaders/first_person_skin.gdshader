shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// Real artist-authored UVs and the original MakeHuman skin atlas, cropped
// to the forearms and hands. The imported mesh supplies smooth normals,
// tangent space, and skeletal weights rather than generated tissue spheres.
uniform sampler2D skin_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D skin_anatomical_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D skin_detail : filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D skin_micro_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D skin_epidermis_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D skin_epidermis_channels : filter_linear_mipmap_anisotropic, repeat_enable;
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

// Blend the tangent-space slopes of independent physical relief scales,
// rather than adding encoded RGB normals and reusing one layer's Z.
vec2 skin_slope(vec2 xy) {
    return xy/sqrt(max(.16,1.0-dot(xy,xy)));
}
void fragment() {
    vec2 dx=dFdx(UV),dy=dFdy(UV);
    vec3 skin=textureGrad(skin_albedo,UV,dx,dy).rgb;
    // Recover contrast in resolved photographic features only. A bounded
    // high-pass cannot invent photographic pores or amplify minified grain.
    vec2 texel=1.0/vec2(textureSize(skin_albedo,0));
    float pixels=max(length(dx/texel),length(dy/texel));
    if(pixels<1.8){
        vec3 blur=.25*(textureGrad(skin_albedo,UV+vec2(texel.x,0.0),dx,dy).rgb+
            textureGrad(skin_albedo,UV-vec2(texel.x,0.0),dx,dy).rgb+
            textureGrad(skin_albedo,UV+vec2(0.0,texel.y),dx,dy).rgb+
            textureGrad(skin_albedo,UV-vec2(0.0,texel.y),dx,dy).rgb);
        skin=clamp(skin+clamp(skin-blur,vec3(-.035),vec3(.035))*.65*(1.0-smoothstep(.65,1.8,pixels)),vec3(0.0),vec3(1.0));
    }
    vec3 anatomy=texture(skin_detail,UV).rgb;
    float vein=anatomy.r,flush=anatomy.g,nail_area=anatomy.b;
    skin*=vec3(.91,.90,.90);
    skin=mix(skin,vec3(luminance(skin)),.045);
    skin=mix(skin,skin*vec3(.73,.88,.92),vein*.48);
    skin=mix(skin,skin*vec3(1.06,.79,.77),flush*.62);
    float hair=forearm_hair(skin_local);
    vec2 relief_tex=textureGrad(skin_anatomical_normal,UV,dx,dy).rg*2.0-1.0;
    // Separate microstructure at a readable scale and a weaker fine layer.
    vec2 pores=texture(skin_micro_normal,UV*vec2(5.0,18.0)).rg*2.0-1.0;
    vec2 micro2=texture(skin_micro_normal,UV*vec2(13.0,39.0)+vec2(.37,.61)).rg*2.0-1.0;
    // Anatomical UVs remain primary. The epidermal tile's two scales
    // supply linked cavity, pigment and roughness rather than unrelated noise.
    vec2 ep_uv=UV*vec2(3.1,10.7);
    vec2 epi=texture(skin_epidermis_normal,ep_uv).rg*2.0-1.0;
    vec3 epidermis=texture(skin_epidermis_channels,ep_uv).rgb;
    vec2 gradient=skin_slope(relief_tex)*1.38+
        (skin_slope(pores)*.29+skin_slope(micro2)*.12+skin_slope(epi)*.62)*(1.0-.96*nail_area);
    vec3 relief=normalize(vec3(gradient,1.0));
    NORMAL_MAP=relief*.5+.5;
    NORMAL_MAP_DEPTH=1.0;
    float microTone=clamp(length(pores)*1.8,0.0,1.0);
    float skin_mask=1.0-nail_area;
    float cavity=epidermis.r*skin_mask;
    float pigment=(epidermis.g-.5)*skin_mask;
    skin*=mix(1.025,.91,microTone*skin_mask);
    skin*=vec3(1.0+pigment*.12,1.0+pigment*.075,1.0+pigment*.045);
    skin*=1.0-.27*cavity;
    skin=mix(skin,skin*vec3(.99,.84,.81),flush*.20);
    ALBEDO=mix(skin,skin*vec3(.43,.36,.30),hair*.70*(1.0-nail_area));
    float pale=smoothstep(.20,.46,luminance(skin));
    float rough=clamp(mix(.66,.49,pale)+.10*microTone+.11*flush-.05*vein+(epidermis.b-.5)*.30*skin_mask,.36,.79);
    ROUGHNESS=mix(rough,.28+.09*microTone,nail_area*.92);
    SPECULAR=mix(.34+.06*vein,.50,nail_area);
    AO=1.0-.27*cavity;
    RIM=.018*(1.0-nail_area);
    RIM_TINT=.68;
    METALLIC=0.0;
}
