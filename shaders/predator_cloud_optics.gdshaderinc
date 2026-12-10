// Shared sky and ground cloud shadow geometry, in kilometres.
uniform sampler2D cloud_weather_map : repeat_enable, filter_linear_mipmap;
const float CLOUD_PLANET_RADIUS=6360.0;
const float CLOUD_BASE=1.15;
// Five broad cells per 16km tile give local kilometre-scale clouds.
const float CLOUD_WEATHER_PERIOD=16.0;

float cloud_altitude(vec3 p) {
    float d=dot(p,p)+2.0*CLOUD_PLANET_RADIUS*p.y;
    return d/(sqrt(max(CLOUD_PLANET_RADIUS*CLOUD_PLANET_RADIUS+d,1.0))+CLOUD_PLANET_RADIUS);
}

vec2 cloud_sphere(vec3 o,vec3 d,float height) {
    float b=dot(o,d)+CLOUD_PLANET_RADIUS*d.y;
    float c=dot(o,o)+2.0*CLOUD_PLANET_RADIUS*(o.y-height)-height*height;
    float disc=b*b-c;
    if(disc<0.0)return vec2(1.0,-1.0);
    float s=sqrt(disc),q=-b-(b>=0.0?s:-s);
    if(abs(q)<0.00001)return vec2(-b-s,-b+s);
    float t=c/q;
    return vec2(min(q,t),max(q,t));
}

vec4 cloud_weather_at(vec2 xz,float lod) {
    return textureLod(cloud_weather_map,xz/CLOUD_WEATHER_PERIOD+predator_sky_drift,lod);
}

float cloud_threshold(vec4 weather) {
    return mix(0.78,0.26,pow(clamp(weather.x,0.0,1.0),0.68))+(1.0-weather.z)*0.13;
}

float column_optical_depth(vec2 xz,vec4 weather,float lod) {
    vec4 field=cloud_weather_at(xz,lod);
    float mask=smoothstep(cloud_threshold(weather)-0.10,cloud_threshold(weather)+0.12,field.r);
    return mask*weather.z*mix(1.7,5.4,field.g)*smoothstep(0.0,0.35,weather.x);
}


float projected_cloud_transmission(vec3 p,vec3 light,vec4 weather,float lod) {
    if(weather.x<=0.001 || light.y<=0.045 || cloud_altitude(p)>CLOUD_BASE+0.55)return 1.0;
    vec2 hit=cloud_sphere(p,light,CLOUD_BASE+0.55);
    if(hit.y<=0.0)return 1.0;
    vec3 q=p+light*hit.y;
    float depth=column_optical_depth(q.xz,weather,lod);
    return mix(1.0,exp(-depth/max(light.y,0.14)),smoothstep(0.045,0.16,light.y));
}
