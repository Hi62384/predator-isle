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
// Offshore distance, outward normal and refraction weight.
varying vec4 coast;
uniform vec2 spectrum_axis[MAX_CASCADES];
uniform sampler2D wave_depth : filter_linear, repeat_disable, hint_default_black;
uniform vec2 depth_origin;
varying vec3 ocean_position;
varying float wave_height;
varying float foam_factor;
varying float fresnel;


// Adjacent triangles share two randomized samples. Fade the third to zero
// at the edge, so neither a tile boundary nor a camera move resets phase.
vec3 lattice(vec2 p, out vec2 a, out vec2 b, out vec2 c) {
	vec2 q = vec2(p.x - .57735027*p.y, 1.15470054*p.y) / 104.0;
	vec2 cell = floor(q);
	vec2 f = fract(q);
	bool upper = f.x + f.y > 1.0;
	a = cell + (upper ? vec2(1.0) : vec2(0.0));
	b = cell + vec2(1,0);
	c = cell + vec2(0,1);
	vec3 w = upper ? vec3(f.x+f.y-1.0,1.0-f.y,1.0-f.x) : vec3(1.0-f.x-f.y,f);
	return normalize(w*w*(3.0-2.0*w));
}

mat2 basis2(vec2 axis) {
	return mat2(axis, vec2(-axis.y,axis.x));
}

// xy stores the rotated sampling axis, zw a random phase in texture space.
vec4 tile_frame(vec2 cell) {
	vec2 axis = normalize(vec2(1.0,1.65*(ocean_foam_hash(cell)-.5)));
	return vec4(axis, ocean_foam_hash(cell+31.2), ocean_foam_hash(cell-13.7));
}

vec3 read_fft(sampler2DArray maps, vec2 uv, uint layer, bool slopes) {
	vec4 v = textureLod(maps,vec3(uv,float(layer)),0.0);
	return slopes ? v.xyw : v.xzy;
}

vec3 open_sample(sampler2DArray maps, vec2 p, vec4 frame, uint layer, bool slopes) {
	mat2 rotation = basis2(frame.xy);
	vec3 v = read_fft(maps, rotation*p + frame.zw, layer, slopes);
	return vec3(transpose(rotation)*v.xy,v.z);
}

vec3 spectrum(sampler2DArray maps, vec2 p, vec4 beach, bool slopes, float footprint) {
	vec2 a,b,c;
	vec3 w = lattice(p,a,b,c);
	vec4 fa=tile_frame(a), fb=tile_frame(b), fc=tile_frame(c);
	vec3 total=vec3(0.0);
	for(uint i=0u;i<num_cascades;i++) {
		vec4 scale=map_scales[i];
		vec2 uv=p*scale.xy;
		vec3 v = w.x*open_sample(maps,uv,fa,i,slopes)
			+ w.y*open_sample(maps,uv,fb,i,slopes)
			+ w.z*open_sample(maps,uv,fc,i,slopes);
		if (beach.w > .001 && dot(beach.yz,beach.yz) > .0001) {
			// Positive IFFT phase travels toward decreasing distance. Rotate
			// each wind axis into that coordinate, then rotate vectors back.
			// Two tangent projections avoid discontinuities at curved coasts.
			vec2 n=normalize(beach.yz);
			mat2 wind=basis2(spectrum_axis[i]);
			vec3 x=read_fft(maps,wind*vec2(beach.x,p.y)*scale.xy,i,slopes);
			vec3 z=read_fft(maps,wind*vec2(beach.x,p.x)*scale.xy,i,slopes);
			x.xy=transpose(wind)*x.xy;
			z.xy=transpose(wind)*z.xy;
			x.xy=n*x.x+vec2(0,x.y);
			z.xy=n*z.x+vec2(z.y,0);
			vec2 weights=normalize(n*n);
			vec3 incoming=weights.x*x+weights.y*z;
			v=mix(v,incoming,beach.w);
		}
		float resolved=1.0/(1.0+footprint*(.19+.65*float(i)));
		total+=v*(slopes ? vec3(scale.ww,1.0)*resolved : vec3(scale.z));
	}
	return total;
}

void vertex() {
	// Stretch only the outermost ring to cover the game camera's far plane.
	vec2 local = VERTEX.xz - MODEL_MATRIX[3].xz;
	VERTEX.xz += step(vec2(255.5), abs(local)) * sign(local) * 65536.0;
	UV = VERTEX.xz;
	vec4 shore = ocean_shore_sample(UV);
	coast=vec4(0.0);
	if(shore.a>.001 && shore.g<0.0 && shore.g> -58.0) {
		vec2 dx=vec2(2,0);
		vec2 n=.25*vec2(ocean_shore_sample(UV-dx).g-ocean_shore_sample(UV+dx).g,
			ocean_shore_sample(UV-dx.yx).g-ocean_shore_sample(UV+dx.yx).g);
		float confidence=smoothstep(.1,.6,length(n))*(1.0-smoothstep(1.4,2.5,length(n)));
		coast=vec4(-shore.g,n,shore.a*confidence*(1.0-smoothstep(18.0,58.0,-shore.g)));
	}
	vec3 displacement=spectrum(displacements,UV,coast,false,0.0).xzy;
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
	if (ocean_shore_required) {
		displacement *= fade;
		// Bound troughs smoothly without clipping the tops of breaking waves.
		float limit = max(.01, .65*depth);
		float ratio = min(displacement.y,0.0)/limit;
		displacement.y *= inversesqrt(1.0 + ratio*ratio);
	}
	// Reduce horizontal chop as the wave shoals to prevent folded faces.
	displacement.xz *= 1.0-.65*coast.w;
	VERTEX += displacement;
	wave_height = displacement.y;
	ocean_position = VERTEX;
}

void fragment() {
	if (dry_cave_ground(ocean_position) || ocean_shore_blocked(ocean_position.xz)) discard;
	float dist=length(VERTEX);
	float footprint=max(length(dFdx(UV)),length(dFdy(UV)));
	vec3 gradient=spectrum(normals,UV,coast,true,footprint);
	foam_factor=smoothstep(.08,1.0,gradient.z*(.68+.28*coast.w))/(1.0+dist*.0018);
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
