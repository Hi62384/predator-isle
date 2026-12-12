shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx, alpha_to_coverage;
uniform sampler2D strand_atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 hair_color : source_color = vec4(.32,.21,.14,1.);
uniform float surface_roughness : hint_range(.25,1.) = .65;
uniform float coverage_threshold : hint_range(.05,.95) = .28;
uniform float coverage_density : hint_range(0.,1.) = 1.;
uniform float strand_relief : hint_range(0.,1.) = .45;
// The source atlas contains painted photographic illumination. Remove broad
// lighting from the diffuse response, retaining the high-frequency strand signal.
float luminance(vec3 c) { return dot(c,vec3(.2126,.7152,.0722)); }
void fragment() {
 vec4 source=texture(strand_atlas,UV);
 vec4 broad=textureLod(strand_atlas,UV,5.0);
 float grain=clamp((luminance(source.rgb)+.006)/(luminance(broad.rgb)+.006),.3,2.2);
 float strand=clamp(pow(grain,.52),.5,1.38);
 ALBEDO=min(vec3(1.),hair_color.rgb*strand)*COLOR.rgb;
 // Alpha is always the original authored strand coverage, never a tiled opaque cap.
 float fiber_id=floor(UV.x*2048.);
 float fiber_pick=fract(sin(fiber_id*12.9898)*43758.5453);
 ALPHA=source.a*COLOR.a*step(fiber_pick,coverage_density)*step(.00001,coverage_density);
 ALPHA_SCISSOR_THRESHOLD=coverage_threshold;
 ALPHA_ANTIALIASING_EDGE=min(.15,coverage_threshold*.65);
 ALPHA_TEXTURE_COORDINATE=UV*vec2(textureSize(strand_atlas,0));
 ROUGHNESS=clamp(surface_roughness+(1.-strand)*.11,.28,.96);
 SPECULAR=.22;
 float height=(strand-1.)*.000065*strand_relief;
 vec3 n=normalize(NORMAL);
 vec3 dx=dFdx(VERTEX),dy=dFdy(VERTEX);
 vec3 r1=cross(dy,n),r2=cross(n,dx);
 float determinant=dot(dx,r1);
 vec3 gradient=(r1*dFdx(height)+r2*dFdy(height))*sign(determinant)/max(abs(determinant),.00000001);
 NORMAL=normalize(n-gradient);
}
