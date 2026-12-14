shader_type sky;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
render_mode disable_fog;
#else
render_mode disable_fog, use_half_res_pass, use_quarter_res_pass;
#endif

// The main world owns these cheap global parameters. They affect only the
// background branch; the reflection branch uses its own slowly updated uniform.
// Never read TIME, POSITION or LIGHT0_* here: those invalidate sky radiance.
global uniform vec4 predator_sky_weather; // coverage, haze, low-cloud density, brightness
global uniform vec2 predator_sky_drift;
global uniform vec3 predator_sky_sun;
global uniform vec3 predator_sky_moon;
uniform sampler2D moon_surface_map : source_color, repeat_disable, filter_linear;
global uniform vec4 predator_meteor_head;
global uniform vec4 predator_meteor_tail;
global uniform float predator_sky_quality; // 0 economy, 1 balanced, 2 high, 3 ultra
uniform vec4 radiance_weather = vec4(0.32, 0.2, 0.78, 1.0);
uniform vec3 sun_direction = vec3(-0.2890356, 0.7880107, 0.5435968);
uniform bool sky_cloud_shafts = true;
// At flight altitude the depth-aware pass owns downward rays, including
// the transparent ocean. Upward sky rays remain on the normal sky path.
uniform bool sky_depth_clouds = false;
// Test-only toggle of the direct HDR core, not cloud illumination or diffuse glare.
uniform bool sky_direct_sun = true;
// Diagnostics only, default off; compare identical integration budgets with
// and without the native low-resolution render target.
uniform bool sky_debug_cloud_alpha = false;
uniform bool sky_debug_full_cloud_resolution = false;
uniform sampler2D cloud_noise : repeat_enable, filter_linear_mipmap, hint_default_black;

#include "res://shaders/predator_atmosphere.gdshaderinc"
#include "res://shaders/predator_daylight_clouds.gdshaderinc"

vec3 air_color(vec3 dir, vec4 weather, vec3 sun_dir, float km) {
    float elevation=clamp(dir.y,0.0,1.0);
    float sun_dot=max(dot(dir,sun_dir),0.0);
    vec3 night=mix(vec3(0.0017,0.0032,0.009),vec3(0.012,0.022,0.045),pow(1.0-elevation,4.0));
    // The actual moving moon contributes its halo in the background pass.
    float daylight=smoothstep(-0.19,0.12,sun_dir.y);
    if(daylight<=0.0001)return night;
    vec3 air=physical_atmosphere(dir,sun_dir,km,weather.y);
    // A sea-level background below the geometric horizon is normally
    // covered by terrain. Blend it smoothly instead of drawing a hard rim.
    if(dir.y<0.025) {
        vec3 horizon_air=physical_atmosphere(normalize(vec3(dir.x,0.01,dir.z)+vec3(0.00001,0.0,0.00001)),sun_dir,km,weather.y);
        air=mix(horizon_air*0.65,air,smoothstep(-0.11,0.025,dir.y));
    }
    float twilight=(1.0-smoothstep(0.025,0.30,sun_dir.y))*smoothstep(-0.22,-0.01,sun_dir.y);
    air+=vec3(0.17,0.047,0.012)*twilight*pow(1.0-elevation,4.0)*(0.25+0.75*pow(sun_dot,6.0));
    // Scattering is baked in linear radiance; only a small artistic
    // exposure shoulder protects the existing game tonemapper.
    return mix(night,diffuse_sky_shoulder(air*weather.w),daylight);
}

vec3 star_hash(vec2 p, float face) {
    vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.11369, 0.13787) + face * 0.173);
    q += dot(q, q.yzx + 19.19);
    return fract((q.xxy + q.yzz) * q.zyx);
}

vec3 stars(vec3 dir, vec3 sun_dir) {
    // Rotate the entire sky about the same tilted celestial pole as the sun.
    vec3 axis = normalize(vec3(0.0, -0.475, 0.88));
    float c = sun_dir.x;
    float s = dot(sun_dir, normalize(vec3(0.0, 0.88, 0.475)));
    vec3 p = dir * c - cross(axis, dir) * s + axis * dot(axis, dir) * (1.0 - c);
    vec3 a = abs(p);
    vec2 uv;
    float face;
    if (a.x >= a.y && a.x >= a.z) {
        uv = p.zy / a.x;
        face = p.x > 0.0 ? 0.0 : 1.0;
    } else if (a.y >= a.z) {
        uv = p.xz / a.y;
        face = p.y > 0.0 ? 2.0 : 3.0;
    } else {
        uv = p.xy / a.z;
        face = p.z > 0.0 ? 4.0 : 5.0;
    }
    vec2 grid = (uv * 0.5 + 0.5) * 112.0;
    vec3 h = star_hash(floor(grid), face);
    float chance = predator_sky_quality < 0.5 ? 0.016 : (predator_sky_quality < 1.5 ? 0.042 : 0.065);
    vec3 result = vec3(0.0);
    if (h.z < chance) {
        vec2 offset = 0.23 + h.xy * 0.54;
        float bright = fract(h.x * 31.17 + h.y * 17.32);
        float radius = mix(0.065, 0.18, pow(bright, 5.0));
        float star = 1.0 - smoothstep(radius * 0.25, radius + 0.04, length(fract(grid) - offset));
        vec3 tint = mix(vec3(0.61, 0.76, 1.0), vec3(1.0, 0.83, 0.65), h.y);
        result = tint * star * (0.18 + 1.6 * pow(bright, 4.0));
    }
    if (predator_sky_quality >= 0.5) {
        // Broad faint galactic dust, with an irregular soft band.
        float band = exp(-pow(abs(dot(p, normalize(vec3(0.43, 0.79, 0.44)))) * 8.0, 2.0));
        if (band > 0.015) {
            float dust = texture(cloud_noise, p.xz * 0.8 + p.y * vec2(0.4, -0.3)).r;
            if (predator_sky_quality >= 1.5) {
                dust *= 0.6 + texture(cloud_noise, p.xz * 2.5 + p.y * vec2(-0.7, 0.9)).r;
            }
            result += vec3(0.007, 0.010, 0.019) * band * (0.35 + dust);
        }
    }
    return result;
}

vec3 moon_color(vec3 dir, vec3 moon_dir,vec3 sun_dir,float km) {
    float md=dot(dir,moon_dir);
    if(md<=0.0||moon_dir.y<=-0.018)return vec3(0.0);
    float phase_fraction=clamp(0.5-0.5*dot(sun_dir,moon_dir),0.0,1.0);
    float visibility=smoothstep(-0.018,0.025,moon_dir.y);
    vec3 trans=atmosphere_transmission(km,moon_dir.y);
    // Extinction still dims the rising moon, but preserve the requested
    // silver surface instead of reusing the strongly orange solar tint.
    float transmission_luma=dot(trans,vec3(0.2126,0.7152,0.0722));
    trans=mix(vec3(transmission_luma),trans,0.12);
    // Visible surface contrast rather than an HDR clipped white disc.
    // Deliberate slight angular enlargement for recognition at gameplay FOV.
    const float radius=0.0155;
    vec3 east=normalize(cross(vec3(0.0,1.0,0.0),moon_dir));
    vec3 north=cross(moon_dir,east);
    vec2 uv=vec2(dot(dir,east),dot(dir,north))/radius;
    float r2=dot(uv,uv);
    float disk=1.0-smoothstep(0.91,1.04,r2);
    float angle_squared=max(2.0*(1.0-md),0.0);
    float aureole=0.091/pow(1.0+angle_squared*1550.0,1.45)+
        0.0055*exp(-angle_squared*38.0);
    vec3 result=vec3(0.84,0.91,1.0)*aureole*phase_fraction;
    if(disk>0.0) {
        float sphere=sqrt(max(0.0,1.0-r2));
        vec3 normal=east*uv.x+north*uv.y-moon_dir*sphere;
        float incident=max(dot(normal,sun_dir),0.0);
        // Airless lunar regolith is closer to a backscattering
        // Lommel-Seeliger surface than an ideal Lambertian sphere.
        float lighting=incident/max(incident+sphere,0.001);
        float maria=texture(moon_surface_map,vec2(0.5+uv.x*0.5,0.5-uv.y*0.5)).r;
        float surface=mix(0.065,0.83,maria)*(0.012+1.7*lighting);
        result+=disk*vec3(0.96,0.98,1.0)*surface;
    }
    return result*trans*visibility;
}

vec3 meteor_color(vec3 dir) {
    if (predator_meteor_head.w <= 0.0) { return vec3(0.0); }
    vec3 head = predator_meteor_head.xyz;
    vec3 tangent = predator_meteor_tail.xyz;
    float along = -dot(dir, tangent);
    if (dot(dir, head) < 0.98 || along < -0.003 || along > predator_meteor_tail.w) { return vec3(0.0); }
    float cross_track = abs(dot(dir, cross(head, tangent)));
    float tail = clamp(1.0 - max(along, 0.0) / max(predator_meteor_tail.w, 0.001), 0.0, 1.0);
    float core = (1.0 - smoothstep(0.00045, 0.0019, cross_track)) * tail * tail;
    float glow = (1.0 - smoothstep(0.001, 0.004, cross_track)) * tail * 0.16;
    return vec3(1.55, 1.82, 2.1) * (core + glow) * predator_meteor_head.w;
}

// The lighting model above is linear. GLES3 sky.glsl converts its material
// output from sRGB to linear before tone mapping, unlike the RD sky path.
// Encode only for that renderer. The engine uses a cubic approximation to
// decode sRGB, so use a square-root approximation near black where the
// standard sRGB toe would crush the darkest colors a second time.
vec3 sky_output(vec3 linear_color) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 c = max(linear_color, vec3(0.0));
    vec3 encoded = max(vec3(1.055) * pow(c, vec3(0.416666667)) - vec3(0.055), vec3(0.0));
    return mix(sqrt(c), encoded, smoothstep(vec3(0.01), vec3(0.06), c));
#else
    return linear_color;
#endif
}

// Godot 4.6.1 Mobile stores its sky resolution buffers as A2B10G10R10
// UNORM, so ALPHA has only four representable values. Multiplying the
// sampled alpha by 0.5 corrects the renderer scale but cannot restore
// those lost bits. Store opacity in a 10-bit RGB component instead.
// The cloud radiance has a smooth atmospheric tint: preserve exact luma
// and red/blue contrast, approximating green between the two. Both
// quantities are premultiplied, so bilinear upsampling stays valid.
float mobile_cloud_exposure() {
    // Ten-bit linear color formerly gave a night cloud only a handful of
    // luminance/chroma codes. A frame-constant exposure preserves linear
    // premultiplied interpolation while allocating 16x more precision at
    // night. It is reversed before the full-resolution atmospheric composite.
    float day=smoothstep(-0.19,0.16,normalize(predator_sky_sun).y);
    return 1.0/mix(0.0625,1.0,day);
}
vec3 pack_mobile_cloud(vec4 cloud) {
    float exposure=mobile_cloud_exposure();
    float y=dot(cloud.rgb,vec3(0.2126,0.7152,0.0722))*exposure;
    // Additive atmospheric light can have zero cloud opacity. Encode
    // chroma independently rather than forcing such light to gray.
    float rb=clamp((cloud.b-cloud.r)*exposure,-1.0,1.0);
    return vec3(y,0.5+0.5*rb,cloud.a);
}
vec4 unpack_mobile_cloud(vec3 packed_cloud) {
    float alpha=clamp(packed_cloud.b,0.0,1.0);
    // Clamp to the feasible luminance range, including exact clear sky.
    float y=max(packed_cloud.r,0.0);
    float rb=clamp(2.0*packed_cloud.g-1.0,-y/0.5702,y/0.4298);
    float red=y-0.4298*rb;
    vec3 rgb=max(vec3(red,red+0.5*rb,red+rb),vec3(0.0));
    return vec4(rgb/mobile_cloud_exposure(),alpha);
}

vec3 sky_deband(vec3 color,vec2 uv) {
    // Dither only the final target's quantization, at native pixel scale.
    // No temporal noise is injected into the cloud density or lighting.
    vec2 pixel=floor(uv/max(fwidth(uv),vec2(0.000001)));
    float noise=fract(52.9829189*fract(dot(pixel,vec2(0.06711056,0.00583715))))-0.5;
#if CURRENT_RENDERER == RENDERER_MOBILE
    // Mobile stores linear color with a 0.5 scale in a 10-bit UNORM target.
    color+=vec3(noise*(3.0/1023.0));
#else
    // About one display-code step after linear-to-sRGB conversion.
    color+=noise*(0.0005+0.0085*sqrt(max(color,vec3(0.0))));
#endif
    return max(color,vec3(0.0));
}

void sky() {
    if (AT_CUBEMAP_PASS) {
        if (AT_HALF_RES_PASS || AT_QUARTER_RES_PASS) { COLOR=vec3(0.0); ALPHA=0.0; } else {
        // Incremental low-frequency lighting only; no animated global state.
        vec3 air = air_color(EYEDIR, radiance_weather, sun_direction, 0.0);
        float daylight = smoothstep(-0.19, 0.22, sun_direction.y);
        vec3 overcast = mix(vec3(0.009, 0.014, 0.028), vec3(0.33, 0.39, 0.46) * radiance_weather.w, daylight);
        COLOR = sky_output(mix(air, overcast, radiance_weather.x * radiance_weather.z *
            smoothstep(-0.08, 0.25, EYEDIR.y) * 0.72));
        }
#if CURRENT_RENDERER != RENDERER_COMPATIBILITY
    } else if(AT_HALF_RES_PASS || AT_QUARTER_RES_PASS) {
        // Integrate clouds in exactly one resolution tier.
        bool active=!sky_debug_full_cloud_resolution&&((AT_QUARTER_RES_PASS && predator_sky_quality<0.5) ||
            (AT_HALF_RES_PASS && predator_sky_quality>=0.5 && predator_sky_quality<2.5));
        vec4 clouds=vec4(0.0);
        if(active)clouds=predator_cloud_layer(EYEDIR,predator_sky_weather,
            normalize(predator_sky_sun),predator_sky_quality,SCREEN_UV,sky_depth_clouds);
#if CURRENT_RENDERER == RENDERER_MOBILE
        COLOR=pack_mobile_cloud(clouds);
        ALPHA=0.0;
#else
        COLOR=clouds.rgb;
        ALPHA=clouds.a;
#endif
#endif
    } else {
        vec4 weather = predator_sky_weather;
        vec3 sun_dir = normalize(predator_sky_sun);
        vec3 air = air_color(EYEDIR, weather, sun_dir, max(predator_sky_camera.y,0.0)*0.001);
        float darkness = 1.0 - smoothstep(-0.19, -0.045, sun_dir.y);
        vec3 moon_dir=normalize(predator_sky_moon);
        float moon_fraction=clamp(0.5-0.5*dot(sun_dir,moon_dir),0.0,1.0);
        if (darkness > 0.001 && EYEDIR.y > 0.0) {
            float fade = smoothstep(0.0, 0.18, EYEDIR.y);
            float moon_glare = 1.0 - 0.82 * moon_fraction * pow(max(dot(EYEDIR, moon_dir), 0.0), 48.0);
            float moon_occlusion=1.0-smoothstep(0.99984,0.99989,dot(EYEDIR,moon_dir));
            air += (stars(EYEDIR, sun_dir)*moon_glare*moon_occlusion+meteor_color(EYEDIR))*darkness*fade;
        }
        // Cloud transmittance in the final composite determines visibility,
        // not a second global coverage fade that hides the moon in clear gaps.
        if(EYEDIR.y>0.0)air+=moon_color(EYEDIR,moon_dir,sun_dir,max(predator_sky_camera.y,0.0)*0.001)
            *mix(0.22,1.0,darkness);
        vec4 clouds;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
        clouds=predator_cloud_layer(EYEDIR,weather,sun_dir,predator_sky_quality,SCREEN_UV,sky_depth_clouds);
#else
        if(predator_sky_quality>=2.5||sky_debug_full_cloud_resolution) {
            clouds=predator_cloud_layer(EYEDIR,weather,sun_dir,predator_sky_quality,SCREEN_UV,sky_depth_clouds);
        } else {
            clouds=predator_sky_quality<0.5?QUARTER_RES_COLOR:HALF_RES_COLOR;
#if CURRENT_RENDERER == RENDERER_MOBILE
            // RGB is already rescaled by the engine when read through
            // HALF_RES_COLOR / QUARTER_RES_COLOR.
            clouds=unpack_mobile_cloud(clouds.rgb);
#endif
        }
#endif
        if(sky_depth_clouds&&EYEDIR.y<0.0)clouds=vec4(0.0);
        COLOR=sky_debug_cloud_alpha?sky_output(vec3(clamp(clouds.a,0.0,1.0))):
            sky_output(sky_deband(composite_predator_clouds(air,EYEDIR,weather,sun_dir,clouds),SCREEN_UV));
    }
}
