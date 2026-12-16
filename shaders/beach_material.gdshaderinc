#include "res://shaders/terrain_material_sampling.gdshaderinc"
#include "res://shaders/ocean_shore_field.gdshaderinc"
// Four photographed CC0 sand surfaces, sampled offline and shared by all leaves.
uniform sampler2DArray beach_colors:source_color,filter_linear_mipmap_anisotropic,repeat_enable;
uniform sampler2DArray beach_normals:hint_normal,filter_linear_mipmap_anisotropic,repeat_enable;
uniform float beach_gain=.65;
uniform float beach_wetness=.9;
uniform float beach_metres=1.5;
uniform float beach_normal_strength=.55;
uniform float beach_ripples=.35;
uniform float beach_coarse=.4;
uniform float beach_macro=.3;
uniform float beach_intertidal=2.5;
uniform float beach_swash=.5;
uniform float beach_wind=-.61;
uniform float beach_wind_variation=.43;
float beach_angle(){return beach_wind+beach_wind_variation*sin(world_position.x/18000.0+sin(world_position.z/21000.0));}
float beach_wet(){
 float h=world_position.y-water_level;
 float damp=(1.0-smoothstep(-.30,max(.16,beach_intertidal*.32),h))*.72;
 if(h<-.4)return beach_wetness;
 if(h>max(beach_intertidal,.9))return 0.0;
 vec4 shore=ocean_shore_sample(world_position.xz);
 vec3 swash=ocean_beach_film(world_position.xz,ocean_shore_time(),shore,h);
 // The field retains water after the front retreats (18s drying time),
 // instead of making all beach sand brighten and darken with a sine wave.
 return clamp(max(damp,swash.z)*beach_wetness,0.0,1.0);
}
void beach_plane(int id,vec2 uv,vec2 wp,vec2 dx,vec2 dy,float fine,out vec4 s,out vec3 t){
 // When both pixel axes span a complete repeat and bump detail is off,
 // offset variants read the same fully minified material. Avoid the hash,
 // two offset calculations and redundant anisotropic texture reads.
 float collapsed=(1.0-terrain_normal_fade(fine))*terrain_footprint_blend(dx,dy);
 if(collapsed>=1.0){s=textureGrad(beach_colors,vec3(uv,float(id)),dx,dy);t=vec3(0,0,1);return;}
 float index=field(wp*.08+vec2(53,91))*8.0;
 float cell=floor(index),blend=smoothstep(.1,.9,fract(index));
 // Exact endpoints omit their unused scan and offset calculation.
 vec4 first=vec4(0),second=vec4(0);
 vec3 first_normal=vec3(0,0,1),second_normal=vec3(0,0,1);
 if(terrain_sample_first(blend)){
  vec2 a=uv+sin(vec2(3,7)*cell)*19.0;
  first=textureGrad(beach_colors,vec3(a,float(id)),dx,dy);
  if(fine>.001)first_normal=unpack_normal(textureGrad(beach_normals,vec3(a,float(id)),dx,dy).rg);
 }
 if(terrain_sample_second(blend)){
  vec2 b=uv+sin(vec2(3,7)*(cell+1.0))*19.0;
  second=textureGrad(beach_colors,vec3(b,float(id)),dx,dy);
  if(fine>.001)second_normal=unpack_normal(textureGrad(beach_normals,vec3(b,float(id)),dx,dy).rg);
 }
 s=mix(first,second,blend);
 if(collapsed>0.0)s=mix(s,textureGrad(beach_colors,vec3(uv,float(id)),dx,dy),collapsed);
 t=vec3(0,0,1);
 if(fine>.001){t=normalize(mix(first_normal,second_normal,blend));t.xy/=max(t.z,.4);t.xy*=terrain_normal_fade(fine);}
}
void beach_sample(int id,float metres,float angle,vec3 dx,vec3 dy,vec3 projection,vec3 n,float fine,out vec4 s,out vec3 g,vec3 material_origin){
 metres=max(round(metres*4.0)*.25,.25);
 int period=int(round(metres*4.0));ivec3 q=ivec3(round(material_origin*4.0)),r=abs(q)%ivec3(period);
 if(q.x<0 && r.x>0)r.x=period-r.x;if(q.y<0 && r.y>0)r.y=period-r.y;if(q.z<0 && r.z>0)r.z=period-r.z;
 vec3 p=(forest_local_position+vec3(r)*.25)/metres,wp=world_position/metres;dx/=metres;dy/=metres;
 s=vec4(0);g=vec3(0);
 if(projection.x>.002){vec4 a;vec3 t;beach_plane(id,vec2(p.z,-p.y*terrain_projection_sign(n.x)),vec2(wp.z,-wp.y*terrain_projection_sign(n.x)),vec2(dx.z,-dx.y*terrain_projection_sign(n.x)),vec2(dy.z,-dy.y*terrain_projection_sign(n.x)),fine,a,t);s+=a*projection.x;g+=vec3(0,-t.y*terrain_projection_sign(n.x),t.x)*projection.x;}
 if(projection.y>.002){
  float orientation=id==3?beach_wind:0.0;
  mat2 rotation=mat2(vec2(cos(orientation),sin(orientation)),vec2(-sin(orientation),cos(orientation)));
  vec2 uv=vec2(p.x,-p.z*terrain_projection_sign(n.y));
  if(id==3){
   // Rotate small local coordinates. Accumulate the tile origin modulo one
   // texture repeat so distant world coordinates retain sub-texel precision.
   vec2 origin=material_origin.xz*vec2(1.0,-terrain_projection_sign(n.y));
   vec2 block=floor(origin/4096.0);
   vec2 phase=fract(block.x*fract(rotation[0]*4096.0/metres)
                   +block.y*fract(rotation[1]*4096.0/metres));
   phase=fract(phase+rotation*mod(origin,4096.0)/metres);
   uv=rotation*(forest_local_position.xz*vec2(1.0,-terrain_projection_sign(n.y))/metres)+phase;
  }
  vec4 a;vec3 t;beach_plane(id,uv,rotation*vec2(wp.x,-wp.z*terrain_projection_sign(n.y)),rotation*vec2(dx.x,-dx.z*terrain_projection_sign(n.y)),rotation*vec2(dy.x,-dy.z*terrain_projection_sign(n.y)),fine,a,t);
  vec2 unrotated=transpose(rotation)*t.xy;s+=a*projection.y;g+=vec3(unrotated.x,0,-unrotated.y*terrain_projection_sign(n.y))*projection.y;
 }
 if(projection.z>.002){vec4 a;vec3 t;beach_plane(id,vec2(p.x,p.y*terrain_projection_sign(n.z)),vec2(wp.x,wp.y*terrain_projection_sign(n.z)),vec2(dx.x,dx.y*terrain_projection_sign(n.z)),vec2(dy.x,dy.y*terrain_projection_sign(n.z)),fine,a,t);s+=a*projection.z;g+=vec3(t.x,t.y*terrain_projection_sign(n.z),0)*projection.z;}
}
void shade_beach(float view_distance,vec3 n,vec3 dx,vec3 dy,vec3 projection,float fine,out vec3 color,out float rough,out vec3 gradient,out vec3 mixture,vec3 material_origin){
 float wet=beach_wet(),region=beach_control.y*15.0,angle=beach_angle();
 float coarse=(1.0-smoothstep(.5,1.5,abs(region-14.0))+.4*(1.0-smoothstep(.5,1.5,abs(region-1.0))))*beach_coarse;
 float coarse_weight=smoothstep(.10,.32,coarse);float ripple=beach_ripples*(1.0-wet)*(1.0-smoothstep(.12,.3,1.0-terrain_material_up(n)));
 vec4 dry_fine=vec4(0),dry_coarse=vec4(0),b=vec4(0);
 if(terrain_sample_first(coarse_weight))dry_fine=textureLod(beach_colors,vec3(.5,.5,0),8.0);
 if(terrain_sample_second(coarse_weight))dry_coarse=textureLod(beach_colors,vec3(.5,.5,2),8.0);
 vec4 a=mix(dry_fine,dry_coarse,coarse_weight);
 if(terrain_sample_second(wet))b=textureLod(beach_colors,vec3(.5,.5,1),8.0);vec3 ga=vec3(0),gb=vec3(0);
 // Fine sand layers converge to their existing material averages in the distance.
 float detail=1.0-smoothstep(55.0,280.0,view_distance);
 if(detail>.001){
  vec4 sa=vec4(0),sc=vec4(0),sb;vec3 gc=vec3(0);
  if(terrain_sample_first(coarse_weight))beach_sample(0,beach_metres,angle,dx,dy,projection,n,fine,sa,ga,material_origin);
  if(terrain_sample_second(coarse_weight))beach_sample(2,beach_metres,angle,dx,dy,projection,n,fine,sc,gc,material_origin);
  sa=mix(sa,sc,coarse_weight);ga=mix(ga,gc,coarse_weight);
  // Compacted wet photograph is not merely darkened dry sand.
  sb=vec4(0);
  if(terrain_sample_second(wet))beach_sample(1,1.75,angle+1.5708,dx,dy,projection,n,fine,sb,gb,material_origin);
  a=mix(a,sa,detail);b=mix(b,sb,detail);ga*=detail;gb*=detail;
  ripple*=detail*(1.0-smoothstep(.1,.5,max(length(dx.xz),length(dy.xz))/3.5));
  if(ripple>.005){vec4 sr;vec3 gr;beach_sample(3,3.5,angle,dx,dy,projection,n,fine,sr,gr,material_origin);a=mix(a,sr,ripple*.5);ga=mix(ga,gr,ripple);}
 }
 float macro=(field(world_position.xz*.0007+vec2(13,41))-.5)*beach_macro;
 float lee=dot(n,vec3(cos(angle),0,sin(angle)));
 float pale=1.0-smoothstep(.5,1.5,abs(region-6.0));
 vec3 mineral=mix(vec3(1.02,.82,.56),vec3(1.0,.96,.82),pale);
 color=mix(a.rgb,b.rgb,wet)*beach_gain*mineral*(1.0+macro+lee*.06);
 rough=clamp(mix(a.a,b.a*.65,wet),.32,.96);
 // Water film is concentrated on gently sloped, low intertidal sand.
 // Use the already sampled wet-sand material, no extra texture lookup.
 float film=wet*(1.0-smoothstep(.10,1.25,max(world_position.y-water_level,0.0)))*smoothstep(.68,.97,terrain_material_up(n));
 vec4 shore=ocean_shore_sample(world_position.xz);
 float swash_detail=(1.0-smoothstep(65.0,130.0,view_distance))*smoothstep(.78,.98,terrain_material_up(n))*clamp(beach_swash*2.0,0.0,1.0);
 vec3 swash=vec3(0.0);
 if(swash_detail>.001)swash=ocean_beach_swash(world_position.xz,ocean_shore_time(),shore,world_position.y-water_level,max(length(dx.xz),length(dy.xz)));
 film=max(film,swash.x*swash_detail);
 color*=mix(1.0,.73,film);
 float overlay=ocean_film_overlay_weight(world_position.xz);
 float fallback_foam=swash.y*swash_detail*(1.0-overlay);
 color=mix(color,vec3(.86,.90,.87),fallback_foam*.94);
 rough=mix(rough,.27,wet);
 rough=mix(rough,.115,swash.x*swash_detail*(1.0-overlay));
 rough=mix(rough,.77,fallback_foam);
 gradient=mix(ga,gb*.45,wet)*beach_normal_strength*mix(1.0,.65,film);
 mixture=mix(mix(id_color(0),id_color(2),coarse_weight),id_color(1),wet);
}
vec3 beach_debug(vec3 n,vec3 mapped,vec3 mixture){
 int mode=debug_view-200;float h=world_position.y-water_level;
 if(mode==0)return id_color(int(round(beach_control.y*15.0)));
 if(mode==1)return vec3(beach_control.x);
 if(mode==2)return vec3(beach_wet());
 if(mode==3)return vec3(1.0-smoothstep(0.0,beach_intertidal,abs(h)));
 if(mode==4)return vec3(clamp(h/120.0,0.0,1.0));
 if(mode==5)return vec3(smoothstep(.005,.15,1.0-terrain_material_up(n)));
 if(mode==6)return vec3(cos(beach_angle())*.5+.5,0,sin(beach_angle())*.5+.5);
 if(mode==7)return vec3(clamp(-h/20.0,0.0,1.0));
 if(mode==8)return mixture;
 if(mode==9)return mapped*.5+.5;
 if(mode==10)return id_color(int(chunk_lod));
 vec2 edge=min(forest_local_position.xz,vec2(chunk_size_metres)-forest_local_position.xz);return vec3(1.0-smoothstep(0.0,2.0,min(edge.x,edge.y)));
}
