shader_type spatial;
render_mode cull_disabled;
uniform vec4 garment_color : source_color = vec4(.45,.50,.57,1.0);
uniform sampler2D fabric_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D fabric_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D fabric_roughness : filter_linear_mipmap, repeat_enable;
uniform float fabric_uv_scale = 24.0;
uniform float garment_roughness : hint_range(0.0,1.0) = .65;
uniform float fabric_normal_strength : hint_range(0.0,2.0) = .65;
uniform float garment_metallic : hint_range(0.0,1.0) = 0.0;
// GARMENT_PAINT_UNIFORMS
#include "res://character_lab/scripts/markings/paint_surface.gdshaderinc"
uniform mat4 paint_mesh_to_character=mat4(1.);
uniform mat3 paint_normal_to_character=mat3(1.);
varying vec3 surface_position;
varying vec3 surface_normal;
vec3 cloth_to_linear(vec3 c){return mix(c/12.92,pow((c+vec3(.055))/1.055,vec3(2.4)),step(vec3(.04045),c));}
vec3 cloth_to_srgb(vec3 c){return mix(c*12.92,1.055*pow(max(c,vec3(0.)),vec3(1./2.4))-.055,step(vec3(.0031308),c));}
void vertex(){surface_position=(paint_mesh_to_character*vec4(VERTEX,1.)).xyz;surface_normal=normalize(paint_normal_to_character*NORMAL);}
void fragment() {
 vec2 cloth_uv=UV*fabric_uv_scale;
 vec3 cloth_color=garment_color.rgb*texture(fabric_albedo,cloth_uv).rgb;
 vec3 c=OUTPUT_IS_SRGB?cloth_color:cloth_to_srgb(cloth_color);
 vec3 mapped=texture(fabric_normal,cloth_uv).rgb*2.-1.;
 vec2 slope=mapped.xy*fabric_normal_strength/max(mapped.z,.05);
 float rough=clamp(garment_roughness*texture(fabric_roughness,cloth_uv).r/.65,.03,1.);
 float metal=garment_metallic;vec3 emission=vec3(0.);
 // GARMENT_PAINT_COMPOSE: identical pool/compositor to body paint, private state.
 if(paint_enabled){
  c=painted_pigment(UV,c);paint_surface_material(UV,metal,rough,emission);
  if(paint_has_scar){
   float dx=paint_sample(UV+vec2(1./4096.,0.),true).r-paint_sample(UV-vec2(1./4096.,0.),true).r;
   float dy=paint_sample(UV+vec2(0.,1./4096.),true).r-paint_sample(UV-vec2(0.,1./4096.),true).r;
   slope-=vec2(dx,dy)*20.;
  }
 }
 if(image_preview_enabled){
  vec4 projected=projected_image(surface_position,normalize(surface_normal),false);c=mix(c,projected.rgb,projected.a);
  if(image_preview_mirror){projected=projected_image(surface_position,normalize(surface_normal),true);c=mix(c,projected.rgb,projected.a);}
 }
 ALBEDO=OUTPUT_IS_SRGB?clamp(c,vec3(0.),vec3(1.)):cloth_to_linear(clamp(c,vec3(0.),vec3(1.)));
 ROUGHNESS=rough;METALLIC=metal;EMISSION=emission;
 // Rebuild the tangent frame from current, skinned garment geometry. Neutral
 // tangents are intentionally not trusted after local sculpt buffer uploads.
 vec3 n=normalize(NORMAL);vec3 dp1=dFdx(VERTEX),dp2=dFdy(VERTEX);vec2 du1=dFdx(UV),du2=dFdy(UV);
 vec3 t=cross(dp2,n)*du1.x+cross(n,dp1)*du2.x;
 vec3 b=cross(dp2,n)*du1.y+cross(n,dp1)*du2.y;
 float magnitude=max(dot(t,t),dot(b,b));
 if(magnitude>1.e-16){float inv=inversesqrt(magnitude);t*=inv;b*=inv;NORMAL=normalize(n+t*slope.x+b*slope.y);}
 else{NORMAL=n;}
}
