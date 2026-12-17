shader_type spatial;
render_mode world_vertex_coords, shadows_disabled;
/**
 * Water lighting model roughly follows the 2019 GDC talk: "Wakes, Explosions and Lighting: Interactive Water Simulation in Atlas".
 * Source: https://gpuopen.com/gdc-presentations/2019/gdc-2019-agtd6-interactive-water-simulation-in-atlas.pdf
 */

#define MAX_CASCADES 8    // I am unsure how to generalize this.
#define REFLECTANCE  0.02 // Reflectance from air to water (eta=1.33).

uniform vec4 water_color : source_color;
uniform vec4 foam_color : source_color;

uniform float roughness : hint_range(0.0, 1.0) = 0.4;
uniform float normal_strength : hint_range(0.0, 1.0) = 1.0; // Global normal strength

group_uniforms cascade_data;
uniform vec4 map_scales[MAX_CASCADES];               // Scales for displacement/normal maps. Packed: [uv scale, displacement scale, normal scale]
uniform uint num_cascades = 3u;
uniform sampler2DArray displacements;         // Each layer represents one wave cascade.
uniform sampler2DArray normals : hint_normal; // Each layer represents one wave cascade.

#include "res://shaders/cave_ocean_mask.gdshaderinc"
#include "res://shaders/ocean_shore_field.gdshaderinc"
#include "res://shaders/ocean_shore_wave.gdshaderinc"
varying vec4 surf; // slope, crest compression and shoreward blend
varying vec3 sea_packet; // smooth world-space phase offset and amplitude
uniform sampler2D wave_depth : filter_linear, repeat_disable, hint_default_black;
uniform vec2 depth_origin;
varying vec3 ocean_position;
varying float wave_height;
varying float foam_factor;
varying float fresnel;

vec3 wave_packet(vec2 p,float t) {
	vec2 bend = sin(vec2(dot(p,vec2(.009,.016)),dot(p,vec2(-.013,.008)))) * 9.0
		+ sin(vec2(dot(p,vec2(.031,-.021)),dot(p,vec2(.018,.027)))) * 2.3;
	return vec3(bend, mix(.62,1.13,ocean_shore_group(p,t)));
}

void vertex() {
	// Stretch only the outermost ring to cover the game camera's far plane.
	vec2 local = VERTEX.xz - MODEL_MATRIX[3].xz;
	VERTEX.xz += step(vec2(255.5), abs(local)) * sign(local) * 65536.0;
	UV = VERTEX.xz;
	float t = ocean_shore_time();
	sea_packet = wave_packet(UV,t);
	float distance_factor = min(exp(-(length(VERTEX.xz - CAMERA_POSITION_WORLD.xz) - 150.0)*0.007), 1.0); // Displacement amonut falls off after 150m.

	// Read displacements from displacement maps.
	vec3 displacement = vec3(0);
	for (uint i = 0U; i < num_cascades; ++i) {
		vec4 scales = map_scales[i];
		vec2 point = UV + sea_packet.xy * (1.0 - float(i)*.73);
		displacement += texture(displacements, vec3(point*scales.xy, float(i))).xyz * scales.z;
	}
	displacement *= sea_packet.z;
	vec4 shore = ocean_shore_sample(UV);
	// Blend published seafloor depths, never wave amplitudes from two grids.
	vec2 grid = (UV - depth_origin) / 5.0;
	float edge = max(abs(grid.x - 64.0), abs(grid.y - 64.0));
	float depth = textureLod(wave_depth, (grid + 0.5) / 129.0, 0.0).r;
	depth *= 1.0 - smoothstep(58.0, 64.0, edge);
	// Fine coverage changes abruptly at chunk boundaries. It can constrain
	// shallow water but must never switch a crest straight to full height.
	depth = mix(depth, min(depth, max(shore.r, 0.0)), shore.a);
	float radius = length(UV - CAMERA_POSITION_WORLD.xz);
	float fade = smoothstep(0.25, 5.0, depth) * (1.0 - smoothstep(150.0, 245.0, radius));
	if (ocean_shore_required) displacement *= fade;
	surf = vec4(0.0);
	float offshore = max(-shore.g,0.0);
	if (shore.a > .01 && offshore < 52.0 && shore.r > .03 && shore.g <= 0.0) {
		// Signed distance decreases as a crest approaches the local beach.
		vec2 step_x = vec2(2.0,0.0);
		vec2 outward = .25 * vec2(
			ocean_shore_sample(UV-step_x).g - ocean_shore_sample(UV+step_x).g,
			ocean_shore_sample(UV-step_x.yx).g - ocean_shore_sample(UV+step_x.yx).g);
		float weight = shore.a * ocean_coast_blend(offshore,min(shore.r,3.0),outward);
		if (weight > 0.0) {
			// Limit oblique phase drift and vary individual wave arrivals.
			float arrival = t - 4.6*ocean_shore_phase_offset(UV)
				+ .62*sin(dot(UV,vec2(.087,-.052)) + .32*t)
				+ .31*sin(dot(UV,vec2(-.14,.093)) - .51*t);
			vec4 wave = ocean_coast_wave(UV,arrival,offshore,shore.r,outward);
			float height = wave.x * min(1.0,shore.r*.58);
			displacement = mix(displacement,vec3(0.0,height,0.0),weight*.92);
			surf = vec4(wave.yzw,weight);
		}
	}
	VERTEX += displacement * distance_factor;
	wave_height = displacement.y;
	ocean_position = VERTEX;
}

/** Filter weights for a cubic B-spline. */
vec4 cubic_weights(float a) {
	float a2 = a*a;
	float a3 = a2*a;

	float w0 =-a3     + a2*3.0 - a*3.0 + 1.0;
	float w1 = a3*3.0 - a2*6.0         + 4.0;
	float w2 =-a3*3.0 + a2*3.0 + a*3.0 + 1.0;
	float w3 = a3;
	return vec4(w0, w1, w2, w3) / 6.0;
}

/** Performs bicubic B-spline filtering on the provided sampler. */
// Source: https://developer.nvidia.com/gpugems/gpugems2/part-iii-high-quality-rendering/chapter-20-fast-third-order-texture-filtering
vec4 texture_bicubic(in sampler2DArray sampler, in vec3 uvw) {
	vec2 dims = vec2(textureSize(sampler, 0).xy);
	vec2 dims_inv = 1.0 / dims;
	uvw.xy = uvw.xy*dims + 0.5;

	vec2 fuv = fract(uvw.xy);
	vec4 wx = cubic_weights(fuv.x);
	vec4 wy = cubic_weights(fuv.y);

	vec4 g = vec4(wx.xz + wx.yw, wy.xz + wy.yw);
	vec4 h = (vec4(wx.yw, wy.yw) / g + vec2(-1.5, 0.5).xyxy + floor(uvw.xy).xxyy)*dims_inv.xxyy;
	vec2 w = g.xz / (g.xz + g.yw);
    return mix(
		mix(texture(sampler, vec3(h.yw, uvw.z)), texture(sampler, vec3(h.xw, uvw.z)), w.x),
		mix(texture(sampler, vec3(h.yz, uvw.z)), texture(sampler, vec3(h.xz, uvw.z)), w.x), w.y);
}

void fragment() {
	if (dry_cave_ground(ocean_position) || ocean_shore_blocked(ocean_position.xz)) discard;
	float map_size = float(textureSize(normals, 0).x);
	float dist = length(VERTEX);
	float footprint = max(length(dFdx(UV)),length(dFdy(UV)));
	// The horizon ring has very long triangles. Evaluate packets in world
	// space here so interpolation cannot stretch them across kilometres.
	vec3 packet = wave_packet(UV,ocean_shore_time());
	// Read foam and normal information from normal maps.
	vec3 gradient = vec3(0);
	for (uint i = 0U; i < num_cascades; ++i) {
		vec4 scales = map_scales[i];
		vec2 point = UV + packet.xy * (1.0 - float(i)*.73);
		vec3 coords = vec3(point*scales.xy, float(i));
		float ppm = map_size * min(scales.x, scales.y); // Pixels per meter
		// Mix between bicubic and bilinear filtering depending on the world space pixels per meter.
		// This is dependent on the tile size as well as displacement/normal map resolution.
		float resolved = 1.0 / (1.0 + footprint * (.19 + .65*float(i)));
		gradient += mix(texture_bicubic(normals, coords), texture(normals, coords), min(1.0, ppm*0.1)).xyw * vec3(scales.ww, 1.0) * resolved;
	}

	gradient *= packet.z;
	float breaker = 0.0;
	if (surf.w > .001) {
		float time = ocean_shore_time();
		float patches = ocean_foam_noise(UV*.19+vec2(.09,-.06)*time);
		float crest = smoothstep(.08,.58,surf.z+.24*(patches-.5)+.09*gradient.z);
		breaker = crest * ocean_foam_web(UV,time,footprint,patches) * smoothstep(.12,.76,patches);
	}
	gradient.xy = mix(gradient.xy, surf.xy + .43*gradient.xy, surf.w);
	foam_factor = mix(smoothstep(0.0, 1.0, gradient.z*0.75), breaker, surf.w) / (1.0 + dist*.0018);
	ALBEDO = mix(water_color.rgb, foam_color.rgb, foam_factor);

	gradient *= normal_strength * mix(.36, 1.0, exp(-dist*.002));
	NORMAL = (VIEW_MATRIX * vec4(normalize(vec3(-gradient.x, 1.0, -gradient.y)), 0.0)).xyz;

	fresnel = mix(pow(1.0 - dot(VIEW, NORMAL), 5.0*exp(-2.69*roughness)) / (1.0 + 22.7*pow(roughness, 1.5)), 1.0, REFLECTANCE);
	ROUGHNESS = (1.0 - fresnel) * foam_factor + 0.4; // Roughness is proportional to foam/fog amount and fresnel.
}

float smith_masking_shadowing(in float cos_theta, in float alpha) {
	float a = cos_theta / (alpha * sqrt(1.0 - cos_theta*cos_theta)); // Approximate: 1.0 / (alpha * tan(acos(cos_theta)))
	float a_sq = a*a;
	return a < 1.6 ? (1.0 - 1.259*a + 0.396*a_sq) / (3.535*a + 2.181*a_sq) : 0.0;
}

// Source: https://github.com/godotengine/godot/blob/7b56111c297f24304eb911fe75082d8cdc3d4141/drivers/gles3/shaders/scene.glsl#L995
float ggx_distribution(in float cos_theta, in float alpha) {
	float a_sq = alpha*alpha;
	float d = 1.0 + (a_sq - 1.0) * cos_theta * cos_theta;
	return a_sq / (PI * d*d);
}

void light() {
	vec3 halfway = normalize(LIGHT + VIEW);
	float dot_nl = max(dot(NORMAL, LIGHT), 2e-5);
	float dot_nv = max(dot(NORMAL, VIEW), 2e-5);

	// --- SPECULAR ---
	float light_mask = smith_masking_shadowing(roughness, dot_nv);
	float view_mask = smith_masking_shadowing(roughness, dot_nl);
	float microfacet_distribution = ggx_distribution(dot(NORMAL, halfway), roughness);
	float geometric_attenuation = 1.0 / (1.0 + light_mask + view_mask);
	SPECULAR_LIGHT += fresnel * microfacet_distribution * geometric_attenuation / (4.0 * dot_nv + 0.1) * ATTENUATION;
	// A narrow solar reflection rides the moving wave normals.
	if (LIGHT_IS_DIRECTIONAL) {
		float alignment = clamp(dot(NORMAL,halfway),0.0,1.0);
		float glitter = .23*pow(alignment,128.0) + 3.5*pow(alignment,1500.0);
		SPECULAR_LIGHT += LIGHT_COLOR * ATTENUATION * glitter * (1.0-foam_factor)
			* smoothstep(0.0,.12,dot_nl) * geometric_attenuation;
	}

	// --- DIFFUSE ---
	const vec3 sss_modifier = vec3(0.55,1.28,1.15); // Cyan light through wave crests.
	float sss_height = 1.0*max(0.0, wave_height + 2.5) * pow(max(dot(LIGHT, -VIEW), 0.0), 4.0) * pow(0.5 - 0.5 * dot(LIGHT, NORMAL), 3.0);
	float sss_near = 0.5*pow(dot_nv, 2.0);
	float lambertian = 0.5*dot_nl;
	DIFFUSE_LIGHT += mix((sss_height + sss_near) * sss_modifier / (1.0 + light_mask) + lambertian, foam_color.rgb, foam_factor) * (1.0 - fresnel) * ATTENUATION * LIGHT_COLOR;
}
