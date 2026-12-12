shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D left_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D right_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D left_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D right_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D left_surface : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D right_surface : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 vertex_base : source_color = vec4(.055,.027,.014,1.);
uniform vec4 left_tint : source_color = vec4(.055,.027,.014,1.);
uniform vec4 right_tint : source_color = vec4(.055,.027,.014,1.);
uniform float left_roughness = .72;
uniform float right_roughness = .72;
void fragment() {
 float side=step(.5,UV2.x);
 vec4 pigment=mix(texture(right_color,UV),texture(left_color,UV),side);
 vec4 tint=mix(right_tint,left_tint,side);
 ALBEDO=pigment.rgb*COLOR.rgb*tint.rgb/max(vertex_base.rgb,vec3(.0001));
 ALPHA=pigment.a*COLOR.a;
 NORMAL_MAP=mix(texture(right_normal,UV).rgb,texture(left_normal,UV).rgb,side);
 NORMAL_MAP_DEPTH=.65;
 ROUGHNESS=clamp(mix(texture(right_surface,UV).r*right_roughness,texture(left_surface,UV).r*left_roughness,side),.12,1.);
 SPECULAR=.24;
}
