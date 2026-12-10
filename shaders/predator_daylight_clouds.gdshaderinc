// World-space spherical cloud shells in km. Continuous Perlin-Worley
// volume, separate erosion and curl-distorted weather/type map.
uniform sampler2D cloud_volume_atlas : repeat_disable, filter_linear;
uniform sampler2D cloud_jitter_map : repeat_enable, filter_nearest;
#include "res://shaders/predator_cloud_optics.gdshaderinc"

vec2 cloud_shell(vec3 o,vec3 d,float bottom,float top) {
    vec2 outer=cloud_sphere(o,d,top);
    float near=max(0.0,outer.x),far=min(110.0,outer.y);
    if(far<=near)return vec2(1.0,-1.0);
    vec2 inner=cloud_sphere(o,d,bottom);
    if(inner.y>near && inner.x<far) {
        if(inner.x>near)far=inner.x;
        else near=max(near,inner.y);
    }
    vec2 ground=cloud_sphere(o,d,0.0);
    if(ground.y>0.0&&ground.x>0.0)far=min(far,ground.x);
    return vec2(near,far);
}

vec3 volume_noise(vec3 uvw) {
    // Atlas tiles include a one-texel periodic gutter in X and Y. Hardware
    // bilinear + explicit interpolation in Z gives continuous trilinear data
    // without allocating a runtime 3D texture or crossing slice boundaries.
    vec3 p=fract(uvw)*32.0;
    float z0=floor(p.z),z1=mod(z0+1.0,32.0);
    vec2 tile0=vec2(mod(z0,8.0),floor(z0/8.0))*34.0;
    vec2 tile1=vec2(mod(z1,8.0),floor(z1/8.0))*34.0;
    vec3 a=textureLod(cloud_volume_atlas,(tile0+p.xy+1.5)/vec2(272.0,136.0),0.0).rgb;
    vec3 b=textureLod(cloud_volume_atlas,(tile1+p.xy+1.5)/vec2(272.0,136.0),0.0).rgb;
    return mix(a,b,fract(p.z));
}

float cloud_top(vec4 field,vec4 weather,float mask) {
    float storm=smoothstep(0.66,0.98,weather.x);
    float tower=smoothstep(0.30,0.74,field.g);
    float thick=mix(0.72,2.75,tower)*mix(0.58,1.0,mask);
    thick=mix(thick,mix(1.3,4.9,tower),storm);
    return CLOUD_BASE+thick;
}

float cloud_density(vec3 p,vec4 weather,float lod,float detail) {
    float altitude=cloud_altitude(p);
    if(altitude<CLOUD_BASE || altitude>6.05)return 0.0;
    vec4 field=cloud_weather_at(p.xz,lod);
    float threshold=cloud_threshold(weather);
    float mask=smoothstep(threshold-0.09,threshold+0.13,field.r);
    if(mask<0.006)return 0.0;
    float h=(altitude-CLOUD_BASE)/max(cloud_top(field,weather,mask)-CLOUD_BASE,0.1);
    if(h>=1.0)return 0.0;
    // Flat lifted-condensation base and type-dependent rounded tops.
    float strat=smoothstep(0.58,0.95,weather.x)*(1.0-smoothstep(0.32,0.72,field.g));
    float profile=smoothstep(0.0,0.10,h)*(1.0-smoothstep(mix(0.52,0.80,strat),1.0,h));
    if(profile<0.004)return 0.0;
    vec2 warp=(field.ba-0.5)*0.28;
    // 16km weather repeat / 2km volume repeat = 8 exactly; both advect together.
    vec3 uvw=p/2.0+vec3(predator_sky_drift.x*8.0+warp.x,0.0,predator_sky_drift.y*8.0+warp.y);
    vec3 noise=volume_noise(uvw);
    float shape=noise.r+(mask-0.5)*0.48-(1.0-profile)*0.24;
    if(detail>0.0) {
        float erosion=volume_noise(uvw*3.0+vec3(0.31,0.17,0.57)).g;
        shape-=(1.0-erosion)*0.19*detail*(1.0-smoothstep(0.58,0.88,shape));
    }
    return smoothstep(0.37,0.65,shape)*profile*mask*weather.z;
}

float cloud_light_depth(vec3 p,vec3 sun_dir,vec4 weather,float quality) {
    float optical=0.0;
    int taps=quality>=2.5?5:(quality>=1.5?4:2);
    float ds=quality>=1.5?0.28:0.50;
    for(int i=0;i<5;i++) {
        if(i>=taps)break;
        vec3 q=p+sun_dir*(float(i)+0.75)*ds;
        optical+=cloud_density(q,weather,0.8,0.0)*ds*4.2;
    }
    return optical;
}

float solar_visibility(vec3 sun_dir,vec4 weather) {
    return smoothstep(-0.018,0.008,sun_dir.y);
}

vec3 solar_disk(vec3 dir,vec3 sun_dir,vec4 weather,float km) {
    float mu=dot(dir,sun_dir);
    // Physically small core, modest photographic apparent enlargement;
    // glow/scattering are separate from the sharp solar disc.
    float disk=smoothstep(0.999920,0.999951,mu);
    vec3 trans=atmosphere_transmission(km,sun_dir.y);
    return vec3(9.5,9.5,9.5)*trans*disk*solar_visibility(sun_dir,weather);
}

vec3 solar_glow(vec3 dir,vec3 sun_dir,vec4 weather,float km) {
    float mu=max(dot(dir,sun_dir),0.0);
    vec3 trans=atmosphere_transmission(km,sun_dir.y);
    return trans*(pow(mu,1250.0)*0.34+pow(mu,135.0)*0.065)*solar_visibility(sun_dir,weather);
}

vec3 diffuse_sky_shoulder(vec3 c) {
    float peak=max(c.r,max(c.g,c.b));
    if(peak<=0.53)return c;
    return c*(0.53+0.17*(1.0-exp(-(peak-0.53)/0.17)))/peak;
}

vec3 cloud_source(float optical,float density,float height,float alignment,vec4 weather,
                  vec3 solar_t,float day,float moon) {
    float direct=exp(-optical);
    float ms=exp(-optical*0.27);
    float storm=smoothstep(0.65,0.99,weather.x);
    float h=clamp((height-CLOUD_BASE)/2.5,0.0,1.0);
    // Direct light, low-order multiple scattering, blue sky fill and ground
    // bounce. Deep clouds retain a shaded base, not uniform white noise.
    vec3 ambient=mix(vec3(0.075,0.115,0.17),vec3(0.20,0.24,0.28),h);
    ambient*=mix(1.0,0.65,storm);
    float powder=1.0-exp(-density*2.0);
    float g=0.57;
    float phase=(1.0-g*g)/pow(max(1.0+g*g-2.0*g*alignment,0.12),1.5);
    float edge=(1.0-smoothstep(0.18,0.62,density))*smoothstep(0.015,0.15,density);
    vec3 sun=solar_t*(0.45*direct+0.18*ms*(0.65+0.35*powder)+
        0.06*phase*direct+0.18*edge*pow(max(alignment,0.0),12.0));
    vec3 color=(ambient+sun)*mix(1.0,0.72,storm)*weather.w;
    return mix(vec3(0.006,0.011,0.022)+vec3(0.024,0.035,0.058)*direct*moon,color,day);
}

vec4 far_cloud(vec3 origin,vec3 dir,vec2 interval,vec4 weather,vec3 light,
               vec3 solar_t,float day,float moon) {
    // One smoothly filtered distant column, NOT several offset planes.
    // Limit detail where a ray footprint exceeds the cloud voxel size.
    float t=mix(interval.x,interval.y,0.22);
    vec3 p=origin+dir*t;
    float lod=clamp(log2(max(t,1.0))-1.0,0.0,5.0);
    float optical=column_optical_depth(p.xz,weather,lod);
    float facing=column_optical_depth(p.xz+light.xz*0.8,weather,lod);
    float trans=1.0-exp(-optical*1.25);
    float fade=exp(-t*(0.026+weather.y*0.016));
    float alpha=trans*fade*smoothstep(0.0,2.0,interval.y-interval.x);
    vec3 color=cloud_source(facing*0.65,trans,cloud_altitude(p),dot(dir,light),weather,solar_t,day,moon);
    return vec4(color*alpha,alpha);
}

// A shared bounded sample budget drives both integration and LOD. Never
// stretch a fixed number of high-frequency density samples across an
// arbitrarily long shell segment: that produces the repeated cloud bands.
int cloud_step_budget(float quality) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    return quality<0.5?16:(quality<1.5?40:(quality<2.5?56:72));
#else
    return quality<0.5?16:(quality<1.5?32:(quality<2.5?48:72));
#endif
}

vec4 raymarch_cloud(vec3 origin,vec3 dir,vec2 interval,vec4 weather,vec3 light,
                   vec3 solar_t,float day,float moon,float quality,float jitter) {
    float span=interval.y-interval.x;
    int budget=cloud_step_budget(quality);
    // Equal strata cover the exact interval, including its final partial
    // region. The old 60m lower clamp could overshoot short shell segments.
    int max_steps=int(clamp(ceil(span/0.075),1.0,float(budget)));
    float ds=span/float(max_steps);
    float t=interval.x+ds*(0.12+0.76*jitter);
    vec3 accum=vec3(0.0);
    float transmission=1.0;
    float detail=quality<0.5?0.0:1.0;
    float alignment=clamp(dot(dir,light),-1.0,1.0);
    for(int i=0;i<72;i++) {
        if(i>=max_steps || t>interval.y || transmission<0.012)break;
        vec3 p=origin+dir*t;
        // Prefilter weather and reduce small-scale erosion when the
        // integration footprint grows. Fine detail survives close to
        // the camera, but cannot alias into a sequence of distant sheets.
        float footprint=max(ds,t*0.0025);
        float lod=clamp(max(log2(max(t,1.0))-1.9,log2(max(footprint*16.0,1.0))),0.0,5.0);
        float resolved_detail=detail*(1.0-smoothstep(6.0,20.0,t))*
            (1.0-smoothstep(0.10,0.24,footprint));
        float density=cloud_density(p,weather,lod,resolved_detail);
        if(density<0.002) {
            // Conservative one-step skip in empty space, not an unbounded
            // stride that can punch holes through thin cloud silhouettes.
            t+=ds;
            continue;
        }
        float optical=cloud_light_depth(p,light,weather,quality);
        vec3 color=cloud_source(optical,density,cloud_altitude(p),alignment,weather,solar_t,day,moon);
        // Each jittered sample represents its whole stratum, not a
        // direction-dependent partial last step.
        float alpha=1.0-exp(-density*4.5*ds);
        accum+=transmission*alpha*color;
        transmission*=1.0-alpha;
        t+=ds;
    }
    float fade=exp(-interval.x*(0.018+weather.y*0.012));
    return vec4(accum*fade,(1.0-transmission)*fade);
}

vec4 cirrus_cloud(vec3 origin,vec3 dir,vec4 weather,vec3 sun_dir,float day) {
    vec2 hit=cloud_shell(origin,dir,7.2,9.0);
    if(hit.y<=hit.x)return vec4(0.0);
    float t=mix(hit.x,hit.y,0.35);
    vec3 p=origin+dir*t;
    vec2 uv=p.xz/vec2(80.0,44.0)+predator_sky_drift*2.0+vec2(0.21,0.61);
    float lod=clamp(log2(max(t,1.0))-2.0,0.0,5.0);
    float ice=textureLod(cloud_noise,uv,lod).r;
    float filaments=textureLod(cloud_noise,uv*3.0+vec2(0.35,0.18),lod).r;
    float mass=smoothstep(0.49,0.80,ice*0.77+filaments*0.23);
    float cirrus_weight=mix(0.25,0.62,1.0-smoothstep(0.20,0.68,weather.z));
    float alpha=mass*(1.0-weather.z*0.62)*min(weather.x*2.4,1.0)*exp(-t*0.024)*cirrus_weight;
    vec3 solar_t=atmosphere_transmission(8.0,sun_dir.y);
    vec3 color=mix(vec3(0.014,0.023,0.045),vec3(0.26,0.33,0.43)+solar_t*0.37,day);
    return vec4(color*alpha*weather.w,alpha);
}

// Actual cloud-shadow sampling along the below-cloud atmospheric ray.
// Broader column optical depths match the weather field and are stable at
// distance. No arbitrary radial image, curtain, or horizon projection clamp.
vec4 atmospheric_shafts(vec3 origin,vec3 dir,vec4 weather,vec3 sun_dir,float quality,float day) {
    float align=dot(dir,sun_dir);
    if(!sky_cloud_shafts||quality<0.5||sun_dir.y<0.07||dir.y<0.10||align<0.56||weather.z<0.35||cloud_altitude(origin)>CLOUD_BASE)return vec4(0.0);
    vec2 base_hit=cloud_sphere(origin,dir,CLOUD_BASE);
    float length_ray=min(base_hit.y,15.0);
    if(length_ray<=0.0)return vec4(0.0);
    // Weighted shadowed-air integration retains the variation of the
    // actual sunlight visibility along the ray, including penumbrae.
    float visibility=0.0,weight_sum=0.0,minimum=1.0,maximum=0.0;
    int taps=quality>=2.5?12:(quality>=1.5?10:8);
    for(int i=0;i<12;i++) {
        if(i>=taps)break;
        float t=(float(i)+0.5)/float(taps)*length_ray;
        vec3 p=origin+dir*t;
        float v=projected_cloud_transmission(p,sun_dir,weather,1.0);
        float weight=exp(-max(cloud_altitude(p),0.0)/1.8)*exp(-t*0.04);
        visibility+=v*weight;weight_sum+=weight;
        minimum=min(minimum,v);maximum=max(maximum,v);
    }
    visibility/=max(weight_sum,0.0001);
    float edge_contrast=smoothstep(0.015,0.45,maximum-minimum);
    float shadow_contrast=smoothstep(0.015,0.30,1.0-visibility);
    float contrast=max(shadow_contrast,edge_contrast*0.85);
    // Zero in clear sky and at the horizon; no arbitrary radial beams.
    float strength=smoothstep(0.12,0.33,dir.y)*smoothstep(0.56,0.78,align)*
        pow(max(align,0.0),3.5)*contrast*(1.0-smoothstep(0.76,0.99,weather.x))*day;
    float alpha=(1.0-exp(-length_ray*0.19))*strength*0.96;
    vec3 solar_t=atmosphere_transmission(max(cloud_altitude(origin),0.0),sun_dir.y);
    vec3 scattering=mix(vec3(0.025,0.047,0.085),vec3(0.39,0.43,0.48)+solar_t*0.32,visibility);
    return vec4(scattering*alpha,alpha);
}

vec4 predator_cloud_layer(vec3 dir,vec4 weather,vec3 sun_dir,float quality,vec2 pixel_uv) {
    if(weather.x<=0.001)return vec4(0.0);
    vec3 origin=predator_sky_camera*0.001;
    origin.y=max(origin.y,0.01);
    float day=smoothstep(-0.19,0.16,sun_dir.y);
    float moon=smoothstep(0.02,0.3,-sun_dir.y);
    vec3 light=sun_dir.y>=0.0?sun_dir:-sun_dir;
    vec3 solar_t=atmosphere_transmission(2.0,sun_dir.y);
    vec2 interval=cloud_shell(origin,dir,CLOUD_BASE,mix(3.9,6.15,smoothstep(0.65,0.98,weather.x)));
    vec4 high=cirrus_cloud(origin,dir,weather,sun_dir,day);
    vec4 low=vec4(0.0);
    if(interval.y>interval.x) {
        float span=interval.y-interval.x;
        float spacing=span/float(cloud_step_budget(quality));
        // The base volume repeats every 2km with a 32-voxel grid; its
        // coarse billows span roughly 0.25–0.5km. Fade unresolved paths
        // into the column integral well before sampling becomes visibly
        // under-resolved. This also applies to downward views from flight.
        float distant=max(smoothstep(9.0,25.0,interval.x),
            smoothstep(0.12,0.24,spacing));
        if(distant>0.001)low=far_cloud(origin,dir,interval,weather,light,solar_t,day,moon);
        if(distant<0.999) {
            float jitter=textureLod(cloud_jitter_map,pixel_uv*vec2(12.0,8.0),0.0).r;
            vec4 near_cloud=raymarch_cloud(origin,dir,interval,weather,light,solar_t,day,moon,quality,jitter);
            low=mix(near_cloud,low,distant);
        }
    }
    vec4 result=low+high*(1.0-low.a);
    // When flying above the low deck, the nearer cirrus layer must be
    // composited first for downward views.
    if(cloud_altitude(origin)>9.0 && dir.y<0.0)result=high+low*(1.0-high.a);
    vec4 shafts=atmospheric_shafts(origin,dir,weather,sun_dir,quality,day);
    return shafts+result*(1.0-shafts.a);
}

vec3 composite_predator_clouds(vec3 air,vec3 dir,vec4 weather,vec3 sun_dir,vec4 clouds) {
    float km=max(cloud_altitude(predator_sky_camera*0.001),0.0);
    float transmission=1.0-clamp(clouds.a,0.0,1.0);
    vec3 diffuse=(air+solar_glow(dir,sun_dir,weather,km))*transmission+clouds.rgb;
    return diffuse_sky_shoulder(diffuse)+solar_disk(dir,sun_dir,weather,km)*transmission;
}
