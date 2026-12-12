shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
uniform sampler2DArray paint_pool : filter_linear_mipmap, repeat_disable;
uniform int paint_lookup[512];
uniform vec3 paint_colors[8];
uniform vec4 paint_properties[8];
uniform bool paint_enabled=false;
uniform sampler2D paint_live_atlas : filter_linear, repeat_disable;
uniform int paint_live_keys[8];
uniform int paint_live_layer=-1;
uniform int paint_kinds[8];
uniform float paint_ages[8];
vec4 painted_tile(vec2 uv,int layer,int tile_id,int slot){
 if(layer==paint_live_layer){
  for(int j=0;j<8;j++){
   if(paint_live_keys[j]==tile_id){vec2 local=clamp(fract(uv*8.),vec2(.5/512.),vec2(511.5/512.));return texture(paint_live_atlas,(vec2(float(j%4),float(j/4))+local)/vec2(4.,2.));}
  }
 }
 if(slot<0)return vec4(0.);
 return textureGrad(paint_pool,vec3(fract(uv*8.),float(slot)),dFdx(uv*8.),dFdy(uv*8.));
}
vec3 painted_pigment(vec2 uv,vec3 skin){
 vec2 tile=floor(clamp(uv,vec2(0.),vec2(.999999))*8.);int tile_id=int(tile.y)*8+int(tile.x);vec3 c=skin;
 for(int i=0;i<8;i++){
  vec4 props=paint_properties[i];int slot=paint_lookup[i*64+tile_id];if(props.x<.001 || (slot<0 && i!=paint_live_layer))continue;
  vec4 p=painted_tile(uv,i,tile_id,slot);float a=p.a*props.x;vec3 ink=p.rgb/max(p.a,.001)*paint_colors[i];float age=paint_ages[i];
  if(paint_kinds[i]==0){a*=.95*(1.-age*.4);c*=mix(vec3(1.),vec3(.08)+ink*.92,a);}
  else if(paint_kinds[i]==1){a*=.5*(1.-age*.45);c=c*mix(vec3(1.),mix(ink,vec3(.98),age),a)+mix(vec3(.06,.04,.03),vec3(.025),age)*a;}
  else{a*=.75;c=c*(1.-a*.8)+ink*a*.8;}
 }
 return c;
}
vec4 paint_sample(vec2 uv,bool scar){
 vec2 tile=floor(clamp(uv,vec2(0.),vec2(.999999))*8.);int tile_id=int(tile.y)*8+int(tile.x);
 vec4 result=scar?vec4(.5,.65,0.,0.):vec4(0.);
 for(int i=0;i<8;i++){
  int slot=paint_lookup[i*64+tile_id];vec4 props=paint_properties[i];
  if((slot<0 && i!=paint_live_layer) || props.x<.001)continue;
  vec4 p=painted_tile(uv,i,tile_id,slot);float a=p.a*props.x;
  if(props.w>=0.)a*=1.-props.w*.45;
  if(scar){if(props.w>=0.){result.r=mix(result.r,.5+props.y*.4,a);result.g=mix(result.g,props.z,a);result.a=max(result.a,a);}}
  else{vec3 rgb=p.rgb/max(p.a,.001)*paint_colors[i];result=vec4(rgb*a+result.rgb*(1.-a),a+result.a*(1.-a));}
 }
 return result;
}
uniform sampler2D young_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D aged_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D young_normal : filter_linear_mipmap, repeat_disable;
uniform sampler2D aged_normal : filter_linear_mipmap, repeat_disable;
uniform sampler2D region_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D pigment_map : filter_linear_mipmap, repeat_disable;
uniform sampler2D roughness_map : filter_linear_mipmap, repeat_disable;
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
uniform float body_hair_density[11];
uniform vec3 body_hair_colors[11];
uniform float body_hair_angles[11];
uniform float body_hair_distribution[11];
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
 if(r>=4 && r<=6){
  vec2 q=vec2(abs(p.x),p.y)-vec2(.18,1.36);
  uv=vec2(atan(p.z-.02,dot(q,vec2(.78,.62)))*.045,dot(q,vec2(.62,-.78)));
 }else if(r==8 || r==9){uv=vec2(atan(p.z-.005,abs(p.x)-.09)*.07,-p.y);}
 else if(r==7){uv=vec2(p.y,abs(p.x));}
 else if(r==10){uv=vec2(p.x,p.z);}
 float angle=body_hair_angles[r];
 // Growth follows sternum outward and down, not random tuft directions.
 if(r==0){uv.x*=1.0;uv.y+=.55*abs(p.x);}
 mat2 rotation=mat2(vec2(cos(angle),sin(angle)),vec2(-sin(angle),cos(angle)));
 return rotation*uv/.16;
}
float edge_density(vec3 p,int r){
 float d=body_hair_density[r];
 float ys[9]=float[9](.055,.14,.48,.81,1.04,1.18,1.32,1.385,1.435);
 for(int i=0;i<9;i++){
  float distance_=abs(p.y-ys[i]);
  if(distance_<.035){
   vec3 q=p;q.y=2.*ys[i]-p.y;int other=hair_region(q);
   if(other!=r){float od=other<0?0.:body_hair_density[other];float f=smoothstep(0.,.035,distance_);d=mix(od,d,od>.001?.5+.5*f:f);}
  }
 }
 float xs[4]=float[4](.14,.215,.32,.44);
 for(int i=0;i<4;i++){
  float distance_=abs(abs(p.x)-xs[i]);
  if(distance_<.025){
   vec3 q=p;q.x=sign(p.x)*(2.*xs[i]-abs(p.x));int other=hair_region(q);
   if(other!=r){float od=other<0?0.:body_hair_density[other];float f=smoothstep(0.,.025,distance_);d=mix(od,d,od>.001?.5+.5*f:f);}
  }
 }
 return d;
}
vec3 sample_body_hair(vec3 c,vec3 p,int r){
 if(r<0)return c;
 float density=edge_density(p,r);if(density<.001)return c;
 vec4 sample_=texture(body_hair_masks,vec3(hair_uv(p,r),float(r)));
 float seed_=sample_.r/max(sample_.a,.001);
 float field=.5+.5*sin(p.y*23.+p.x*17.)*sin(p.z*19.-p.y*11.);
 density*=1.-body_hair_distribution[r]*(1.-field)*.65;
 float coverage=sample_.a*smoothstep(seed_-.025,seed_+.025,density);

 float shade=sample_.g/max(sample_.a,.001);
 return mix(c,body_hair_colors[r]*shade,coverage);
}

vec3 add_body_hair(vec3 c,vec3 p){
 int r=hair_region(p);
 if(r>=0 && r<=3 && abs(p.y-1.18)<.035){
  int lo=p.z<0.?3:1;int hi=p.z<0.?2:0;
  return mix(sample_body_hair(c,p,lo),sample_body_hair(c,p,hi),smoothstep(1.145,1.215,p.y));
 }
 return sample_body_hair(c,p,r);
}
vec3 srgb_to_linear(vec3 c){return mix(c/12.92,pow((c+vec3(.055))/1.055,vec3(2.4)),step(vec3(.04045),c));}
void fragment(){
 vec3 mapped_normal=vec3(.5,.5,1.);
 vec3 c=mix(texture(young_map,UV).rgb,texture(aged_map,UV).rgb,age)*skin_gain;
 vec4 zones=texture(region_map,UV);
 float f=zones.b*freckles+step(220./255.,zones.b)*moles*.3;
 c*=1.+(texture(pigment_map,UV).r-.5)*pigmentation*.35;
 float rosy=zones.g*redness;
 c*=vec3(1.+rosy*.08,1.-rosy*.05,1.-rosy*.055);
 c*=vec3(1.-f*.48,1.-f*.62,1.-f*.65);
 c=mix(vec3(dot(c,vec3(.2126,.7152,.0722))),c,saturation);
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
 if(paint_enabled)c=painted_pigment(UV,c);
 if(body_hair_enabled)c=add_body_hair(c,texture(position_smooth,UV).rgb);
 c=clamp(c,vec3(0.),vec3(1.));
 ALBEDO=OUTPUT_IS_SRGB?c:srgb_to_linear(c);
 mapped_normal=mix(texture(young_normal,UV).rgb,texture(aged_normal,UV).rgb,age);
 
 ROUGHNESS=clamp(texture(roughness_map,UV).r*roughness_gain,0.,1.);
 if(paint_enabled){
  vec4 scar=paint_sample(UV,true);
  if(scar.a>.001){
   float dx=paint_sample(UV+vec2(1./4096.,0.),true).r-paint_sample(UV-vec2(1./4096.,0.),true).r;
   float dy=paint_sample(UV+vec2(0.,1./4096.),true).r-paint_sample(UV-vec2(0.,1./4096.),true).r;
   mapped_normal.xy=clamp(mapped_normal.xy-vec2(dx,dy)*3.,vec2(.01),vec2(.99));
   ROUGHNESS=mix(ROUGHNESS,scar.g,scar.a);
  }
 }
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
 NORMAL=normalize(mix(N,T*nm.x+B*nm.y+N*nm.z,normal_depth));
 SPECULAR=.5;
}

// Dense neutral-edit preview: exact cached Loop stencils evaluated on the GPU.
// This path is only valid for neutral/rest editing, not arbitrary posed vertices.
uniform bool dense_preview=false;
uniform sampler2D dense_stencil_refs : filter_nearest, repeat_disable;
uniform sampler2D dense_stencil_weights : filter_nearest, repeat_disable;
uniform sampler2D dense_source_positions : filter_nearest, repeat_disable;
uniform sampler2D dense_source_normals : filter_nearest, repeat_disable;
void vertex(){
 if(dense_preview){
  vec3 p=vec3(0.);vec3 n=vec3(0.);
  for(int group=0;group<3;group++){
   int cell=VERTEX_ID*3+group;vec4 refs=texelFetch(dense_stencil_refs,ivec2(cell%512,cell/512),0);vec4 weights=texelFetch(dense_stencil_weights,ivec2(cell%512,cell/512),0);
   for(int j=0;j<4;j++){
    if(weights[j]>.000001){int index=int(refs[j]);ivec2 at=ivec2(index%256,index/256);p+=texelFetch(dense_source_positions,at,0).xyz*weights[j];n+=texelFetch(dense_source_normals,at,0).xyz*weights[j];}
   }
  }
  VERTEX=p;NORMAL=normalize(n);
 }
}
