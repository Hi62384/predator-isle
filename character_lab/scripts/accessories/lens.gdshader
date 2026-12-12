shader_type spatial;
render_mode blend_mix, depth_prepass_alpha, cull_back;
uniform vec4 lens_color:source_color=vec4(.85,.92,.95,1.);
uniform float tint=.1;
uniform float transparency=.95;
uniform float surface_roughness=.09;
uniform float reflectivity=.4;
uniform float gradient=0.;
uniform float surface_metallic=0.;
void fragment(){
 float shade=mix(1.,mix(.3,1.,1.-UV.y),gradient);
 ALBEDO=mix(vec3(.9,.95,.98),lens_color.rgb,tint)*shade;
 ALPHA=clamp(1.-transparency+(.04+tint*.55)*(1.-gradient*.6*(1.-UV.y)),.025,1.);
 ROUGHNESS=surface_roughness;SPECULAR=reflectivity;METALLIC=surface_metallic;
 CLEARCOAT=.6;CLEARCOAT_ROUGHNESS=.08;
}
