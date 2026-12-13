shader_type canvas_item;
render_mode unshaded, blend_disabled;
uniform sampler2D numeric_inputs : filter_nearest, repeat_disable;
uniform int sample_count=0;
uniform int sample_columns=256;
uniform int sample_rows=2;
const float SUPPORT_THICKNESS=4.0; // CaveField.SupportThickness; parity checked in C#.

vec4 data_at(int i){return texelFetch(numeric_inputs,ivec2(i%sample_columns,i/sample_columns),0);}
vec4 numeric_bytes(float value){
 uint bits=floatBitsToUint(value);
 return vec4(float(bits&255u),float((bits>>8u)&255u),float((bits>>16u)&255u),float((bits>>24u)&255u))/255.0;
}
float rock_hash(ivec3 cell,uint seed){
 uint h=uint(cell.x)*0x8da6b343u ^ uint(cell.y)*0xd8163841u ^ uint(cell.z)*0xcb1ab31fu ^ seed;
 h^=h>>16u;h*=0x7feb352du;h^=h>>15u;h*=0x846ca68bu;h^=h>>16u;
 return float(h&0xffffffu)*(1.0/16777215.0)*2.0-1.0;
}
float rock_noise(vec3 p,uint seed){
 ivec3 c=ivec3(floor(p));vec3 t=fract(p);t=t*t*(3.0-2.0*t);
 return mix(mix(mix(rock_hash(c,seed),rock_hash(c+ivec3(1,0,0),seed),t.x),
                mix(rock_hash(c+ivec3(0,1,0),seed),rock_hash(c+ivec3(1,1,0),seed),t.x),t.y),
            mix(mix(rock_hash(c+ivec3(0,0,1),seed),rock_hash(c+ivec3(1,0,1),seed),t.x),
                mix(rock_hash(c+ivec3(0,1,1),seed),rock_hash(c+ivec3(1,1,1),seed),t.x),t.y),t.z);
}
vec3 rock_warp(vec3 p,uint seed,bool stratified){
 if(stratified){
  float joint=rock_noise(p/23.0,seed^47963u),weathering=rock_noise(p/8.5,seed^17389u);
  return p+vec3(rock_noise(p/vec3(73.0,109.0,61.0),seed^9721u)*9.0+joint*5.2+weathering*2.4,
                rock_noise(p/vec3(97.0,57.0,113.0),seed^31337u)*9.0+joint*4.8-weathering*2.6,
                rock_noise(p/vec3(59.0,89.0,101.0),seed^58153u)*9.0-joint*5.2+weathering*2.4);
 }
 vec3 broad=p/97.0;float medium=rock_noise(p/29.0,seed^47963u),fine=rock_noise(p/6.3,seed^17389u);
 return p+vec3(rock_noise(broad,seed^9721u)*13.0+medium*3.0+fine*.6,
               rock_noise(broad,seed^31337u)*13.0+medium*2.7-fine*.65,
               rock_noise(broad,seed^58153u)*13.0-medium*3.0+fine*.6);
}
vec4 local_rock_noise(vec3 world,uint seed){
 return clamp(.5+.5*vec4(
     rock_noise(world/vec3(13.0,3.8,19.0),seed^91831u),
     rock_noise(world/vec3(15.0,6.0,11.0),seed^71029u),
     rock_noise(world/2.8,seed^43177u),
     rock_noise(world/vec3(4.7,2.4,7.2),seed^52973u)),vec4(0.0),vec4(1.0));
}
float local_aperture(float radius,float y,float width,float height,vec4 n,bool room){
 float v=clamp(y/height,0.0,1.6);
 float taper=.86+.14*smoothstep(0.0,.35,v)-.30*smoothstep(.48,1.15,v);
 float width_scale=clamp(width/3.15,.35,room?1.5:1.0);
 float height_scale=clamp(height/3.8,.50,room?1.5:1.0);
 float extent=width*taper+(.10+1.65*n.x*n.x+.60*n.z+.45*n.w*n.w)*width_scale;
 float radial=min(1.0,radius/max(.1,extent));
 float side=radius-extent;
 float roof=y-height-(.20+1.25*n.y*n.y+.45*n.z+.40*n.w*n.w)*height_scale+height*(.26+.40*n.w)*radial*radial;
 float bevel=.18+.50*n.w,blend=max(bevel-abs(side-roof),0.0);
 float floor_limit=room?clamp(height*.12,.55,2.6):.55;
 float core=room?max(1.2,width*.22):max(.95,width*.86);
 float relief=floor_limit*n.z*smoothstep(0.0,max(1.3,width*.38),radius-core);
 return max(relief-y,max(side,roof)+blend*blend/(4.0*bevel));
}
float geological_minimum(float a,float b){
 float h=max(2.0-abs(a-b),0.0);
 return min(a,b)-h*h/8.0;
}
float basal_thickness(vec3 p,float lower_bed,uint seed){
 vec3 bed=vec3(p.x,lower_bed,p.z);
 float resistance=.55+.45*rock_noise(bed/180.0,seed^62011u);
 float dissolution=.35+.35*rock_noise(bed/45.0,seed^29879u);
 float remaining=max(0.0,resistance-dissolution);
 float retained=remaining<.12?remaining*remaining/.24:remaining-.06;
 return 18.0*retained;
}
// CaveStratigraphy: one world material field, independent of hydraulic axes.
float stratigraphic_material(vec3 p,uint seed){
 float coordinate=p.y+36.0*rock_noise(vec3(p.x/690.0,0.0,p.z/690.0),seed^51683u)+
     5.0*rock_noise(vec3(p.x/173.0,0.0,p.z/173.0),seed^43717u);
 float composition=rock_noise(vec3(p.x/247.0,coordinate/379.0,p.z/247.0),seed^18773u);
 float fault=rock_noise(vec3(p.x/151.0,p.y/617.0,p.z/173.0),seed^59441u);
 int layer=int(floor(coordinate/64.0));
 float retained=-32.0*1.4;
 for(int offset=-1;offset<=1;offset++){
  int k=layer+offset;
  float position=(rock_hash(ivec3(k,19,7),seed^21613u)+1.0)*.5;
  float mineral=(rock_hash(ivec3(k,31,11),seed^27179u)+1.0)*.5;
  float center=(float(k)+.25+.5*position)*64.0;
  float thickness=3.0+8.0*mineral+14.0*composition;
  retained=max(retained,thickness-abs(coordinate-center));
 }
 return max(-32.0,min(retained/1.4,(abs(fault)*36.0-3.5)/1.05));
}
float field_value(int index){
 vec4 header=data_at(0),limits=data_at(1),options=data_at(2);
 int row=int(limits.x),plane=row*row;
 ivec3 lattice=ivec3(index%row,index/row%row,index/plane);
 vec3 p=vec3(lattice)*header.w,world=p+header.xyz;
 ivec3 bin=lattice/int(16.0/header.w);
 vec4 range=data_at(3+bin.x+bin.y*5+bin.z*25);
 vec4 column=data_at(int(options.x)+lattice.x+lattice.z*row);
 if(options.y>0.5&&column.w<0.5)return 4.0;
 float closed_value=4.0,geological=1e20,second_geological=1e20,remnant=1e20,second_remnant=1e20,opening=4.0,natural_opening=1e20,second_natural_opening=1e20,support_rock=-1e20;
 vec3 deformed=vec3(0.0);bool has_deformed=false;
 vec4 passage_noise=vec4(0.0);bool has_passage_noise=false;
 float sculpted=1e20,second_sculpted=1e20;
 float wall=sin(world.x*.71+sin(world.y*.23))*sin(world.z*.53+world.y*.41)*.12;
 for(int i=0;i<64;i++){
  if(i>=int(range.y))break;
  int at=int(range.x)+i*6;
  vec4 a=data_at(at),b=data_at(at+1),shape=data_at(at+2),direction=data_at(at+3),grades=data_at(at+4),hydraulic=data_at(at+5);
  int kind=int(a.w),raw_style=int(b.w),style=raw_style%8;
  if(kind==3)return 5.0;
  if(kind==4||kind==5||kind==7){
   bool sculpted_volume=kind==4&&raw_style==16;
   bool natural=raw_style>=8&&!sculpted_volume;
   if(natural&&!has_deformed){deformed=rock_warp(world,uint(options.w),options.z>=2.0)-header.xyz;has_deformed=true;}
   vec3 scale=vec3(shape.x,shape.y,shape.x);
   vec3 q3=((natural?deformed:p)-a.xyz)/scale,axis=(b.xyz-a.xyz)/scale;
   float length_squared=dot(axis,axis),projection=dot(q3,axis)/max(length_squared,.000001);
   vec3 residual=q3-axis*clamp(projection,0.0,1.0);
   float minimum=min(shape.x,shape.y);
   float distance=(length(residual)-1.0)*minimum;
   if(natural&&hydraulic.x>0.0&&hydraulic.y>0.0){
    float start=hydraulic.x,finish=hydraulic.y,delta=finish-start;
    if(abs(delta)<.000001)distance=(length(residual)-start)*minimum;
    else if(length_squared<=delta*delta+.000001)
     distance=min(length(q3)-start,length(q3-axis)-finish)*minimum;
    else{
     float radial=length(q3-axis*projection);
     float optimum=clamp(projection+radial*delta/sqrt(length_squared*(length_squared-delta*delta)),0.0,1.0);
     distance=(length(q3-axis*optimum)-(start+delta*optimum))*minimum;
    }
   }
   vec3 bed_normal=vec3(shape.z,shape.w,direction.x);
   if(natural&&dot(bed_normal,bed_normal)>.5){
    float bed=dot(residual,bed_normal),fault=dot(residual,direction.yzw);
    distance=-geological_minimum(-distance,-(bed-grades.x)*minimum);
    distance=-geological_minimum(-distance,-(-bed-grades.y)*minimum);
    distance=-geological_minimum(-distance,-(fault-grades.z)*minimum);
    distance=-geological_minimum(-distance,-(-fault-grades.w)*minimum);
   }
   distance+=wall;
   if(sculpted_volume){
    if(!has_passage_noise){passage_noise=local_rock_noise(world,uint(options.w));has_passage_noise=true;}
    distance+=minimum*dot(passage_noise-vec4(.5),vec4(.32,.18,.12,.10));
    if(distance<sculpted){second_sculpted=sculpted;sculpted=distance;}
    else second_sculpted=min(second_sculpted,distance);
   }
   else if(kind==5){
    if(distance<remnant){second_remnant=remnant;remnant=distance;}
    else second_remnant=min(second_remnant,distance);
   }
   else if(kind==7){
    distance=max(-4.0,distance);
    if(distance<natural_opening){second_natural_opening=natural_opening;natural_opening=distance;}
    else second_natural_opening=min(second_natural_opening,distance);
   }
   else if(natural){
    distance=max(-4.0,distance);
    if(distance<geological){second_geological=geological;geological=distance;}
    else second_geological=min(second_geological,distance);
   }
   else closed_value=min(closed_value,distance);
   continue;
  }
  float floor_y=a.y,radius=0.0;
  vec2 q=p.xz-a.xz;
  if(kind==2){
   if(mod(options.z,2.0)>0.5&&abs(p.y-a.y)<=5.01)return 5.0;
   radius=length(q);
  }else{
   float along=dot(q,direction.xy)/direction.z;
   radius=length(q-direction.xy*clamp(along,0.0,1.0));
   floor_y=a.y+(b.y-a.y)*along;
   if(along<0.0&&grades.z>0.5)floor_y=a.y+along*direction.w*grades.x;
   else if(along>1.0&&grades.w>0.5)floor_y=b.y+(along-1.0)*direction.w*grades.y;
  }
  float y=p.y-floor_y;
  if(kind==6)support_rock=max(support_rock,-max(radius-shape.x,max(y,-SUPPORT_THICKNESS-y)));
  // CavePassageProfile.Style. Preserve the exact CPU air bounds and
  // independent retained support; the six-vec4 packing is unchanged.
  bool rock_arch=(kind==0||kind==2)&&raw_style==16;
  if((kind==6&&raw_style==15)||rock_arch){
   if(!has_passage_noise){passage_noise=local_rock_noise(world,uint(options.w));has_passage_noise=true;}
   float value=local_aperture(radius,y,shape.x,shape.y+shape.z,passage_noise,rock_arch);
   if(rock_arch){
    if(value<sculpted){second_sculpted=sculpted;sculpted=value;}
    else second_sculpted=min(second_sculpted,value);
   }else closed_value=min(closed_value,value);
   continue;
  }
  vec2 normalized=vec2(radius/shape.x,(y-shape.z)/shape.y);
  float arch=(length(normalized)-1.0)*shape.w;
  if(style==1||style==2||style==3||style==5){
   float exponent=style==1?4.0:style==2?3.4:style==3?2.8:2.5;
   vec2 powers=pow(abs(normalized),vec2(exponent));
   arch=(pow(powers.x+powers.y,1.0/exponent)-1.0)*shape.w;
  }
  if(style==2||style==3||style==4){
   float joint=.5+.5*sin(world.y*(style==2?.61:.19)+world.x*.013+world.z*.017);
   arch-=joint*(style==3?.24:.12)*smoothstep(0.0,1.0,y);
  }
  if(style==7){
   float phase=kind==2?atan(q.y,q.x)*9.0:radius*.37+world.x*.08+world.z*.11;
   // At the center atan(0,0) is undefined on some graphics devices.
   if(kind==2&&q==vec2(0.0))phase=0.0;
   float fold=.5+.5*sin(phase+y*.43+sin(world.y*.13)*.8);
   arch-=fold*fold*.65*smoothstep(1.0,4.0,y);
  }
  float deformation=0.0;
  if(raw_style>=8){
   float bound=2.8*shape.w/max(shape.x,shape.y);
   float broad=sin(world.x*.071+world.y*.037+sin(world.z*.029)*1.4)*
       sin(world.z*.057-world.y*.041+sin(world.x*.021));
   float detail=sin(world.x*.21-world.z*.13+world.y*.17)*sin(world.z*.19+world.y*.11);
   deformation=bound*(.5+.35*broad+.15*detail)*smoothstep(1.0,4.0,y);
  }
  float value=max(-y,arch+wall-deformation);
  if(kind==1)opening=min(opening,value);else closed_value=min(closed_value,value);
 }
 geological=max(-4.0,geological_minimum(geological,second_geological));
 remnant=geological_minimum(remnant,second_remnant);
 geological=-geological_minimum(-geological,remnant);
 if(limits.y<0.0&&world.y<limits.y+18.0){
  float basal=limits.y-world.y;
  if(world.y>limits.y-4.0)basal+=basal_thickness(world,limits.y,uint(options.w));
  geological=max(geological,basal);
 }
 if(options.z>=2.0)geological=max(geological,stratigraphic_material(world,uint(options.w)));
 natural_opening=max(-4.0,geological_minimum(natural_opening,second_natural_opening));
 natural_opening=-geological_minimum(-natural_opening,remnant);
 if(limits.y<0.0&&world.y<limits.y+18.0){
  float basal=limits.y-world.y;
  if(world.y>limits.y-4.0)basal+=basal_thickness(world,limits.y,uint(options.w));
  natural_opening=max(natural_opening,basal);
 }
 opening=min(opening,natural_opening);
 if(sculpted<1e19)closed_value=geological_minimum(closed_value,geological_minimum(sculpted,second_sculpted));
 closed_value=min(closed_value,geological);
 float result=4.0;
 if(min(closed_value,opening)<4.0&&column.z>0.5){
  float depth=column.x-p.y;
  if(limits.w>0.0)opening=max(opening,limits.w-depth);
  result=min(4.0,max(support_rock,max(min(max(closed_value,limits.z-depth),opening),(limits.y<0.0?limits.y-world.y:depth-limits.y))));
 }
 if(options.y>0.5){result=min(result,column.y-p.y);if(options.z>=2.0)result=max(result,support_rock);}
 return result;
}
void fragment(){
 ivec2 pixel=ivec2(FRAGCOORD.xy);
 int index=pixel.y*sample_columns+pixel.x;
 if(index>=sample_count)COLOR=numeric_bytes(0.0);
 else COLOR=numeric_bytes(field_value(index));
}
