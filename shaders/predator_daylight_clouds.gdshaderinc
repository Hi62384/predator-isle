// World-space spherical cloud shells in km. Continuous Perlin-Worley
// volume, separate erosion and curl-distorted weather/type map.
uniform sampler2D cloud_volume_atlas : repeat_disable, filter_linear;
uniform sampler3D cloud_volume_filtered : repeat_enable, filter_linear_mipmap;
uniform sampler2D cloud_jitter_map : repeat_enable, filter_nearest;
#include "res://shaders/predator_cloud_optics.gdshaderinc"

vec2 cloud_shell_interval(vec3 o,vec3 d,float bottom,float top,bool include_far_segment) {
    vec2 outer=cloud_sphere(o,d,top);
    float near=max(0.0,outer.x),far=min(110.0,outer.y);
    vec2 ground=cloud_sphere(o,d,0.0);
    if(ground.y>0.0&&ground.x>0.0)far=min(far,ground.x);
    if(far<=near)return vec2(1.0,-1.0);
    vec2 inner=cloud_sphere(o,d,bottom);
    if(inner.y>near && inner.x<far) {
        if(inner.x<=near)near=max(near,inner.y);
        else if(include_far_segment){
            // As the far segment appears through the ray's range limit,
            // grow its share continuously instead of changing the sample
            // range discontinuously at the first visible texel.
            float far_share=smoothstep(0.0,12.0,far-inner.y);
            far=mix(inner.x,far,far_share);
        }else far=inner.x;
    }
    return vec2(near,far);
}

vec2 cloud_shell(vec3 o,vec3 d,float bottom,float top) {
    return cloud_shell_interval(o,d,bottom,top,false);
}

vec2 cloud_volume_shell(vec3 o,vec3 d,float top) {
    // Density is zero in the hollow part of the shell. Retaining the far
    // side lets a grazing ray enter and leave that hollow continuously.
    // Cutting at the first inner hit removed the entire far cloud at once.
    return cloud_shell_interval(o,d,CLOUD_BASE,top,true);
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
    int taps=quality>=2.5?4:(quality>=1.5?3:2);
    // Near taps resolve the lit edges; longer taps account for shadowing
    // deep inside the billow without an unbounded second ray march.
    float distance_along=0.0;
    float ds=quality>=1.5?0.20:0.30;
    for(int i=0;i<5;i++) {
        if(i>=taps)break;
        vec3 q=p+sun_dir*(distance_along+0.5*ds);
        optical+=cloud_density(q,weather,0.48+float(i)*0.39,0.0,ds*0.43)*ds*4.6;
        distance_along+=ds;
        ds*=2.15;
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
// Fixed quality budgets prevent neighboring rays from acquiring different
// interval counts when their path lengths cross an integer threshold.
// Jittered stratified integration follows Beer-Lambert transmittance at each
// sample instead of shading a whole thick interval at its density centroid.
int cloud_step_budget(float quality) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    return quality<0.5?28:(quality<1.5?64:(quality<2.5?88:112));
#else
    return quality<0.5?28:(quality<1.5?56:(quality<2.5?80:112));
#endif
}

vec4 raymarch_cloud(vec3 origin,vec3 dir,vec2 interval,vec4 weather,vec3 light,
                   vec3 solar_t,float day,float moon,float quality,float jitter,float pixel_cone,float depth_limit) {
    float span=interval.y-interval.x;
    if(span<=0.0)return vec4(0.0);
    float camera_altitude=cloud_altitude(origin);
    // The stratosphere cannot resolve the close voxel erosion scale.
    // Keep the analytic density envelope but reduce its integration budget.
    float far_deck=smoothstep(8.5,14.0,camera_altitude);
    int max_steps=int(mix(float(cloud_step_budget(quality)),12.0,far_deck));
    float flight=smoothstep(.85,1.55,camera_altitude);
    float curve=clamp(log2(max(span/(float(max_steps)*.065),1.0))*mix(.62,.46,flight),.001,2.8);
    float inverse_curve=1.0/(exp(curve)-1.0);
    vec3 accum=vec3(0.0);
    float transmission=1.0;
    float alignment=clamp(dot(dir,light),-1.0,1.0);
    float start=interval.x;
    float start_altitude=cloud_altitude(origin+dir*start);
    for(int i=0;i<128;i++) {
        if(i>=max_steps || transmission<.008 || start>=depth_limit)break;
        float u=float(i+1)/float(max_steps);
        float finish=min(depth_limit,interval.x+span*(exp(u*curve)-1.0)*inverse_curve);
        float ds=finish-start;
        vec3 midpoint=origin+dir*((start+finish)*.5);
        // Decorrelate successive strata in world space. A translating or
        // turning camera should not drag a screen-pixel noise field across
        // the same cloud. Retain a small dither for quantization and ties.
        float phase=dot(midpoint,vec3(2.31,1.73,1.19))+float(i)*3.883222;
        float screen_dither=fract(jitter+float(i)*.618033989)-.5;
        float sample_jitter=.42*sin(phase)+.12*screen_dither;
        float pair_weight=smoothstep(.09,.24,ds);
        float sample_offset=mix(.5,.24,pair_weight)+mix(.68,.34,pair_weight)*sample_jitter;
        float t=mix(start,finish,sample_offset);
        vec3 p=origin+dir*t;
        float pixel_span=t*pixel_cone;
        float footprint=max(ds*mix(.82,1.06,flight),pixel_span*1.15);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
        // Grazing rays through the low deck cross long intervals. Filter to
        // the interval's support before evaluating the nonlinear density.
        footprint=max(footprint,ds*mix(1.0,1.55,flight*(1.0-smoothstep(.18,.55,abs(dir.y)))));
#endif
        float shell_slope=max(abs(dir.y+(dot(origin,dir)+t)/CLOUD_PLANET_RADIUS),.06);
        float weather_footprint=max(ds*length(dir.xz),pixel_span/shell_slope);
        float lod=clamp(log2(max(weather_footprint*16.0,1.0)),0.0,8.0);
        float detail=(quality<.5?0.0:1.0)*(1.0-far_deck)*(1.0-smoothstep(.075,.28,footprint));
        float end_altitude=cloud_altitude(origin+dir*finish);
        float midpoint_altitude=cloud_altitude(origin+dir*((start+finish)*.5));
        float density=cloud_density_interval(p,weather,lod,detail,footprint,
            start_altitude,midpoint_altitude,end_altitude);
        if(pair_weight>.001){
            // Paired strata remove repeated far ridges without trading them
            // for strong screen-space grain. Lighting still evaluates once.
            vec3 second=origin+dir*mix(start,finish,1.0-sample_offset);
            float second_density=cloud_density_interval(second,weather,lod,detail,footprint,
                start_altitude,midpoint_altitude,end_altitude);
            density=mix(density,(density+second_density)*.5,pair_weight);
            p=mix(p,midpoint,pair_weight);
        }
        start=finish;
        start_altitude=end_altitude;
        if(density<.00015)continue;
        // Use filtered column lighting for distant/wide samples, avoiding
        // an expensive secondary ray per unresolved density stratum.
        float broad_light=max(far_deck,max(smoothstep(.16,.52,footprint),smoothstep(4.0,12.0,t)));
        float optical=0.0;
        if(broad_light<.999)optical=cloud_light_depth(p,light,weather,quality);
        if(broad_light>.001)optical=mix(optical,
            column_optical_depth(p.xz+light.xz*.8,weather,lod)*.65,broad_light);
        vec3 color=cloud_source(optical,density,cloud_altitude(p),alignment,weather,solar_t,day,moon);
        float alpha=1.0-exp(-density*4.5*ds);
        float visibility=exp(-t*(.018+weather.y*.012));
        vec3 distant_air=mix(vec3(.014,.023,.045),vec3(.30,.43,.58)*weather.w,day);
        accum+=transmission*alpha*mix(distant_air,color,visibility);
        transmission*=1.0-alpha;
    }
    return vec4(accum,1.0-transmission);
}

vec4 cirrus_cloud(vec3 origin,vec3 dir,vec4 weather,vec3 sun_dir,float day,float depth_limit) {
    vec2 hit=cloud_shell(origin,dir,7.2,9.0);
    hit.y=min(hit.y,depth_limit);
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
    alpha*=smoothstep(0.0,1.8,hit.y-hit.x);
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
    vec2 hit=cloud_volume_shell(origin,dir,mix(3.9,6.15,smoothstep(.65,.98,weather.x)));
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
    float altitude=cloud_altitude(origin);
    float angular_gate=smoothstep(.10,.34,dir.y)*smoothstep(.43,.90,align);
    float sun_gate=smoothstep(.035,.16,sun_dir.y);
    float below_cloud=1.0-smoothstep(CLOUD_BASE-.25,CLOUD_BASE+.10,altitude);
    float gate=angular_gate*angular_gate*sun_gate*below_cloud*day;
    if(!sky_cloud_shafts||quality<.5||gate<.0001||weather.z<.12)return vec4(0.0);
    vec2 base_hit=cloud_sphere(origin,dir,CLOUD_BASE);
    float length_ray=min(max(base_hit.y,0.0),15.0);
    if(length_ray<=0.0)return vec4(0.0);
    // Integrate illuminated aerosol density along the ray. A smooth
    // weighted variance replaces unstable min/max shadow samples.
    float first=0.0,second=0.0,weight_sum=0.0;
    int taps=quality>=2.5?16:(quality>=1.5?12:10);
    for(int i=0;i<16;i++) {
        if(i>=taps)break;
        float t=(float(i)+.5)/float(taps)*length_ray;
        vec3 p=origin+dir*t;
        float v=shaft_sun_visibility(p,sun_dir,weather,mix(.7,1.7,smoothstep(1.0,12.0,t)));
        float weight=exp(-max(cloud_altitude(p),0.0)/1.8)*exp(-t*.04);
        first+=v*weight;second+=v*v*weight;weight_sum+=weight;
    }
    float visibility=first/max(weight_sum,.0001);
    float deviation=sqrt(max(0.0,second/max(weight_sum,.0001)-visibility*visibility));
    float contrast=smoothstep(.015,.24,deviation)*smoothstep(.025,.42,visibility)*
        (1.0-smoothstep(.86,1.0,visibility));
    // Bounded forward scattering, no hard angular cone or bright sheet.
    float phase=clamp(.25/pow(max(.20,1.36-1.2*align),1.5),0.0,1.0);
    float strength=gate*contrast*phase*(1.0-smoothstep(.90,1.0,weather.x));
    float alpha=min(.48,(1.0-exp(-length_ray*.25))*strength*2.0);
    vec3 solar_t=atmosphere_transmission(max(altitude,0.0),sun_dir.y);
    vec3 scattering=mix(vec3(.04,.06,.09),vec3(.39,.43,.48)+solar_t*.32,visibility);
    return vec4(scattering*alpha,alpha);
}

// Both passes sample the horizon band. Split optical depth so a ray
// without opaque geometry keeps the same total attenuation across the handoff.
float cloud_scene_background_share(float elevation) {
    return 1.0-smoothstep(-.04,.055,elevation);
}

vec4 cloud_optical_share(vec4 layer,float share) {
    if(share>=1.0)return layer;
    if(share<=0.0||layer.a<=0.0)return vec4(0.0);
    float alpha=1.0-pow(max(1.0-layer.a,.00001),share);
    return vec4(layer.rgb*(alpha/layer.a),alpha);
}

vec4 predator_cloud_layer(vec3 dir,vec4 weather,vec3 sun_dir,float quality,vec2 pixel_uv,bool depth_composite_active) {
    // Derivatives must precede the varying early-out. Do not integrate
    // downward sky rays a second time when the depth-aware pass owns them.
    float pixel_cone=max(length(dFdx(dir)),length(dFdy(dir)));
    vec2 pixel=pixel_uv/max(fwidth(pixel_uv),vec2(0.000001));
    float sky_share=depth_composite_active?1.0-cloud_scene_background_share(dir.y):1.0;
    if(weather.x<=.001||sky_share<=0.0)return vec4(0.0);
    vec3 origin=predator_sky_camera*0.001;
    origin.y=max(origin.y,0.01);
    float day=smoothstep(-0.19,0.16,sun_dir.y);
    vec3 moon_dir=normalize(predator_sky_moon);
    float moon=smoothstep(0.02,0.3,moon_dir.y)*(0.5-0.5*dot(sun_dir,moon_dir));
    vec3 light=sun_dir.y>=0.0?sun_dir:moon_dir;
    vec3 solar_t=atmosphere_transmission(2.0,sun_dir.y);
    vec2 interval=cloud_volume_shell(origin,dir,mix(3.9,6.15,smoothstep(0.65,0.98,weather.x)));
    vec4 high=cirrus_cloud(origin,dir,weather,sun_dir,day,110.0);
    vec4 low=vec4(0.0);
    if(interval.y>interval.x) {
        // Native pixel coordinates keep the stable blue-noise pattern at
        // one sample per pixel at every viewport size and quality tier.
        float jitter=textureLod(cloud_jitter_map,(floor(pixel)+0.5)/64.0,0.0).r;
        low=raymarch_cloud(origin,dir,interval,weather,light,solar_t,day,moon,quality,jitter,pixel_cone,interval.y);
    }
    vec4 result=low+high*(1.0-low.a);
    // When flying above the low deck, the nearer cirrus layer must be
    // composited first for downward views.
    if(cloud_altitude(origin)>9.0 && dir.y<0.0)result=high+low*(1.0-high.a);
    vec4 shafts=atmospheric_shafts(origin,dir,weather,sun_dir,quality,day);
    // Scattered light is additive and cannot change cloud optical alpha.
    result=cloud_optical_share(result,sky_share);
    return vec4(result.rgb+shafts.rgb*mix(1.0,.18,result.a)*sky_share,result.a);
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
