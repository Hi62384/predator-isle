#[compute]
#version 450
// One immutable cell-local sparse feature packet drives all stages. The only
// readback is a 16-byte count followed by the compact final vertex stream.
layout(local_size_x=128,local_size_y=1,local_size_z=1) in;
layout(set=0,binding=0,std430) readonly buffer InputBuffer { vec4 input_data[]; };
layout(set=0,binding=1,std430) buffer LatticeBuffer { float lattice_values[]; };
layout(set=0,binding=2,std430) buffer CountBuffer { uint counts[]; };
struct Vertex { vec3 point; uint edge_a; vec3 normal; uint edge_b; };
layout(set=0,binding=3,std430) buffer VertexBuffer { Vertex vertices[]; };
layout(set=0,binding=4,std430) buffer EdgeBuffer { Vertex edge_vertices[]; };
layout(push_constant,std430) uniform Push { uint stage; uint capacity; uint reserved0; uint reserved1; } push_data;
const float SUPPORT_THICKNESS=4.0;
vec4 data_at(int i){return input_data[i];}
float component(vec4 value,int axis){return axis==0?value.x:axis==1?value.y:axis==2?value.z:value.w;}
int component_i(ivec4 value,int axis){return axis==0?value.x:axis==1?value.y:axis==2?value.z:value.w;}
float ground_height(vec2 p){
 int row=int(data_at(1).x),start=int(data_at(2).w);
 vec2 q=clamp(p/data_at(0).w,vec2(0.0),vec2(float(row-1)));
 ivec2 a=ivec2(floor(q)),b=min(a+ivec2(1),ivec2(row-1));vec2 t=fract(q);
 return mix(mix(data_at(start+a.x+a.y*row).x,data_at(start+b.x+a.y*row).x,t.x),
            mix(data_at(start+a.x+b.y*row).x,data_at(start+b.x+b.y*row).x,t.x),t.y);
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
float field_evaluate(vec3 p,out int controller){
 controller=-1;
 vec4 header=data_at(0),limits=data_at(1),layout_data=data_at(2),options=data_at(3);
 int row=int(limits.x);vec3 world=p+header.xyz;
 ivec3 bin=ivec3(floor(p/16.0))+ivec3(1);
 if(any(lessThan(bin,ivec3(0)))||any(greaterThanEqual(bin,ivec3(6))))return 4.0;
 vec4 range=data_at(int(layout_data.x)+bin.x+bin.y*6+bin.z*36);
 vec4 column=vec4(ground_height(p.xz),0.0,1.0,0.0);
 bool stratified=(int(options.y)&1)!=0;
 vec4 phase0=data_at(4),phase1=data_at(5),phase2=data_at(6),phase3=data_at(7);
 int closed_owner=-1,geological_owner=-1,remnant_owner=-1,opening_owner=-1,natural_opening_owner=-1,support_owner=-1;
 float closed_value=4.0,geological=1e20,second_geological=1e20,remnant=1e20,second_remnant=1e20,opening=4.0,natural_opening=1e20,second_natural_opening=1e20,support_rock=-1e20;
 vec3 deformed=vec3(0.0);bool has_deformed=false;
 float wall=sin(p.x*.71+phase0.x+sin(p.y*.23+phase0.y))*sin(p.z*.53+p.y*.41+phase0.z)*.12;
 for(int i=0;i<int(range.y);i++){
  int reference=int(range.x)+i;
  int feature=int(component(data_at(int(layout_data.z)+reference/4),reference%4));
  int at=int(layout_data.y)+feature*6;
  vec4 a=data_at(at),b=data_at(at+1),shape=data_at(at+2),direction=data_at(at+3),grades=data_at(at+4),hydraulic=data_at(at+5);
  int kind=int(a.w),raw_style=int(b.w),style=raw_style%8;
  if(kind==3)return 5.0;
  if(kind==4||kind==5||kind==7){
   bool natural=raw_style>=8;
   if(natural&&!has_deformed){deformed=rock_warp(world,floatBitsToUint(options.x),stratified)-header.xyz;has_deformed=true;}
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
   if(kind==5){
    if(distance<remnant){second_remnant=remnant;remnant=distance;remnant_owner=feature*2+1;}
    else second_remnant=min(second_remnant,distance);
   }
   else if(kind==7){
    distance=max(-4.0,distance);
    if(distance<natural_opening){second_natural_opening=natural_opening;natural_opening=distance;natural_opening_owner=feature*2;}
    else second_natural_opening=min(second_natural_opening,distance);
   }
   else if(natural){
    distance=max(-4.0,distance);
    if(distance<geological){second_geological=geological;geological=distance;geological_owner=feature*2;}
    else second_geological=min(second_geological,distance);
   }
   else if(distance<closed_value){closed_value=distance;closed_owner=feature*2;}
   continue;
  }
  float floor_y=a.y,radius=0.0;
  vec2 q=p.xz-a.xz;
  if(kind==2){
   radius=length(q);
  }else{
   float along=dot(q,direction.xy)/direction.z;
   radius=length(q-direction.xy*clamp(along,0.0,1.0));
   floor_y=a.y+(b.y-a.y)*along;
   if(along<0.0&&grades.z>0.5)floor_y=a.y+along*direction.w*grades.x;
   else if(along>1.0&&grades.w>0.5)floor_y=b.y+(along-1.0)*direction.w*grades.y;
  }
  float y=p.y-floor_y;
  if(kind==6){
   float rock=-max(radius-shape.x,max(y,-SUPPORT_THICKNESS-y));
   if(rock>support_rock){support_rock=rock;support_owner=feature*2+1;}
  }
  vec2 normalized=vec2(radius/shape.x,(y-shape.z)/shape.y);
  float arch=(length(normalized)-1.0)*shape.w;
  if(style==1||style==2||style==3||style==5){
   float exponent=style==1?4.0:style==2?3.4:style==3?2.8:2.5;
   vec2 powers=pow(abs(normalized),vec2(exponent));
   arch=(pow(powers.x+powers.y,1.0/exponent)-1.0)*shape.w;
  }
  if(style==2||style==3||style==4){
   float joint=.5+.5*sin(p.y*(style==2?.61:.19)+p.x*.013+p.z*.017+(style==2?phase0.w:phase1.x));
   arch-=joint*(style==3?.24:.12)*smoothstep(0.0,1.0,y);
  }
  if(style==7){
   float phase=kind==2?atan(q.y,q.x)*9.0:radius*.37+p.x*.08+p.z*.11+phase1.y;
   // At the center atan(0,0) is undefined on some graphics devices.
   if(kind==2&&q==vec2(0.0))phase=0.0;
   float fold=.5+.5*sin(phase+y*.43+sin(p.y*.13+phase1.z)*.8);
   arch-=fold*fold*.65*smoothstep(1.0,4.0,y);
  }
  float deformation=0.0;
  if(raw_style>=8){
   float bound=2.8*shape.w/max(shape.x,shape.y);
   float broad=sin(p.x*.071+p.y*.037+phase1.w+sin(p.z*.029+phase2.x)*1.4)*
       sin(p.z*.057-p.y*.041+phase2.y+sin(p.x*.021+phase2.z));
   float detail=sin(p.x*.21-p.z*.13+p.y*.17+phase2.w)*sin(p.z*.19+p.y*.11+phase3.x);
   deformation=bound*(.5+.35*broad+.15*detail)*smoothstep(1.0,4.0,y);
  }
  float value=max(-y,arch+wall-deformation);
  if(kind==1){if(value<opening){opening=value;opening_owner=feature*2;}}
  else if(value<closed_value){closed_value=value;closed_owner=feature*2;}
 }
 geological=max(-4.0,geological_minimum(geological,second_geological));
 remnant=geological_minimum(remnant,second_remnant);
 if(-remnant>geological)geological_owner=remnant_owner;
 geological=-geological_minimum(-geological,remnant);
 if(limits.y<0.0&&world.y<limits.y+18.0){
  float basal=limits.y-world.y;
  if(world.y>limits.y-4.0)basal+=basal_thickness(world,limits.y,floatBitsToUint(options.x));
  if(basal>geological)geological_owner=-7;
  geological=max(geological,basal);
 }
 if(stratified&&geological<closed_value){
  float material=stratigraphic_material(world,floatBitsToUint(options.x));
  if(material>geological)geological_owner=-8;
  geological=max(geological,material);
 }
 natural_opening=max(-4.0,geological_minimum(natural_opening,second_natural_opening));
 if(-remnant>natural_opening)natural_opening_owner=remnant_owner;
 natural_opening=-geological_minimum(-natural_opening,remnant);
 if(limits.y<0.0&&world.y<limits.y+18.0){
  float basal=limits.y-world.y;
  if(world.y>limits.y-4.0)basal+=basal_thickness(world,limits.y,floatBitsToUint(options.x));
  if(basal>natural_opening)natural_opening_owner=-7;
  natural_opening=max(natural_opening,basal);
 }
 if(natural_opening<opening){opening=natural_opening;opening_owner=natural_opening_owner;}
 if(geological<closed_value){closed_value=geological;closed_owner=geological_owner;}
 float result=4.0;
 if(min(closed_value,opening)<4.0&&column.z>0.5){
  float depth=column.x-p.y;
  if(limits.w>0.0){
   float cover=limits.w-depth;
   if(cover>opening){opening=cover;opening_owner=-6;}
  }
  float roof=limits.z-depth;
  if(roof>closed_value){closed_value=roof;closed_owner=-2;}
  controller=opening<closed_value?opening_owner:closed_owner;
  result=min(closed_value,opening);
  float boundary=limits.y<0.0?limits.y-world.y:depth-limits.y;
  if(boundary>result){result=boundary;controller=-3;}
  if(support_rock>result){result=support_rock;controller=support_owner;}
  if(result>=4.0)controller=-1;
  result=min(4.0,result);
 }
 return result;
}
float field_value(vec3 p){int controller;return field_evaluate(p,controller);}
const ivec3 CORNERS[8]=ivec3[8](ivec3(0,0,0),ivec3(1,0,0),ivec3(1,1,0),ivec3(0,1,0),ivec3(0,0,1),ivec3(1,0,1),ivec3(1,1,1),ivec3(0,1,1));
const ivec4 TETS[6]=ivec4[6](ivec4(0,5,1,6),ivec4(0,1,2,6),ivec4(0,2,3,6),ivec4(0,3,7,6),ivec4(0,7,4,6),ivec4(0,4,5,6));
const bool FLIP[16]=bool[16](false,false,true,false,false,true,false,false,true,false,true,true,false,false,true,false);
shared uint scan_values[128];
shared uint scan_total;
ivec3 lattice_coordinate(uint index,int row){return ivec3(int(index)%row,int(index)/row%row,int(index)/(row*row));}
uint lattice_index(ivec3 point,int row){return uint(point.x+row*(point.y+row*point.z));}
vec3 world_weld(vec3 local){
 vec3 world=local+data_at(0).xyz;
 world=sign(world)*floor(abs(world)*4096.0+vec3(.5))/4096.0;
 return world-data_at(0).xyz;
}
float endpoint_precision(vec3 local){
 vec3 world=abs(local+data_at(0).xyz);float value=max(world.x,max(world.y,world.z));
 return max(1.0/4096.0,uintBitsToFloat(floatBitsToUint(value)+1u)-value);
}
vec3 canonical_cut(vec3 a,vec3 b,vec3 p){
 p=world_weld(p);
 float first=endpoint_precision(a),last=endpoint_precision(b);
 if((int(data_at(3).y)&2)==0&&max(first,last)<=1.0/4096.0)return p;
 if(dot(p-a,p-a)<=first*first)return a;
 if(dot(p-b,p-b)<=last*last)return b;
 return p;
}
vec3 crossing(uint first,uint last,int row){
 vec3 a=vec3(lattice_coordinate(first,row))*data_at(0).w;
 vec3 b=vec3(lattice_coordinate(last,row))*data_at(0).w;
 float va=lattice_values[first],vb=lattice_values[last];
 if(a.x>b.x||(a.x==b.x&&(a.y>b.y||(a.y==b.y&&a.z>b.z)))){
  vec3 p=a;a=b;b=p;float v=va;va=vb;vb=v;
 }
 if(va==0.0)return a;if(vb==0.0)return b;
 vec3 original=canonical_cut(a,b,mix(a,b,clamp(va/(va-vb),0.0,1.0)));
 if((int(data_at(3).y)&2)==0)return original;
 bool stratified=(int(data_at(3).y)&1)!=0;
 if(!stratified){
  int first_owner,last_owner;
  field_evaluate(a,first_owner);field_evaluate(b,last_owner);
  bool support=first_owner>=0&&int(data_at(int(data_at(2).y)+(first_owner/2)*6).w)==6;
  if(first_owner==last_owner&&first_owner!=-5&&first_owner!=-8&&!support)return original;
  vec3 low=a,high=b,p=original;float lv=va,hv=vb;
  for(int i=0;i<6;i++){
   float v=field_value(p);if(abs(v)<.002)break;
   if((v<0.0)==(va<0.0)){low=p;lv=v;}else{high=p;hv=v;}
   vec3 next=canonical_cut(a,b,mix(low,high,clamp(lv/(lv-hv),0.0,1.0)));
   if(next==p)break;p=next;
  }
  return p;
 }
 float v=field_value(original);if(abs(v)<=.002)return original;
 float lo=0.0,hi=1.0,vl=va,vh=vb,best_residual=abs(v);vec3 best=original;
 vec3 delta=b-a;float t=clamp(dot(original-a,delta)/dot(delta,delta),0.0,1.0);
 if(t>0.0&&t<1.0){if((v<0.0)==(va<0.0)){lo=t;vl=v;}else{hi=t;vh=v;}}
 for(int i=0;i<12;i++){
  float fraction=vl/(vl-vh);if(isnan(fraction)||isinf(fraction)||fraction<.08||fraction>.92)fraction=.5;
  float next=lo+(hi-lo)*fraction;vec3 p=canonical_cut(a,b,mix(a,b,next));
  float value=field_value(p),residual=abs(value);
  if(residual<best_residual){best=p;best_residual=residual;}
  if(residual<=.001||hi-lo<.0001)break;
  if((value<0.0)==(va<0.0)){lo=next;vl=value;}else{hi=next;vh=value;}
 }
 return best;
}
float quality(vec3 a,vec3 b,vec3 c){
 vec3 x=b-a,y=c-a,z=c-b;float total=dot(x,x)+dot(y,y)+dot(z,z);
 return total>1e-12?dot(cross(x,y),cross(x,y))/(total*total):0.0;
}
float pair_quality(vec3 a,vec3 b,vec3 c,vec3 d){
 vec3 first=cross(b-a,c-a),last=cross(c-a,d-a);float alignment=dot(first,last);
 if(alignment<=0.0)return 0.0;
 return min(quality(a,b,c),quality(a,c,d))*clamp(alignment/sqrt(dot(first,first)*dot(last,last)),0.0,1.0);
}
Vertex make_vertex(uvec2 edge,int row){
 ivec3 a=lattice_coordinate(edge.x,row),b=lattice_coordinate(edge.y,row),start=min(a,b),direction=abs(a-b);
 uint axis_mask=uint(direction.x+2*direction.y+4*direction.z);
 Vertex v=edge_vertices[lattice_index(start,row)*7u+axis_mask-1u];
 v.edge_a=edge.x;v.edge_b=edge.y;
 v.normal=dot(v.normal,v.normal)>1e-14?normalize(v.normal):vec3(0.0);return v;
}
void triangle(uint at,Vertex a,Vertex b,Vertex c,bool flip){
 if(flip){Vertex swap=b;b=c;c=swap;}
 vec3 face=cross(c.point-a.point,b.point-a.point);
 float magnitude=dot(face,face);
 if(magnitude>1e-18)face*=inversesqrt(magnitude);else face=vec3(0.0);
 if(dot(a.normal,a.normal)<.5||dot(a.normal,face)<.15)a.normal=face;
 if(dot(b.normal,b.normal)<.5||dot(b.normal,face)<.15)b.normal=face;
 if(dot(c.normal,c.normal)<.5||dot(c.normal,face)<.15)c.normal=face;
 vertices[at]=a;vertices[at+1u]=b;vertices[at+2u]=c;
}
uint case_count(uint mask){uint n=uint(bitCount(mask));return n==0u||n==4u?0u:n==2u?6u:3u;}
void main(){
 uint index=gl_GlobalInvocationID.x;int row=int(data_at(1).x),cells=row-1;
 uint cube_count=uint(cells*cells*cells);
 if(push_data.stage==0u){
  if(index>=uint(row*row*row))return;
  ivec3 p=lattice_coordinate(index,row);
  // Exact shared CPU scalar values were uploaded before dispatch.
  if(any(equal(p,ivec3(0)))||any(equal(p,ivec3(cells))))return;
  lattice_values[index]=field_value(vec3(p)*data_at(0).w);return;
 }
 if(push_data.stage==2u){
  uint lane=gl_LocalInvocationID.x;if(lane==0u)scan_total=0u;barrier();
  for(uint start=0u;start<cube_count;start+=128u){
   uint at=start+lane,original=at<cube_count?counts[4u+at]:0u;
   scan_values[lane]=original;barrier();
   for(uint shift=1u;shift<128u;shift*=2u){
    uint prior=lane>=shift?scan_values[lane-shift]:0u;barrier();
    scan_values[lane]+=prior;barrier();
   }
   if(at<cube_count)counts[4u+cube_count+at]=scan_total+scan_values[lane]-original;
   barrier();if(lane==0u)scan_total+=scan_values[127];barrier();
  }
  if(lane==0u){counts[0]=scan_total;counts[1]=scan_total>push_data.capacity?1u:0u;counts[2]=cube_count;}
  return;
 }
 if(push_data.stage==3u){
  if(index>=uint(row*row*row)*7u||counts[1]!=0u)return;
  uint first=index/7u,mask=index%7u+1u;
  ivec3 a=lattice_coordinate(first,row),b=a+ivec3(int(mask&1u),int((mask>>1u)&1u),int((mask>>2u)&1u));
  if(any(greaterThanEqual(b,ivec3(row))))return;
  uint last=lattice_index(b,row);
  if((lattice_values[first]<0.0)==(lattice_values[last]<0.0))return;
  Vertex v;v.point=crossing(first,last,row);v.edge_a=first;v.edge_b=last;
  v.normal=vec3(0.0);edge_vertices[index]=v;return;
 }
 if(push_data.stage==4u){
  if(index>=uint(row*row*row)*21u||counts[1]!=0u)return;
  uint edge=index/3u,axis=index%3u,first=edge/7u,mask=edge%7u+1u;
  ivec3 a=lattice_coordinate(first,row),b=a+ivec3(int(mask&1u),int((mask>>1u)&1u),int((mask>>2u)&1u));
  if(any(greaterThanEqual(b,ivec3(row))))return;
  uint last=lattice_index(b,row);
  if((lattice_values[first]<0.0)==(lattice_values[last]<0.0))return;
  vec3 p=edge_vertices[edge].point,e=axis==0u?vec3(.125,0,0):axis==1u?vec3(0,.125,0):vec3(0,0,.125);
  float component_value=field_value(p-e)-field_value(p+e);
  if(axis==0u)edge_vertices[edge].normal.x=component_value;
  else if(axis==1u)edge_vertices[edge].normal.y=component_value;
  else edge_vertices[edge].normal.z=component_value;
  return;
 }
 if(index>=cube_count)return;
 ivec3 cube=ivec3(int(index)%cells,int(index)/cells%cells,int(index)/(cells*cells));
 uint corner[8];uint cube_mask=0u;
 for(int i=0;i<8;i++){corner[i]=lattice_index(cube+CORNERS[i],row);if(lattice_values[corner[i]]<0.0)cube_mask|=1u<<i;}
 if(push_data.stage==1u){
  uint count=0u;
  if(cube_mask!=0u&&cube_mask!=255u)for(int t=0;t<6;t++){
   uint mask=0u;for(int i=0;i<4;i++)mask|=((cube_mask>>component_i(TETS[t],i))&1u)<<i;
   count+=case_count(mask);
  }
  counts[4u+index]=count;return;
 }
 uint count=counts[4u+index],output_at=counts[4u+cube_count+index];
 if(count==0u||output_at+count>push_data.capacity)return;
 for(int t=0;t<6;t++){
  ivec4 tet=TETS[t];uint mask=0u;
  for(int i=0;i<4;i++)mask|=((cube_mask>>component_i(tet,i))&1u)<<i;
  if(mask==0u||mask==15u)continue;
  uint inside[4],outside[4];int ni=0,no=0;
  for(int i=0;i<4;i++){if((mask&(1u<<i))!=0u)inside[ni++]=corner[component_i(tet,i)];else outside[no++]=corner[component_i(tet,i)];}
  vec3 a=vec3(CORNERS[tet.y]-CORNERS[tet.x]),b=vec3(CORNERS[tet.z]-CORNERS[tet.x]),c=vec3(CORNERS[tet.w]-CORNERS[tet.x]);
  bool flip=FLIP[mask]!=(dot(a,cross(b,c))<0.0);
  if(ni==1||no==1){
   uint single=ni==1?inside[0]:outside[0];Vertex cuts[3];
   for(int j=0;j<3;j++)cuts[j]=make_vertex(uvec2(single,ni==1?outside[j]:inside[j]),row);
   triangle(output_at,cuts[0],cuts[1],cuts[2],flip);output_at+=3u;
  }else{
   Vertex v0=make_vertex(uvec2(inside[0],outside[0]),row),v1=make_vertex(uvec2(inside[0],outside[1]),row);
   Vertex v2=make_vertex(uvec2(inside[1],outside[1]),row),v3=make_vertex(uvec2(inside[1],outside[0]),row);
   bool stratified=(int(data_at(3).y)&1)!=0;
   float standard=pair_quality(v0.point,v1.point,v2.point,v3.point),alternative=pair_quality(v1.point,v2.point,v3.point,v0.point);
   bool alternate=stratified&&alternative>standard*1.00001;
   if(alternate){triangle(output_at,v0,v1,v3,flip);triangle(output_at+3u,v1,v2,v3,flip);}
   else{triangle(output_at,v0,v1,v2,flip);triangle(output_at+3u,v0,v2,v3,flip);}
   // A nearly tied diagonal can flip under submillimetre CPU/GPU root
   // rounding. Both triangulations are valid, but later relaxation depends
   // on the incident faces. Mark that bounded ambiguous subset for the
   // canonical CPU decision using its four shared edge roots.
   bool ambiguous=stratified&&abs(alternative-standard*1.00001)<=max(1e-8,max(standard,alternative)*.002);
   vertices[output_at].edge_a|=0x80000000u|(alternate?0x40000000u:0u)|(flip?0x20000000u:0u)|(ambiguous?0x10000000u:0u);
   output_at+=6u;
  }
 }
}
