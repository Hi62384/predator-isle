shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;
uniform vec4 surface_color : source_color = vec4(1.0);
uniform sampler2D base_color : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D base_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D base_roughness : filter_linear_mipmap, repeat_enable;
uniform sampler2D engraving_texture : filter_linear_mipmap, repeat_enable;
uniform float surface_metallic = 1.0;
uniform float surface_roughness = 0.3;
uniform float micro_strength = 0.35;
uniform float engraving_repeat = 8.0;
uniform float engraving_depth = 0.7;
void fragment() {
 vec2 uv=vec2(UV.x*engraving_repeat,UV.y*2.0);
 vec4 detail=texture(engraving_texture,uv);
 float mask=smoothstep(0.02,0.14,uv.y)*(1.0-smoothstep(0.86,0.98,uv.y));
 vec3 micro=texture(base_normal,UV).rgb*2.0-1.0;
 vec3 etched=detail.rgb*2.0-1.0;
 vec3 n=normalize(vec3(micro.xy*micro_strength+etched.xy*engraving_depth*mask,1.0));
 NORMAL_MAP=n*0.5+0.5;
 NORMAL_MAP_DEPTH=1.0;
 float coverage=detail.a*mask*min(engraving_depth,1.0);
 ALBEDO=surface_color.rgb*texture(base_color,UV).rgb*(1.0-coverage*0.035);
 METALLIC=surface_metallic;
 ROUGHNESS=clamp(surface_roughness*texture(base_roughness,UV).r+coverage*0.16,0.06,1.0);
 SPECULAR=0.4;
}
