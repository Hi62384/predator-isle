shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform sampler2D eye_map:filter_linear_mipmap,repeat_disable;
uniform sampler2D eye_response:filter_linear_mipmap,repeat_disable;
uniform sampler2D eye_normal:hint_normal,filter_linear_mipmap,repeat_disable;
uniform vec3 iris_color=vec3(.4,.28,.17);
uniform vec3 secondary_color=vec3(.28,.47,.52);
uniform bool heterochromia=false;
uniform float iris_size=1.;
uniform float pupil_size=1.;
uniform float sclera=.1;
uniform vec3 left_iris_color=vec3(.4,.28,.17);
uniform vec3 right_iris_color=vec3(.4,.28,.17);
uniform float left_iris_size=1.;
uniform float right_iris_size=1.;
uniform float left_pupil_size=1.;
uniform float right_pupil_size=1.;
uniform float left_sclera=.1;
uniform float right_sclera=.1;
uniform int left_mode=0;
uniform int left_pupil_shape=0;
uniform vec3 left_solid_color=vec3(.47,.79,1.);
uniform vec3 left_pattern_color=vec3(.72,.93,1.);
uniform vec3 left_sclera_color=vec3(1.);
uniform float left_emission=0.;
uniform float left_pattern=.5;
uniform int right_mode=0;
uniform int right_pupil_shape=0;
uniform vec3 right_solid_color=vec3(.47,.79,1.);
uniform vec3 right_pattern_color=vec3(.72,.93,1.);
uniform vec3 right_sclera_color=vec3(1.);
uniform float right_emission=0.;
uniform float right_pattern=.5;
vec3 srgb_to_linear(vec3 c){return mix(c/12.92,pow((c+vec3(.055))/1.055,vec3(2.4)),step(vec3(.04045),c));}
void fragment(){
 vec2 xy=UV*1024.;vec2 center=xy.y<512.?vec2(724.,304.):vec2(300.,728.);
 float size_iris=xy.y>=512.?left_iris_size:right_iris_size;float size_pupil=xy.y>=512.?left_pupil_size:right_pupil_size;float warmth=xy.y>=512.?left_sclera:right_sclera;
 bool left_eye=xy.y>=512.;int mode=left_eye?left_mode:right_mode;int pupil_shape=left_eye?left_pupil_shape:right_pupil_shape;
 vec3 solid_color=left_eye?left_solid_color:right_solid_color;vec3 pattern_color=left_eye?left_pattern_color:right_pattern_color;vec3 sclera_tint=left_eye?left_sclera_color:right_sclera_color;float eye_emission=left_eye?left_emission:right_emission;float pattern_strength=left_eye?left_pattern:right_pattern;
 vec2 delta=xy-center;float radius=length(delta);float boundary=116.*size_iris;float r=radius;
 if(radius<boundary){
  r=radius/size_iris;float pr=36.*size_pupil;
  r=r<pr?r/size_pupil:36.+(r-pr)*80./(116.-pr);
 }else if(radius<220.){r=mix(116.+radius-boundary,radius,smoothstep(boundary,220.,radius));}
 if(pupil_shape!=0 && radius<boundary){r=max(42.,radius/size_iris);}
 vec2 sample_uv=clamp((center+(radius>.001?delta/radius:vec2(0.))*r)/1024.,vec2(0.),vec2(1.));
 vec4 c=texture(eye_map,sample_uv);vec3 response=texture(eye_response,sample_uv).rgb;
 float iris=response.g;float pupil=response.b;float lum=dot(c.rgb,vec3(.2126,.7152,.0722));
 if(pupil_shape!=0){vec2 axis=delta/size_iris;float pr=36.*size_pupil;float cross_axis=pupil_shape==1?abs(axis.x):abs(axis.y);float along=pupil_shape==1?abs(axis.y):abs(axis.x);pupil=(1.-smoothstep(.96,1.04,cross_axis/(pr*.28)+pow(along/(pr*1.75),2.)))*(1.-smoothstep(boundary-1.,boundary+1.,radius));}
 vec3 tint=xy.y>=512.?left_iris_color:right_iris_color;
 // Continuous tissue mask retains pale fibers and dark crypts without chroma-threshold speckles.
 vec3 iris_rgb=tint*(.12+lum*2.8);
 vec3 sclera_rgb=c.rgb*mix(vec3(.91,.95,1.0),vec3(1.0,.82,.65),clamp(warmth,0.,1.))*.94*sclera_tint;
 c.rgb=mix(sclera_rgb,iris_rgb,iris*(1.-pupil));
 c.rgb=mix(c.rgb,vec3(.003,.0025,.002),pupil);
 if(mode==1){float angle=atan(delta.y,delta.x);float pattern=pow(.5+.5*sin(angle*18.+sin(angle*7.)*2.+radius*.055),5.)*pattern_strength*iris*(1.-pupil);c.rgb=mix(c.rgb,pattern_color,pattern);}
 if(mode==2){c.rgb=solid_color;}
 if(c.a<.1){discard;}
 c.rgb=clamp(c.rgb,vec3(0.),vec3(1.));ALBEDO=OUTPUT_IS_SRGB?c.rgb:srgb_to_linear(c.rgb);
 EMISSION=(OUTPUT_IS_SRGB?c.rgb:srgb_to_linear(c.rgb))*eye_emission*(mode==2?1.:iris*(1.-pupil));
 NORMAL_MAP=mode==2?vec3(.5,.5,1.):texture(eye_normal,sample_uv).rgb;NORMAL_MAP_DEPTH=1.;
 ROUGHNESS=mode==2?.18:response.r;SPECULAR=.22;
}
