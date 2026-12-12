shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://character_lab/scripts/markings/paint_surface.gdshaderinc"
uniform sampler2D limb_detail_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D limb_region_map : filter_nearest, repeat_disable;
uniform sampler2D limb_region_blend_map : filter_nearest, repeat_disable;
uniform float limb_definition[20];
uniform sampler2D young_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D aged_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D young_normal : filter_linear_mipmap, repeat_disable;
uniform sampler2D aged_normal : filter_linear_mipmap, repeat_disable;
uniform sampler2D region_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D pigment_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D roughness_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D lip_tint_mask : filter_linear_mipmap, repeat_disable;
uniform vec3 lip_tint_color=vec3(.662745,.360784,.384314);
uniform float lip_tint_strength=0.;
uniform sampler2D position_map : filter_nearest, repeat_disable;
uniform sampler2D dirt_map : filter_linear, repeat_disable;
uniform vec3 skin_gain=vec3(1.0);
uniform vec3 ink=vec3(.14,.18,.23);
uniform float age=0.1;
uniform float freckles=.15;
uniform float moles=.1;
uniform float pigmentation=.2;
uniform float redness=.15;
uniform float saturation=1.;
uniform float roughness_gain=1.;
uniform float normal_depth=.6;
uniform float tattoo=0.;
uniform float scars=0.;
uniform float dirt=0.;
uniform float paint=0.;
uniform float contamination=0.;
uniform sampler2D position_smooth : filter_linear, repeat_disable;
uniform sampler2DArray body_hair_masks : filter_linear_mipmap, repeat_enable;
uniform bool body_hair_enabled=false;
uniform bool body_hair_separate_tiles=false;
int hair_slot(vec3 p,int r){return r+(p.x<0.?11:0);}
uniform float body_hair_density[22];
uniform vec3 body_hair_colors[22];
uniform float body_hair_angles[22];
uniform float body_hair_distribution[22];
uniform float body_hair_fade[22];
int hair_region(vec3 p){
 float x=abs(p.x);
 if(p.y>1.435)return -1;
 if(x>.44 && p.y>.85)return p.z<.035?7:-1;
 if(x>.32 && p.y>.9)return 6;
 if(x>.215 && p.y>1.10)return 5;
 if(x>.14 && p.y>1.32)return 4;
 if(p.y<.14)return p.y>.055?10:-1;
 if(p.y<.48)return 9;
 if(p.y<.81)return 8;
 if(p.y<1.04)return -1;
 if(p.z<0.)return p.y>1.18?2:3;
 return p.y>1.18?0:1;
}
vec2 hair_uv(vec3 p,int r){
 vec2 uv=vec2(p.x,-p.y);
 if((r>=4 && r<=6) || r==8 || r==9){
  vec3 start=vec3(.174,1.335,.021);vec3 finish=vec3(.334,1.154,.022);float radius=.045;
  if(r==6){start=vec3(.334,1.154,.022);finish=vec3(.456,1.031,.184);}
  else if(r==8){start=vec3(.103,.877,.007);finish=vec3(.144,.478,.039);radius=.07;}
  else if(r==9){start=vec3(.144,.478,.039);finish=vec3(.181,.070,.024);radius=.055;}
  vec3 axis=normalize(finish-start);vec3 q=vec3(abs(p.x),p.y,p.z)-start;float along=dot(q,axis);vec3 radial=q-axis*along;
  vec3 forward=normalize(vec3(0.,0.,1.)-axis*axis.z);vec3 wide=normalize(cross(axis,forward));
  uv=vec2(atan(dot(radial,forward),dot(radial,wide))*radius,along);
 }
 else if(r==7){uv=vec2(p.y,abs(p.x));}
 else if(r==10){uv=vec2(p.x,p.z);}
 float angle=body_hair_angles[hair_slot(p,r)];
 // Growth follows sternum outward and down, not random tuft directions.
 if(r==0){uv.x*=1.0;uv.y+=.55*abs(p.x);}
 mat2 rotation=mat2(vec2(cos(angle),sin(angle)),vec2(-sin(angle),cos(angle)));
 return rotation*uv/.16;
}
float hair_band(float value,float low,float high,float feather){return smoothstep(low-feather,low+feather,value)*(1.-smoothstep(high-feather,high+feather,value));}
float hair_support(vec3 p,int r){
 float x=abs(p.x);float f=.008+.060*clamp(body_hair_fade[hair_slot(p,r)],0.,1.);float front=smoothstep(-.015,.045,p.z);float back=1.-smoothstep(-.045,.015,p.z);
 if(r==0){float bottom=1.135+.085*smoothstep(.035,.18,x);float width=.19-.025*smoothstep(1.31,1.43,p.y);return hair_band(p.y,bottom,1.395,f)*(1.-smoothstep(width-f,width+f,x))*front;}
 if(r==1)return hair_band(p.y,1.025,1.215,f)*(1.-smoothstep(.145-f,.175+f,x))*front;
 if(r==2)return hair_band(p.y,1.16,1.425,f)*(1.-smoothstep(.19-f,.23+f,x))*back;
 if(r==3)return hair_band(p.y,1.025,1.235,f)*(1.-smoothstep(.15-f,.20+f,x))*back;
 if(r==4){float radial=length(vec3((x-.195)/.075,(p.y-1.32)/.095,(p.z-.015)/.11));return 1.-smoothstep(1.-f*5.,1.+f*5.,radial);}
 if(r==5 || r==6){
  vec3 q=vec3(x,p.y,p.z);vec3 a=r==5?vec3(.174,1.335,.021):vec3(.334,1.154,.022);vec3 b=r==5?vec3(.334,1.154,.022):vec3(.456,1.031,.184);
  vec3 axis=b-a;float length_=length(axis);axis/=length_;float t=dot(q-a,axis)/length_;float radial=length(q-a-axis*t*length_);
  float distance_gate=1.-smoothstep(r==6?.065:.080,r==6?.090:.115,radial);
  float support=hair_band(t,.035,1.0,min(.22,f/length_))*distance_gate*smoothstep(.14,.19,x);
  if(r==6)support*=1.-smoothstep(.86,1.,t);
  return support;
 }
 if(r==7 || r==10)return 0.;
 if(r==8)return hair_band(p.y,.44,.865,f)*smoothstep(.025,.065,x);
 if(r==9)return hair_band(p.y,.115,.525,f)*smoothstep(.025,.065,x);
 return 0.;
}
float edge_density(vec3 p,int r){return body_hair_density[hair_slot(p,r)]*hair_support(p,r);}
vec3 sample_body_hair(vec3 c,vec3 p,int r){
 if(r<0)return c;
 float density=edge_density(p,r);if(density<.001)return c;
 vec4 sample_=texture(body_hair_masks,vec3(hair_uv(p,r),float(body_hair_separate_tiles?hair_slot(p,r):r)));
 float seed_=sample_.r/max(sample_.a,.001);
 float field=.5+.5*sin(p.y*23.+p.x*17.)*sin(p.z*19.-p.y*11.);
 density*=1.-body_hair_distribution[hair_slot(p,r)]*(1.-field)*.65;
 float coverage=sample_.a*smoothstep(seed_-.025,seed_+.025,density);

 float shade=sample_.g/max(sample_.a,.001);
 return mix(c,body_hair_colors[hair_slot(p,r)]*shade,coverage);
}

vec3 add_body_hair(vec3 c,vec3 p){
 vec3 result=c;
 for(int r=0;r<11;r++){if(body_hair_density[hair_slot(p,r)]>.001 && hair_support(p,r)>.001)result=sample_body_hair(result,p,r);}
 return result;
}
vec3 srgb_to_linear(vec3 c){return mix(c/12.92,pow((c+vec3(.055))/1.055,vec3(2.4)),step(vec3(.04045),c));}
uniform sampler2D cavity_map : filter_linear_mipmap, repeat_disable;
uniform bool face_details_enabled=false;
uniform sampler2DArray face_detail_maps : filter_linear_mipmap, repeat_disable;
uniform sampler2D face_detail_side : filter_linear, repeat_disable;
uniform vec4 face_detail_weights_0=vec4(0.);
uniform vec4 face_detail_weights_1=vec4(0.);
uniform vec4 face_detail_weights_2=vec4(0.);
uniform vec4 face_detail_weights_3=vec4(0.);
uniform vec4 face_detail_weights_4=vec4(0.);
uniform vec4 face_detail_weights_5=vec4(0.);
uniform vec4 face_detail_weights_6=vec4(0.);
uniform vec4 face_detail_weights_7=vec4(0.);

void fragment(){
 AO=texture(cavity_map,UV).r;AO_LIGHT_AFFECT=.2;
 vec3 mapped_normal=vec3(.5,.5,1.);
 vec3 c=mix(texture(young_map,UV).rgb,texture(aged_map,UV).rgb,age)*skin_gain;
 vec4 zones=texture(region_map,UV);
 float f=zones.b*freckles+step(220./255.,zones.b)*moles*.3;
 c*=1.+(texture(pigment_map,UV).r-.5)*pigmentation*.35;
 float rosy=zones.g*redness;
 c*=vec3(1.+rosy*.08,1.-rosy*.05,1.-rosy*.055);
 c*=vec3(1.-f*.48,1.-f*.62,1.-f*.65);
 c=mix(vec3(dot(c,vec3(.2126,.7152,.0722))),c,saturation);
 if(lip_tint_strength>0.){
  float lip_coverage=texture(lip_tint_mask,UV).r*clamp(lip_tint_strength,0.,1.);
  float lip_variation=clamp(dot(c,vec3(.2126,.7152,.0722))/.42,.2,1.8);
  c=mix(c,lip_tint_color*lip_variation,lip_coverage);
 }
 if(tattoo+scars+dirt+paint+contamination>.001){
  vec3 p=texture(position_map,UV).rgb;
  float face=smoothstep(1.43,1.51,p.y)*smoothstep(.04,.09,p.z);
  float arm=smoothstep(.18,.28,abs(p.x))*(1.-smoothstep(1.43,1.5,p.y))*smoothstep(.85,.95,p.y);
  float line=1.-smoothstep(.05,.18,abs(sin(p.y*95.+p.x*15.)));
  float torso=smoothstep(1.05,1.12,p.y)*(1.-smoothstep(1.3,1.37,p.y))*(1.-smoothstep(.16,.22,abs(p.x)));
  c=mix(c,ink,clamp((arm*line+torso*pow(abs(sin(p.x*80.+p.y*40.)),12.))*tattoo,0.,.88));
  float scar=exp(-pow((p.x-.04+(p.y-1.5)*.25)/.002,2.))*face*(1.-smoothstep(1.62,1.68,p.y));
  c=mix(c,mix(c,vec3(.8,.43,.38),.4),scar*scars*.75);
  c=mix(c,vec3(.13,.17,.15),face*smoothstep(.45,.7,abs(sin(p.y*115.+p.x*14.)))*paint*.85);
  float n=texture(dirt_map,UV).r;
  c=mix(c,vec3(.16,.125,.08),max(0.,n)*dirt*1.2);
  c=mix(c,vec3(.22,.29,.13),smoothstep(.15,.35,n)*contamination);
 }
 vec4 limb_detail=texture(limb_detail_map,UV);vec3 limb_region=texture(limb_region_map,UV).rgb;int region_index=int(round(limb_region.r*255.))-1;float definition=region_index>=0 && region_index<20?limb_definition[region_index]*limb_region.g:0.;
 vec4 region_blend=texture(limb_region_blend_map,UV);
 int second_region=int(round(region_blend.r*255.))-1;int third_region=int(round(region_blend.b*255.))-1;
 if(second_region>=0 && second_region<20)definition+=limb_definition[second_region]*region_blend.g;
 if(third_region>=0 && third_region<20)definition+=limb_definition[third_region]*region_blend.a;
 c*=vec3(1.)-vec3(.045,.018,.009)*limb_detail.a*definition;
 if(paint_enabled)c=painted_pigment(UV,c);
 if(image_preview_enabled){
  vec3 wp=(INV_VIEW_MATRIX*vec4(VERTEX,1.)).xyz;vec3 wn=normalize((INV_VIEW_MATRIX*vec4(NORMAL,0.)).xyz);vec4 preview=projected_image(wp,wn,false);c=mix(c,preview.rgb,preview.a);
  if(image_preview_mirror){preview=projected_image(wp,wn,true);c=mix(c,preview.rgb,preview.a);}
 }
 if(body_hair_enabled)c=add_body_hair(c,texture(position_smooth,UV).rgb);
 c=clamp(c,vec3(0.),vec3(1.));
 ALBEDO=OUTPUT_IS_SRGB?c:srgb_to_linear(c);
 mapped_normal=mix(texture(young_normal,UV).rgb,texture(aged_normal,UV).rgb,age);
 // Anatomical atlases store physical tangent slopes, NOT normal-map XY.
 // Keep them independent of pore strength and add them after reconstructing
 // the base skin/scar normal. A slope has no unit-disk limit or zero-Z cliff.
 vec2 anatomical_relief=(limb_detail.rg-vec2(128./255.))*(255./127.)*.75*definition;
 float tissue_roughness=(limb_detail.b-128./255.)*(255./127.)*.06*definition;
 ROUGHNESS=clamp(texture(roughness_map,UV).r*roughness_gain+tissue_roughness-.015*limb_detail.a*definition,0.,1.);
 vec2 facial_relief=vec2(0.);
 if(face_details_enabled){
  float face_side=texture(face_detail_side,UV).r;
  if(dot(face_detail_weights_0,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,0.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_0.y,face_detail_weights_0.x,face_side)+v.ba*mix(face_detail_weights_0.w,face_detail_weights_0.z,face_side);
  }
  if(dot(face_detail_weights_1,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,1.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_1.y,face_detail_weights_1.x,face_side)+v.ba*mix(face_detail_weights_1.w,face_detail_weights_1.z,face_side);
  }
  if(dot(face_detail_weights_2,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,2.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_2.y,face_detail_weights_2.x,face_side)+v.ba*mix(face_detail_weights_2.w,face_detail_weights_2.z,face_side);
  }
  if(dot(face_detail_weights_3,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,3.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_3.y,face_detail_weights_3.x,face_side)+v.ba*mix(face_detail_weights_3.w,face_detail_weights_3.z,face_side);
  }
  if(dot(face_detail_weights_4,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,4.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_4.y,face_detail_weights_4.x,face_side)+v.ba*mix(face_detail_weights_4.w,face_detail_weights_4.z,face_side);
  }
  if(dot(face_detail_weights_5,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,5.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_5.y,face_detail_weights_5.x,face_side)+v.ba*mix(face_detail_weights_5.w,face_detail_weights_5.z,face_side);
  }
  if(dot(face_detail_weights_6,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,6.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_6.y,face_detail_weights_6.x,face_side)+v.ba*mix(face_detail_weights_6.w,face_detail_weights_6.z,face_side);
  }
  if(dot(face_detail_weights_7,vec4(1.))>.00001){
   vec4 v=(texture(face_detail_maps,vec3(UV,7.))-vec4(128./255.))*(255./127.);
   facial_relief+=v.rg*mix(face_detail_weights_7.y,face_detail_weights_7.x,face_side)+v.ba*mix(face_detail_weights_7.w,face_detail_weights_7.z,face_side);
  }
 }
 anatomical_relief+=facial_relief;
 // Folds inherit the skin's roughness. Gradient-linked roughness painted an
 // extra outline around every crease instead of a continuous skin surface.
 if(paint_enabled && paint_has_scar){
  vec4 scar=paint_sample(UV,true);
  if(scar.a>.001){
   float dx=paint_sample(UV+vec2(1./4096.,0.),true).r-paint_sample(UV-vec2(1./4096.,0.),true).r;
   float dy=paint_sample(UV+vec2(0.,1./4096.),true).r-paint_sample(UV-vec2(0.,1./4096.),true).r;
   mapped_normal.xy=clamp(mapped_normal.xy-vec2(dx,dy)*10./max(normal_depth,.25),vec2(.01),vec2(.99));

  }
 }
 if(paint_enabled){float metal=0.;vec3 glow=vec3(0.);paint_surface_material(UV,metal,ROUGHNESS,glow);METALLIC=metal;EMISSION=glow;}
 // Reconstruct a cotangent frame from the actually skinned surface and UVs.
 // Avoids isolated Compatibility vertex-tangent artifacts on customized necks.
 highp vec3 N=normalize(NORMAL);
 highp vec3 dp1=dFdx(VERTEX),dp2=dFdy(VERTEX);
 highp vec2 uv1=dFdx(UV),uv2=dFdy(UV);
 highp vec3 T=cross(dp2,N)*uv1.x+cross(N,dp1)*uv2.x;
 highp vec3 B=cross(dp2,N)*uv1.y+cross(N,dp1)*uv2.y;
 T-=N*dot(N,T);
 highp float t_length=dot(T,T);
 T=t_length>1e-30?T*inversesqrt(t_length):normalize(cross(N,abs(N.y)<.99?vec3(0.,1.,0.):vec3(1.,0.,0.)));
 highp vec3 ortho_b=cross(N,T);
 B=normalize(ortho_b)*(dot(ortho_b,B)<0.?-1.:1.);
 highp vec3 nm=mapped_normal*2.-1.;nm.z=sqrt(max(0.,1.-dot(nm.xy,nm.xy)));
 // Strength changes tangent-space slope, not a linear extrapolation through
 // the surface plane. Pore/age controls can legitimately exceed strength 1.
 // Preserve the outward hemisphere even for steep painted scar relief.
 nm.xy*=max(normal_depth,0.);
 nm=normalize(vec3(nm.xy,max(nm.z,.0001)));
 highp vec3 skin_normal=T*nm.x+B*nm.y+N*nm.z;
 // The legacy skin/scar maps above keep their existing cotangent frame. The
 // anatomical assets are authored in the actual dP/du tangent frame, which
 // differs from grad(U) on skewed charts. Project against smooth N exactly as
 // the atlas author does, with chart handedness preserved at mirrored seams.
 highp float uv_det=uv1.x*uv2.y-uv1.y*uv2.x;
 highp vec3 anatomy_t=T,anatomy_b=B;
 if(abs(uv_det)>1e-20){
  highp vec3 raw_t=(dp1*uv2.y-dp2*uv1.y)*sign(uv_det);
  highp vec3 raw_b=(dp2*uv1.x-dp1*uv2.x)*sign(uv_det);
  raw_t-=N*dot(N,raw_t);
  highp float anatomy_t_length=dot(raw_t,raw_t);
  if(anatomy_t_length>1e-30){
   anatomy_t=raw_t*inversesqrt(anatomy_t_length);
   anatomy_b=cross(N,anatomy_t);
   anatomy_b*=dot(anatomy_b,raw_b)<0.?-1.:1.;
  }
 }
 // Equivalent to normalize(vec3(base.xy/base.z + added_slope, 1)),
 // without dividing by a near-zero Z on an intentionally steep painted scar.
 NORMAL=normalize(skin_normal+(anatomy_t*anatomical_relief.x+anatomy_b*anatomical_relief.y)*nm.z);
 SPECULAR=.5;
}
