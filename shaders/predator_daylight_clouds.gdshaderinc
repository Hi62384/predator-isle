// World-space spherical cloud shells in km. Continuous Perlin-Worley
// volume, separate erosion and curl-distorted weather/type map.
uniform sampler2D cloud_volume_atlas : repeat_disable, filter_linear;
uniform sampler3D cloud_volume_filtered : repeat_enable, filter_linear_mipmap;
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

vec3 volume_noise(vec3 uvw,float footprint) {
    // Actual 3D mip levels average all axes. Fading unfiltered noise to a
    // constant cannot remove the slice contours before that fade completes.
    float lod=clamp(log2(max(footprint*32.0,1.0)),0.0,5.0);
    return textureLod(cloud_volume_filtered,uvw+vec3(0.5/32.0),lod).rgb;
}

float cloud_top(vec4 field,vec4 weather,float mask) {
    float storm=smoothstep(0.66,0.98,weather.x);
    float tower=smoothstep(0.30,0.74,field.g);
    float thick=mix(0.72,2.75,tower)*mix(0.58,1.0,mask);
    thick=mix(thick,mix(1.3,4.9,tower),storm);
    return CLOUD_BASE+thick;
}

// Analytic integral of a smooth density envelope. Each ray segment covers
// its entire height range; shallow rays cannot skip a layer or expose a stack
// of camera-centred sampling shells.
float cloud_smooth_integral(float a,float b,float h) {
    float t=clamp((h-a)/(b-a),0.0,1.0);
    return (b-a)*t*t*t*(1.0-0.5*t)+max(h-b,0.0);
}
float cloud_profile_integral(float h,float strat) {
    return cloud_smooth_integral(0.0,mix(0.28,0.17,strat),h)-
        cloud_smooth_integral(mix(0.46,0.70,strat),1.0,h);
}
float cloud_profile_average(float a,float b,float strat) {
    if(abs(b-a)<0.001) {
        float h=0.5*(a+b);
        return smoothstep(0.0,mix(0.28,0.17,strat),h)-
            smoothstep(mix(0.46,0.70,strat),1.0,h);
    }
    return clamp((cloud_profile_integral(b,strat)-cloud_profile_integral(a,strat))/(b-a),0.0,1.0);
}

float cloud_density_interval(vec3 p,vec4 weather,float lod,float detail,float footprint,
                             float start_altitude,float midpoint_altitude,float end_altitude) {
    float altitude=cloud_altitude(p);
    if(max(altitude,max(start_altitude,end_altitude))<CLOUD_BASE ||
        min(altitude,min(start_altitude,end_altitude))>6.05)return 0.0;
    vec4 field=cloud_weather_at(p.xz,lod);
    float threshold=cloud_threshold(weather);
    float mask=smoothstep(threshold-0.09,threshold+0.13,field.r);
    if(mask<0.006)return 0.0;
    vec2 warp=(field.ba-0.5)*0.28;
    vec3 uvw=p/2.0+vec3(predator_sky_drift.x*8.0+warp.x,0.0,predator_sky_drift.y*8.0+warp.y);
    // The base octave itself must be filtered when the sample stratum
    // spans several billows; suppressing only the erosion octave aliases.
    vec3 noise=volume_noise(uvw,footprint*0.5);
    // A lifted condensation level with irregular billows, NOT a hard
    // planar bottom and a hard cutout from the 2D weather texture.
    // Coarser ray intervals integrate the same volume at lower frequency;
    // don't allow unresolved condensation-boundary perturbations to alias.
    float morphology=1.0-smoothstep(.055,.23,footprint);
    float base_lift=0.20*(1.0-mask)+mix(.24,.31,morphology)*(1.0-noise.g)+0.08*field.g;
    float thickness=max(cloud_top(field,weather,mask)-CLOUD_BASE-base_lift,0.18);
    float hm=(midpoint_altitude-CLOUD_BASE-base_lift)/thickness;
    float h0=(start_altitude-CLOUD_BASE-base_lift)/thickness;
    float h1=(end_altitude-CLOUD_BASE-base_lift)/thickness;
    float strat=smoothstep(0.62,0.97,weather.x)*(1.0-smoothstep(0.32,0.72,field.g));
    // These are equal *geometric* half intervals. The noise/shadow sample
    // may be jittered, but must not move the integration midpoint and give
    // unequal lengths an incorrect equal weight (a source of cloud grain).
    float profile=0.5*(cloud_profile_average(h0,hm,strat)+cloud_profile_average(hm,h1,strat));
    if(profile<0.004)return 0.0;
    // Contrast the actual 3D Perlin-Worley field; do not let a saturated
    // horizontal coverage mask turn the whole volume into an opaque plate.
    float shape=(noise.r-0.5)*mix(1.60,1.72,morphology)+0.5+(mask-0.5)*mix(.32,.30,morphology)-(1.0-profile)*0.25;
    if(detail>0.0) {
        vec3 erosion=volume_noise(uvw*3.0+vec3(0.31,0.17,0.57),footprint*1.5);
        float edge=1.0-smoothstep(mix(.62,.55,morphology),mix(.94,.91,morphology),shape);
        // Erode the actual 3D silhouette into billows. Higher frequency
        // detail disappears with the ray footprint, not with camera altitude.
        shape-=(1.0-erosion.g)*mix(.10,.17,morphology)*detail*edge;
        shape+=(erosion.r-0.5)*0.10*detail*morphology;
        shape+=(erosion.b-0.5)*mix(.035,.065*edge,morphology)*detail;
        if(detail>.32&&footprint<.12){
            vec3 small=volume_noise(uvw*6.5+vec3(.71,.24,.13),footprint*3.25);
            shape-=(1.0-small.g)*.085*edge*detail*(1.0-smoothstep(.055,.12,footprint));
        }
    }
    return smoothstep(mix(.29,.31,morphology),mix(.78,.74,morphology),shape)*profile*mask*weather.z;
}

float cloud_density(vec3 p,vec4 weather,float lod,float detail,float footprint) {
    float altitude=cloud_altitude(p);
    return cloud_density_interval(p,weather,lod,detail,footprint,altitude,altitude,altitude);
}

float cloud_light_depth(vec3 p,vec3 sun_dir,vec4 weather,float quality) {
    float optical=0.0;
    int taps=quality>=2.5?5:(quality>=1.5?4:3);
    // Near taps resolve the lit edges; longer taps account for shadowing
    // deep inside the billow without an unbounded second ray march.
    float distance_along=0.0;
    float ds=quality>=1.5?0.15:0.21;
    for(int i=0;i<5;i++) {
        if(i>=taps)break;
        vec3 q=p+sun_dir*(distance_along+0.5*ds);
        optical+=cloud_density(q,weather,0.48+float(i)*0.39,0.0,ds*0.43)*ds*4.6;
        distance_along+=ds;
        ds*=1.93;
    }
    return optical;
}

float solar_visibility(vec3 sun_dir,vec4 weather) {
    return smoothstep(-0.018,0.008,sun_dir.y);
}

vec3 solar_disk(vec3 dir,vec3 sun_dir,vec4 weather,float km) {
    float mu=dot(dir,sun_dir);
    // Keep a defined core; surrounding angular glare supplies the apparent
    // brightness instead of turning the sun into an oversized opaque ball.
    float disk=smoothstep(0.999880,0.999948,mu);
    vec3 trans=atmosphere_transmission(km,sun_dir.y);
    return vec3(16.0)*trans*disk*solar_visibility(sun_dir,weather);
}

vec3 solar_glow(vec3 dir,vec3 sun_dir,vec4 weather,float km,float core,float transmission) {
    float mu=max(dot(dir,sun_dir),0.0);
    vec3 trans=atmosphere_transmission(km,sun_dir.y);
    // A tight HDR aureole, a broad aerosol halo and a soft intermediate
    // shoulder. This analytic glare remains present in GLES3 without bloom.
    float haze=0.72+weather.y*1.4;
    return trans*(pow(mu,11000.0)*2.9*core+(pow(mu,1200.0)*0.74
        +pow(mu,170.0)*0.25*haze+pow(mu,28.0)*0.045*haze)*transmission)*solar_visibility(sun_dir,weather);
}

vec3 diffuse_sky_shoulder(vec3 c) {
    float peak=max(c.r,max(c.g,c.b));
    if(peak<=0.53)return c;
    return c*(0.53+0.17*(1.0-exp(-(peak-0.53)/0.17)))/peak;
}

vec3 cloud_source(float optical,float density,float height,float alignment,vec4 weather,
                  vec3 solar_t,float day,float moon) {
    float direct=exp(-optical);
    float ms=exp(-optical*0.47);
    float storm=smoothstep(0.65,0.99,weather.x);
    float h=clamp((height-CLOUD_BASE)/2.5,0.0,1.0);
    // Blue skylight and ground bounce are weaker at the thick shaded base.
    // Do not light opaque, thick and thin clouds with the same gray value.
    vec3 ambient=mix(vec3(0.027,0.047,0.074),vec3(0.14,0.18,0.24),h);
    ambient*=mix(0.45,1.0,ms)*mix(1.0,0.72,storm);
    float powder=1.0-exp(-density*2.0);
    float g=0.63;
    float phase=(1.0-g*g)/pow(max(1.0+g*g-2.0*g*alignment,0.10),1.5);
    float edge=(1.0-smoothstep(0.10,0.58,density))*smoothstep(0.005,0.09,density);
    vec3 sunlight=solar_t*(0.92*direct+0.24*ms*(0.60+0.40*powder)
        +0.085*phase*direct+0.27*edge*pow(max(alignment,0.0),16.0)*ms);
    vec3 color=(ambient+sunlight)*mix(1.0,0.76,storm)*weather.w;
    return mix(vec3(0.003,0.006,0.012)+vec3(0.040,0.052,0.082)*(0.22+0.78*direct)*moon,color,day);
}

// Keep the existing maximum ray budget. Filtering and analytic vertical
// integration allow one density field to cover the entire sky without a
// separate eight-slice far-cloud renderer or a visible near/far morph.
int cloud_step_budget(float quality) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    return quality<0.5?16:(quality<1.5?40:(quality<2.5?56:72));
#else
    return quality<0.5?16:(quality<1.5?32:(quality<2.5?48:72));
#endif
}

vec4 raymarch_cloud(vec3 origin,vec3 dir,vec2 interval,vec4 weather,vec3 light,
                   vec3 solar_t,float day,float moon,float quality,float jitter,float pixel_cone) {
    float span=interval.y-interval.x;
    // Grazing rays viewed from within/above the cloud deck formerly shared
    // the same long sampling strata as ground views. Spend a bounded extra
    // budget there only; short vertical rays and normal ground views retain
    // their original interval count.
    float flight=smoothstep(.85,1.55,cloud_altitude(origin));
    float extra=flight*smoothstep(2.0,8.0,span)*(quality<0.5?8.0:24.0);
    int max_steps=int(clamp(ceil(span/0.075),1.0,float(cloud_step_budget(quality))+extra));
    // Front-load only long paths. Near billows remain resolved while the
    // increasingly broad distant segments use the actual volume mip chain.
    float curve=clamp(log2(max(span/(float(max_steps)*0.075),1.0))*mix(.75,.48,flight),0.001,3.2);
    float inverse_curve=1.0/(exp(curve)-1.0);
    vec3 accum=vec3(0.0);
    float transmission=1.0,visible_alpha=0.0;
    float alignment=clamp(dot(dir,light),-1.0,1.0);
    float start=interval.x;
    float start_altitude=cloud_altitude(origin+dir*start);
    for(int i=0;i<96;i++) {
        if(i>=max_steps || transmission<0.012)break;
        float u=float(i+1)/float(max_steps);
        float finish=interval.x+span*(exp(u*curve)-1.0)*inverse_curve;
        float ds=finish-start;
        // Small, decorrelated offsets avoid a noisy random whole-cell shift.
        // Integral endpoints remain fixed regardless of the sample offset.
        float sample_jitter=fract(jitter+float(i)*0.618033989)-0.5;
        float offset=0.5+sample_jitter*0.14;
        float t=mix(start,finish,offset);
        vec3 p=origin+dir*t;
        float pixel_span=t*pixel_cone;
        float footprint=max(ds*mix(.65,1.18,flight),pixel_span*mix(1.0,1.25,flight));
        // The weather map lies on a curved horizontal shell. Near the
        // horizon a pixel covers much more of that map than its transverse
        // ray cone: account for the grazing projection as well. A fixed
        // angular constant underfiltered wide-FOV and reduced-res views.
        float shell_slope=max(abs(dir.y+(dot(origin,dir)+t)/CLOUD_PLANET_RADIUS),0.06);
        float weather_footprint=max(ds*length(dir.xz)*mix(.65,1.02,flight),pixel_span/shell_slope);
        float lod=clamp(log2(max(weather_footprint*16.0,1.0)),0.0,8.0);
        float detail=(quality<0.5?0.0:1.0)*(1.0-smoothstep(0.075,0.25,footprint));
        float end_altitude=cloud_altitude(origin+dir*finish);
        float midpoint_altitude=cloud_altitude(origin+dir*((start+finish)*0.5));
        // Integrate the nonlinear weather/height density, not just its
        // vertical envelope. Two Gauss nodes remove the coherent radial
        // comb left by one point per interval, without another shadow ray.
        // Interpolate from two-node Gaussian quadrature to the actual
        // three-node rule, preserving symmetric sample positions and weights.
        float three=flight*smoothstep(.12,.36,ds);
        float mid_weight=three*(4.0/9.0);
        float node=mix(.2113248654,.1127016654,three)+
            sample_jitter*mix(.055,mix(.22,.30,flight),smoothstep(.15,1.0,ds));
        vec3 near_point=origin+dir*(start+ds*node);
        vec3 far_point=origin+dir*(start+ds*(1.0-node));
        float near_density=cloud_density_interval(near_point,weather,lod,detail,footprint,
            start_altitude,midpoint_altitude,end_altitude);
        float far_density=cloud_density_interval(far_point,weather,lod,detail,footprint,
            start_altitude,midpoint_altitude,end_altitude);
        float density=0.5*(near_density+far_density);
        float far_weight=far_density/max(near_density+far_density,0.000001);
        float source_density=mix(near_density,far_density,far_weight);
        t=mix(start+ds*node,start+ds*(1.0-node),far_weight);
        // Broad strata in grazing flight views get a third quadrature node.
        // A symmetric blend of the two-point and three-point integrals avoids
        // popping at altitude/footprint boundaries; lighting still runs once.
        if(mid_weight>.001){
            float mid_t=mix(start,finish,.5);
            float mid_density=cloud_density_interval(origin+dir*mid_t,weather,lod,detail,footprint,
                start_altitude,midpoint_altitude,end_altitude);
            float mixed=mix(density,mid_density,mid_weight);
            float w=mid_density*mid_weight/max(mixed,.000001);
            t=mix(t,mid_t,w);
            source_density=mix(source_density,mid_density,w);
            density=mixed;
        }
        p=origin+dir*t;
        start=finish;
        start_altitude=end_altitude;
        if(density<0.0002)continue;
        float broad_light=max(smoothstep(mix(.24,.18,flight),mix(.58,.42,flight),footprint),smoothstep(10.0,20.0,t));
        float optical=0.0;
        if(broad_light<0.999)optical=cloud_light_depth(p,light,weather,quality);
        if(broad_light>0.001)optical=mix(optical,
            column_optical_depth(p.xz+light.xz*0.8,weather,lod)*0.65,broad_light);
        // One illumination query follows the integrated density centroid;
        // an empty midpoint must not shade a cloud on either interval side.
        vec3 color=cloud_source(optical,source_density,cloud_altitude(p),alignment,weather,solar_t,day,moon);
        float alpha=1.0-exp(-density*4.5*ds);
        float visibility=exp(-t*(0.018+weather.y*0.012));
        float weight=transmission*alpha*visibility;
        vec3 distant_air=mix(vec3(.014,.023,.045),vec3(.30,.43,.58)*weather.w,day);
        accum+=weight*color+transmission*alpha*(1.0-visibility)*distant_air;
        // Optical occlusion is independent of aerial perspective.
        visible_alpha+=transmission*alpha;
        transmission*=1.0-alpha;
    }
    return vec4(accum,visible_alpha);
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

// Direct optical depth along the exact full-resolution solar ray. Only the
// small angular aureole evaluates this density-only march; it cannot inherit
// a bright hole from the upsampled half/quarter-resolution diffuse pass.
float cloud_direct_solar_transmission(vec3 dir,vec4 weather){
    if(weather.x<=.001)return 1.0;
    vec3 origin=predator_sky_camera*.001;
    origin.y=max(origin.y,.01);
    vec2 hit=cloud_shell(origin,dir,CLOUD_BASE,mix(3.9,6.15,smoothstep(.65,.98,weather.x)));
    if(hit.y<=hit.x)return 1.0;
    float span=hit.y-hit.x;
    int steps=int(clamp(ceil(span/.095),12.0,48.0));
    float ds=span/float(steps),optical=0.0;
    float footprint=max(.045,ds*.6);
    float lod=clamp(log2(max(ds*length(dir.xz)*16.0,1.0)),0.0,8.0);
    for(int i=0;i<48;i++){
        if(i>=steps||optical>6.0)break;
        float a=hit.x+float(i)*ds,b=a+ds,m=(a+b)*.5;
        float h0=cloud_altitude(origin+dir*a),hm=cloud_altitude(origin+dir*m),h1=cloud_altitude(origin+dir*b);
        float d0=cloud_density_interval(origin+dir*(a+ds*.2113248654),weather,lod,1.0,footprint,h0,hm,h1);
        float d1=cloud_density_interval(origin+dir*(a+ds*.7886751346),weather,lod,1.0,footprint,h0,hm,h1);
        optical+=(d0+d1)*2.25*ds;
    }
    return exp(-optical);
}

// Cloud-shadow sampling through the cloud's depth rather than one projected
// horizontal mask. Smooth penumbrae come from the angular footprint itself.
float shaft_sun_visibility(vec3 p,vec3 light,vec4 weather,float lod){
    vec2 lower=cloud_sphere(p,light,CLOUD_BASE+.30);
    vec2 upper=cloud_sphere(p,light,CLOUD_BASE+1.20);
    if(lower.y<=0.0||upper.y<=0.0)return 1.0;
    float a=column_optical_depth((p+light*lower.y).xz,weather,lod);
    float b=column_optical_depth((p+light*upper.y).xz,weather,lod+.32);
    return exp(-mix(a,b,.38)/max(light.y,.16));
}

// Actual cloud-shadow sampling along the below-cloud atmospheric ray.
// Broader column optical depths match the weather field and are stable at
// distance. No arbitrary radial image, curtain, or horizon projection clamp.
vec4 atmospheric_shafts(vec3 origin,vec3 dir,vec4 weather,vec3 sun_dir,float quality,float day) {
    float align=dot(dir,sun_dir);
    if(!sky_cloud_shafts||quality<0.5||sun_dir.y<0.045||dir.y<0.105||align<0.52||weather.z<0.20||cloud_altitude(origin)>CLOUD_BASE)return vec4(0.0);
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
        float v=shaft_sun_visibility(p,sun_dir,weather,mix(.35,1.1,smoothstep(2.0,12.0,t)));
        float weight=exp(-max(cloud_altitude(p),0.0)/1.8)*exp(-t*0.04);
        visibility+=v*weight;weight_sum+=weight;
        minimum=min(minimum,v);maximum=max(maximum,v);
    }
    visibility/=max(weight_sum,0.0001);
    float edge_contrast=smoothstep(0.025,0.38,maximum-minimum);
    float contrast=edge_contrast*smoothstep(0.035,0.58,visibility)*
        (1.0-smoothstep(0.96,1.0,visibility));
    // A uniform column of lit or shadowed air must never become a ray.
    // Concentrate the boost in bright channels adjacent to opaque shadows.
    contrast*=mix(.55,1.0,smoothstep(.13,.64,maximum-minimum));
    // Only rays crossing cloud-shadow edges can produce shafts. Uniform
    // clear or overcast columns cannot turn the horizon into a curtain.
    // Keep the near-horizontal ray free of shaft radiance; the long grazing
    // path is dominated by the existing atmospheric haze. The cubic angular
    // transition avoids a hard sheet at the lower boundary.
    float horizon_gate=smoothstep(.12,.32,dir.y);
    float strength=horizon_gate*horizon_gate*smoothstep(0.52,0.90,align)*
        pow(max(align,0.0),1.7)*contrast*(1.0-smoothstep(0.90,1.0,weather.x))*day*
        smoothstep(.045,.12,sun_dir.y);
    float alpha=(1.0-exp(-length_ray*0.25))*strength*1.8;
    vec3 solar_t=atmosphere_transmission(max(cloud_altitude(origin),0.0),sun_dir.y);
    vec3 scattering=mix(vec3(0.025,0.047,0.085),vec3(0.39,0.43,0.48)+solar_t*0.32,visibility);
    return vec4(scattering*alpha,alpha);
}

vec4 predator_cloud_layer(vec3 dir,vec4 weather,vec3 sun_dir,float quality,vec2 pixel_uv) {
    // Evaluate derivatives outside varying ray/coverage control flow.
    float pixel_cone=max(length(dFdx(dir)),length(dFdy(dir)));
    if(weather.x<=0.001)return vec4(0.0);
    vec3 origin=predator_sky_camera*0.001;
    origin.y=max(origin.y,0.01);
    float day=smoothstep(-0.19,0.16,sun_dir.y);
    vec3 moon_dir=normalize(predator_sky_moon);
    float moon=smoothstep(0.02,0.3,moon_dir.y)*(0.5-0.5*dot(sun_dir,moon_dir));
    vec3 light=sun_dir.y>=0.0?sun_dir:moon_dir;
    vec3 solar_t=atmosphere_transmission(2.0,sun_dir.y);
    vec2 interval=cloud_shell(origin,dir,CLOUD_BASE,mix(3.9,6.15,smoothstep(0.65,0.98,weather.x)));
    vec4 high=cirrus_cloud(origin,dir,weather,sun_dir,day);
    vec4 low=vec4(0.0);
    if(interval.y>interval.x) {
        // Native pixel coordinates keep the stable blue-noise pattern at
        // one sample per pixel at every viewport size and quality tier.
        vec2 pixel=pixel_uv/max(fwidth(pixel_uv),vec2(0.000001));
        float jitter=textureLod(cloud_jitter_map,(floor(pixel)+0.5)/64.0,0.0).r;
        low=raymarch_cloud(origin,dir,interval,weather,light,solar_t,day,moon,quality,jitter,pixel_cone);
    }
    vec4 result=low+high*(1.0-low.a);
    // When flying above the low deck, the nearer cirrus layer must be
    // composited first for downward views.
    if(cloud_altitude(origin)>9.0 && dir.y<0.0)result=high+low*(1.0-high.a);
    vec4 shafts=atmospheric_shafts(origin,dir,weather,sun_dir,quality,day);
    // Scattered light is additive and cannot change cloud optical alpha.
    return vec4(result.rgb+shafts.rgb*(0.85+0.15*(1.0-result.a)),result.a);
}

vec3 composite_predator_clouds(vec3 air,vec3 dir,vec4 weather,vec3 sun_dir,vec4 clouds) {
    float km=max(cloud_altitude(predator_sky_camera*0.001),0.0);
    float transmission=1.0-clamp(clouds.a,0.0,1.0);
    vec3 diffuse=air*transmission+clouds.rgb;
    // Dense cloud opacity extinguishes the HDR disk and its narrow glare,
    // even if interpolated diffuse alpha leaks at a subpixel cloud edge.
    float direct=transmission;
    if(dot(dir,sun_dir)>.99965&&sun_dir.y>-.018)
        direct=min(direct,cloud_direct_solar_transmission(dir,weather));
    float core_visibility=direct*direct*direct*(1.0-smoothstep(.36,.79,1.0-direct));
    if(!sky_direct_sun)core_visibility=0.0;
    vec3 glare=solar_glow(dir,sun_dir,weather,km,core_visibility,transmission);
    return diffuse_sky_shoulder(diffuse)+solar_disk(dir,sun_dir,weather,km)*core_visibility+glare;
}
