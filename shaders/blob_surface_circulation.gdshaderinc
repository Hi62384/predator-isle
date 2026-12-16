// Version 4: smooth Cartesian fields; the CPU oracle uses the same equations.
uniform vec3 body_radii=vec3(1.0);
uniform float circulation=0.0;
uniform float compression=0.0;
uniform float body_height=1.0;
uniform mat3 pose_frame=mat3(1.0);
uniform vec3 strain=vec3(0.0);
uniform vec3 idle_shear=vec3(0.0);
uniform int pulse_count=0;
uniform vec4 pulse_cells[8];
uniform float pulse_values[8];
uniform int chain_count=0;
uniform vec4 chain_rest[128];
uniform vec4 chain_pose[128];
uniform vec4 chain_rest_normal[128];
uniform vec4 chain_pose_normal[128];
uniform bool debug_circulation=false;
uniform bool debug_features=false;
uniform bool rest_pose=false;
uniform bool debug_strain=false;
uniform float follow_through=.6;
uniform float wobble=.45;
uniform int face_count=0;
uniform float face_detail=1.0;
uniform vec4 face_centers[4];
uniform vec4 face_rights[4];
uniform vec4 face_ups[4];
uniform vec4 face_forwards[4];
uniform vec4 face_traits[4];
uniform vec4 face_motion[4];
uniform vec4 face_eye_sites[4];
uniform float face_aperture_heights[4];
vec3 facial_deform(vec3 rest){
	vec3 p=rest;
	for(int i=0;i<face_count;i++){
		vec3 d=rest-face_centers[i].xyz;
		float x=dot(d,face_rights[i].xyz)/face_rights[i].w;
		float y=dot(d,face_ups[i].xyz)/face_ups[i].w;
		float z=dot(d,face_forwards[i].xyz)/face_forwards[i].w;
		if(abs(x)>1.24||abs(y)>1.25||z<=.28||z>=1.62)continue;
		vec4 t=face_traits[i];
		float fade=smoothstep(.28,.67,z)*(1.0-smoothstep(1.28,1.62,z))*(1.0-smoothstep(.90,1.24,abs(x)))*(1.0-smoothstep(.98,1.25,abs(y)));
		float mouth=t.z+t.x*clamp(x*x/max(.01,t.w*t.w),0.0,1.0)+t.y*x;
		float edge=face_aperture_heights[i]*sqrt(max(0.0,1.0-(x/max(.10,t.w))*(x/max(.10,t.w))));
		float mx=x/max(t.w*1.15,.10),my=(y-mouth+edge+.14)/.29;
		float lower=exp(-2.0*(mx*mx+my*my))*smoothstep(.005,.10,mouth-y);
		float upper=(y-mouth-edge-.075)/.18;
		float lip=exp(-2.0*(mx*mx+upper*upper))*smoothstep(.005,.085,y-mouth);
		vec4 eyes=face_eye_sites[i];
		float dx=(x-eyes.x)/.29,dy=(y-eyes.y)/.22;
		float left=exp(-2.0*(dx*dx+dy*dy))*face_motion[i].z;
		dx=(x-eyes.z)/.29;dy=(y-eyes.w)/.22;
		float right=exp(-2.0*(dx*dx+dy*dy))*face_motion[i].w;
		float lid=max(left,right);
		float vertical=(-.085*lower+.032*lip)*face_motion[i].x-.19*((y-eyes.y)*left+(y-eyes.w)*right)*face_motion[i].y;
		float outward=.043*lower*face_motion[i].x+.011*lid*face_motion[i].y;
		p+=(face_ups[i].xyz*(vertical*face_ups[i].w)+face_forwards[i].xyz*(outward*face_forwards[i].w))*(fade*face_detail);
	}
	return p;
}
vec3 base_deform(vec3 p){
	p=facial_deform(p);
	for(int i=0;i<pulse_count;i++){
		vec3 d=p-pulse_cells[i].xyz;
		p+=d*pulse_values[i]*exp(-2.0*dot(d,d)/(pulse_cells[i].w*pulse_cells[i].w));
	}
	float co=cos(-circulation),si=sin(-circulation);
	vec2 q=p.yz/body_radii.yz;
	p.yz=vec2(co*q.x-si*q.y,si*q.x+co*q.y)*body_radii.yz;
	for(int i=0;i<3;i++){
		float width=body_radii.z*.6;
		float center=(float(i)-1.0)*body_radii.z*.5;
		float th=tanh((p.z-center)/width);
		float a=clamp(strain[i],-.1,.22);
		float derivative=1.0-a*(1.0-th*th);
		p.z-=a*width*th;p.xy*=inversesqrt(derivative);
	}
	// GLSL pow(x,2) is undefined for x<0, even with an integer
	// exponent. Negative rest coordinates previously disappeared on Vulkan
	// when the rest-pose branch was disabled. Match CPU square arithmetic.
	vec2 yz=p.yz/body_radii.yz;
	p.x+=body_radii.x*idle_shear.x*exp(-dot(yz,yz));
	vec2 xy=p.xy/body_radii.xy;
	p.z+=body_radii.z*idle_shear.z*exp(-dot(xy,xy));
	vec2 xz=p.xz/body_radii.xz;
	p.y+=body_radii.y*idle_shear.y*exp(-dot(xz,xz));
	float width=body_radii.y*.9;
	float v=(p.y+body_radii.y)/width;
	float derivative=1.0-2.0*compression*body_radii.y*v/width*exp(-v*v);
	p.y+=compression*body_radii.y*exp(-v*v);p.xz*=inversesqrt(max(derivative,.12));
	return pose_frame*p;
}
vec3 chain_point(int id,float t,bool posed){
	float u=clamp(t,0.0,1.0)*7.0;int i=min(int(u),6);float f=u-float(i);int offset=id*8;
	vec3 a=posed?chain_pose[offset+max(i-1,0)].xyz:chain_rest[offset+max(i-1,0)].xyz;
	vec3 b=posed?chain_pose[offset+i].xyz:chain_rest[offset+i].xyz;
	vec3 c=posed?chain_pose[offset+i+1].xyz:chain_rest[offset+i+1].xyz;
	vec3 d=posed?chain_pose[offset+min(i+2,7)].xyz:chain_rest[offset+min(i+2,7)].xyz;
	float len=length(c-b);
	vec3 m0=(c-a)*.5,m1=(d-b)*.5;
	m0*=min(1.0,len*.75/max(length(m0),.00001));m1*=min(1.0,len*.75/max(length(m1),.00001));
	return b*(2.0*f*f*f-3.0*f*f+1.0)+m0*(f*f*f-2.0*f*f+f)+c*(-2.0*f*f*f+3.0*f*f)+m1*(f*f*f-f*f);
}
vec3 chain_tangent(int id,float t,bool posed){return normalize(chain_point(id,min(1.0,t+.001),posed)-chain_point(id,max(0.0,t-.001),posed));}
mat3 chain_frame(int id,float t,bool posed){
	float u=clamp(t,0.0,1.0)*7.0;int i=min(int(u),6);int offset=id*8;
	vec3 a=posed?chain_pose_normal[offset+i].xyz:chain_rest_normal[offset+i].xyz;
	vec3 b=posed?chain_pose_normal[offset+i+1].xyz:chain_rest_normal[offset+i+1].xyz;
	vec3 tangent=chain_tangent(id,t,posed);
	vec3 normal=mix(a,b,u-float(i));normal=normalize(normal-tangent*dot(normal,tangent));
	return mat3(normal,normalize(cross(tangent,normal)),tangent);
}
uniform float secondary_time=0.0;
uniform float secondary_gain=1.0;
vec3 unbound_deform(vec3 rest,vec4 bind,vec4 anchor){
	if(bind.z<.7||secondary_gain<=0.0)return base_deform(rest);
	float range=max(bind.y,.06);
	float t=clamp((length(rest-anchor.xyz)/range-.12)/.88,0.0,1.0);
	float gain=t*t*(3.0-2.0*t)*min(range*.095,.13)*anchor.w*secondary_gain;
	float offset=bind.w*6.28318530718,lag=t*1.9;
	vec3 motion=vec3(sin(secondary_time*1.7+offset-lag),sin(secondary_time*1.13+offset*1.7-lag)*.42,cos(secondary_time*1.37+offset+lag));
	return base_deform(rest+motion*gain);
}
vec3 deform_vertex(vec3 rest,vec4 bind,vec4 chain,vec4 anchor){
	if(rest_pose)return rest;
	int id=int(chain.x+.1)-1;
	if(bind.z<-.5){
		int other=int(chain.z+.1)-1;
		if(id>=0&&other>=0&&id<chain_count&&other<chain_count){
			vec3 a=chain_point(id,chain.y,true),b=chain_point(other,chain.y,true);
			vec3 axis=chain_tangent(id,chain.y,true)+chain_tangent(other,chain.y,true);
			vec3 n=normalize(cross(b-a,axis));
			return mix(a,b,chain.w)+n*(anchor.x-anchor.y*4.0*chain.w*(1.0-chain.w));
		}
	}
	if(id>=0&&id<chain_count){vec3 posed=chain_point(id,chain.y,true)+chain_frame(id,chain.y,true)*anchor.xyz;if(chain.w>=.999)return posed;return mix(base_deform(rest),posed,chain.w);}
	return unbound_deform(rest,bind,anchor);
}
mat3 sheet_frame(int first,int second,float t,bool posed){
	vec3 x=normalize(chain_point(second,t,posed)-chain_point(first,t,posed));
	vec3 y=chain_tangent(first,t,posed)+chain_tangent(second,t,posed);
	y=normalize(y-x*dot(x,y));
	return mat3(x,y,normalize(cross(x,y)));
}
vec3 deform_normal(vec3 rest,vec3 deformed,vec3 normal,vec4 bind,vec4 chain,vec4 anchor){
	if(rest_pose)return normal;
	int id=int(chain.x+.1)-1;
	if(bind.z<-.5){int other=int(chain.z+.1)-1;if(id>=0&&other>=0&&id<chain_count&&other<chain_count)return normalize(sheet_frame(id,other,chain.y,true)*transpose(sheet_frame(id,other,chain.y,false))*normal);}
	bool has_chain=id>=0&&id<chain_count;
	if(has_chain&&chain.w>=.999)return normalize(chain_frame(id,chain.y,true)*transpose(chain_frame(id,chain.y,false))*normal);
	// For an unbound vertex the rendered position already contains the
	// exact center sample needed by the finite differences below.
	float e=.0007;vec3 p=has_chain?unbound_deform(rest,bind,anchor):deformed;
	vec3 x=(unbound_deform(rest+vec3(e,0,0),bind,anchor)-p)/e;
	vec3 y=(unbound_deform(rest+vec3(0,e,0),bind,anchor)-p)/e;
	vec3 z=(unbound_deform(rest+vec3(0,0,e),bind,anchor)-p)/e;
	vec3 shell=normalize(cross(y,z)*normal.x+cross(z,x)*normal.y+cross(x,y)*normal.z);
	if(has_chain){vec3 posed=normalize(chain_frame(id,chain.y,true)*transpose(chain_frame(id,chain.y,false))*normal);return normalize(mix(shell,posed,chain.w));}
	return shell;
}
