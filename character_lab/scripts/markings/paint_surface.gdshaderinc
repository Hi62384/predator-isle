#include "res://character_lab/scripts/markings/scar_tissue.gdshaderinc"
// Shared skin/garment paint sampling. Layer raster data is premultiplied sRGB.
uniform sampler2DArray paint_pool : filter_linear_mipmap, repeat_disable;
uniform int paint_lookup[512];
uniform vec3 paint_colors[8];
uniform vec4 paint_properties[8];
uniform float paint_metals[8];
uniform vec4 paint_emissions[8];
uniform bool paint_enabled=false;
uniform bool paint_has_scar=false;
uniform sampler2D paint_live_atlas : filter_linear, repeat_disable;
uniform int paint_live_keys[64];
uniform int paint_live_layer=-1;
uniform bool paint_live_replace=false;
uniform int paint_kinds[8];
uniform float paint_ages[8];
uniform vec2 paint_scar_detail[8];
uniform int paint_scar_styles[8];
uniform int paint_scar_palette[8];
uniform vec3 paint_scar_legacy_color[8];
uniform bool image_preview_enabled=false;
uniform bool image_preview_mirror=false;
uniform int paint_hidden_layer=-1;
uniform float image_preview_side_clip=0.;
uniform sampler2D image_preview_texture : filter_linear, repeat_disable;
uniform vec3 image_preview_point;uniform vec3 image_preview_normal;uniform vec3 image_preview_x;uniform vec3 image_preview_y;
uniform vec2 image_preview_scale=vec2(1.);uniform float image_preview_radius=.05;uniform float image_preview_rotation=0.;uniform float image_preview_aspect=1.;uniform float image_preview_opacity=.8;
vec4 projected_image(vec3 p,vec3 surface_normal,bool mirrored){
 vec3 center=image_preview_point;vec3 n=image_preview_normal;vec3 bx=image_preview_x;vec3 by=image_preview_y;
 if(mirrored){center.x=-center.x;n.x=-n.x;bx.x=-bx.x;by.x=-by.x;}
 vec3 delta=p-center;vec2 q=vec2(dot(delta,bx),dot(delta,by))/image_preview_radius;float cs=cos(image_preview_rotation);float sn=sin(image_preview_rotation);q=vec2(cs*q.x-sn*q.y,sn*q.x+cs*q.y)/image_preview_scale;q.y*=image_preview_aspect;
 float extent=image_preview_radius*max(image_preview_scale.x,image_preview_scale.y/max(image_preview_aspect,.001));
 float mask=step(max(abs(q.x),abs(q.y)),1.)*step(abs(dot(delta,n)),extent*1.25)*step(-.05,dot(n,surface_normal));
 if(image_preview_mirror){float side=image_preview_point.x<0.?-1.:1.;if(mirrored)side=-side;if(p.x*side<0.)mask=0.;}
 if(!image_preview_mirror && p.x*image_preview_side_clip<0.)mask=0.;
 vec4 image=texture(image_preview_texture,vec2(q.x*.5+.5,.5-q.y*.5));image.a*=mask*image_preview_opacity;return image;
}
vec4 painted_tile(vec2 uv,int layer,int tile_id,int slot){
 if(layer==paint_live_layer){
  int j=paint_live_keys[tile_id];
  if(j>=0){vec2 local=clamp(fract(uv*8.),vec2(.5/512.),vec2(511.5/512.));return texture(paint_live_atlas,(vec2(float(j%8),float(j/8))+local)/vec2(8.,8.));}
  if(paint_live_replace)return vec4(0.);
 }
 if(slot<0)return vec4(0.);
 return textureGrad(paint_pool,vec3(fract(uv*8.),float(slot)),dFdx(uv*8.),dFdy(uv*8.));
}
vec3 scar_palette_color(float code){
 int index_=clamp(int(round(code*7.)),0,5);
 if(index_==0)return vec3(.662745,.396078,.345098);
 if(index_==1)return vec3(.650980,.294118,.270588);
 if(index_==2)return vec3(.784314,.462745,.439216);
 if(index_==3)return vec3(.862745,.639216,.607843);
 if(index_==4)return vec3(.556863,.337255,.313725);
 return vec3(.882353,.713725,.678431);
}
vec3 painted_pigment(vec2 uv,vec3 skin){
 vec2 tile=floor(clamp(uv,vec2(0.),vec2(.999999))*8.);int tile_id=int(tile.y)*8+int(tile.x);vec3 c=skin;
 for(int i=0;i<8;i++){
  if(i==paint_hidden_layer)continue;vec4 props=paint_properties[i];int slot=paint_lookup[i*64+tile_id];if(props.x<.001 || (slot<0 && i!=paint_live_layer))continue;
  vec4 p=painted_tile(uv,i,tile_id,slot);float a=p.a*props.x;vec3 ink=p.rgb/max(p.a,.001)*paint_colors[i];float age=paint_ages[i];
  if(paint_kinds[i]==0){a*=.95*(1.-age*.4);c*=mix(vec3(1.),vec3(.08)+ink*.92,a);}
  else if(paint_kinds[i]==1){ink=paint_colors[i]*(paint_scar_palette[i]==1?(abs(p.b/max(p.a,.001)-.25)<.03?paint_scar_legacy_color[i]:scar_palette_color(p.b/max(p.a,.001))):vec3(1.));if(paint_scar_styles[i]>=3){ink*=scar_tissue_pigment(paint_scar_detail[i].x,age,texture(paint_scar_tissue,uv));}a*=.5*(1.-age*.45);c=c*mix(vec3(1.),mix(ink,vec3(.98),age),a)+mix(vec3(.06,.04,.03),vec3(.025),age)*a;}
  else if(paint_kinds[i]>=4){c=mix(c,ink,a);}
  else{a*=.75;c=c*(1.-a*.8)+ink*a*.8;}
 }
 return c;
}
vec4 paint_sample(vec2 uv,bool scar){
 vec2 tile=floor(clamp(uv,vec2(0.),vec2(.999999))*8.);int tile_id=int(tile.y)*8+int(tile.x);
 vec4 result=scar?vec4(.5,.65,0.,0.):vec4(0.);
 for(int i=0;i<8;i++){
  if(i==paint_hidden_layer)continue;int slot=paint_lookup[i*64+tile_id];vec4 props=paint_properties[i];
  if((slot<0 && i!=paint_live_layer) || props.x<.001)continue;
  vec4 p=painted_tile(uv,i,tile_id,slot);float a=p.a*props.x;
  if(props.w>=0.)a*=1.-props.w*.45;
  if(scar){if(props.w>=0.){float shape=pow(clamp(a,0.,1.),mix(.65,1.8,paint_scar_detail[i].y));vec3 packed=p.rgb/max(p.a,.001);float phase=(paint_scar_palette[i]==1 || packed.b<.6)?atan(packed.r-.5,packed.g-.5):uv.x*9100.+sin(uv.y*4300.)*2.;float fibers=1.-paint_scar_detail[i].x*.42*(.5+.35*sin(phase*2.)+.15*sin(phase*5.));float rim=pow(sin(3.14159265*clamp(a,0.,1.)),2.)*(1.-props.w*.7);float height=props.y*.4*shape*fibers+abs(props.y)*.23*rim;if(paint_scar_styles[i]==2){height=props.y*.4*shape;}if(paint_scar_styles[i]==1){height+=abs(props.y)*.10*pow(max(0.,cos(phase)),12.)*a*(1.-props.w*.8);}float tissue_roughness=props.z;if(paint_scar_styles[i]>=3){vec4 field=texture(paint_scar_tissue,uv);height=scar_tissue_height(paint_scar_styles[i],props.y,a,props.w,paint_scar_detail[i].x,field);tissue_roughness=scar_tissue_roughness(props.z,paint_scar_detail[i].x,props.w,field);}result.r=mix(result.r,.5+height,a);result.g=mix(result.g,tissue_roughness,a);result.a=max(result.a,a);}else{result.r=mix(result.r,.5+props.y*.4,a);result.g=mix(result.g,props.z,a);result.a=a+result.a*(1.-a);}}
  else{vec3 rgb=p.rgb/max(p.a,.001)*paint_colors[i];result=vec4(rgb*a+result.rgb*(1.-a),a+result.a*(1.-a));}
 }
 return result;
}
void paint_surface_material(vec2 uv,inout float metal,inout float rough,inout vec3 emission){
 vec2 tile=floor(clamp(uv,vec2(0.),vec2(.999999))*8.);int tile_id=int(tile.y)*8+int(tile.x);
 for(int i=0;i<8;i++){
  if(i==paint_hidden_layer)continue;vec4 props=paint_properties[i];int slot=paint_lookup[i*64+tile_id];if(props.x<.001 || (slot<0 && i!=paint_live_layer))continue;
  float a=painted_tile(uv,i,tile_id,slot).a*props.x;if(props.w>=0.)a*=1.-props.w*.45;
  float layer_roughness=props.z;if(paint_kinds[i]==1 && paint_scar_styles[i]>=3){layer_roughness=scar_tissue_roughness(props.z,paint_scar_detail[i].x,props.w,texture(paint_scar_tissue,uv));}metal=mix(metal,paint_metals[i],a);rough=mix(rough,layer_roughness,a);vec3 color=OUTPUT_IS_SRGB?paint_emissions[i].rgb:pow(paint_emissions[i].rgb,vec3(2.2));emission=mix(emission,color*paint_emissions[i].a,a);
 }
}
