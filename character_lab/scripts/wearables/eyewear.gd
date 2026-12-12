extends RefCounted
## Fitted front rims, bridged nose pads and smoothly curved ear hooks.
static func build(root:Node3D,body:MeshInstance3D,config:Dictionary,centers:Array[Vector3],bone:int)->void:
 var W=load('res://character_lab/scripts/wearables/wearables.gd');var Q=load('res://character_lab/scripts/surface_query.gd');var query=root.get_meta('anchor_query');var style=str(config.get('glasses','none'))
 if style=='none':return
 var ey=(centers[0].y+centers[1].y)*.5+float(config.get('glasses_height',0.))*.001
 var middle=(centers[0]+centers[1])*.5;var bridge_hit=Q.project(query,Vector3(0,ey+.005,middle.z+.018),Vector3.BACK,.06);var front=maxf(middle.z+.018,float(bridge_hit.get('position',middle).z)+.004)+float(config.get('glasses_depth',0.))*.001
 var wire=style in ['wire round','aviator','frameless','half rim'];var radius=(.0008 if wire else .00165)*float(config.get('frame_thickness',1.))
 var frame=W._material(Color(str(config.get('frame_color','#25272b'))),.8 if wire else .05,.25 if wire else .38);frame.resource_name='AccessoryFrame'
 var pad=W._material(Color(.65,.59,.48,.32),0.,.36);pad.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA
 var tint=float(config.get('lens_tint',.1));if style in ['sunglasses','aviator','sport']:tint=maxf(tint,.65)
 var lens=W._material(Color(.68-tint*.61,.76-tint*.68,.8-tint*.7,.045+tint*.82),0.,.09);lens.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA;lens.metallic_specular=.42;lens.clearcoat_enabled=true;lens.clearcoat=.6;lens.clearcoat_roughness=.08;lens.resource_name='AccessoryLens';lens.cull_mode=BaseMaterial3D.CULL_BACK
 var paths=[];var inners=[]
 for side in 2:
  var sign_=-1. if side==0 else 1.;var width=.025*float(config.get('glasses_scale',1.));var height=.018
  if style=='oval':height=.014
  if style=='micro round':width*=.78;height*=.78
  if style=='sport':height=.014;width*=1.15
  var center=Vector3(centers[side].x,ey,front);var rim=PackedVector3Array()
  for i in 65:
   var angle=float(i)/64*TAU;var x=cos(angle);var y=sin(angle)
   if style in ['rectangular','rounded square','sunglasses','sport']:x=signf(x)*pow(absf(x),.46);y=signf(y)*pow(absf(y),.55)
   if style=='cat eye':y+=pow(maxf(0.,x*sign_),2.)*.38
   if style=='aviator':y-=maxf(0.,-sin(angle))*.22; x*=1.-maxf(0.,-sin(angle))*.12
   var p=center+Vector3(x*width,y*height,-pow(x,2)*(.005 if style=='sport' else .001))
   rim.append(p)
  if style!='frameless':
   if style=='half rim':paths.append(rim.slice(0,33))
   else:paths.append(rim)
  W._add_mesh(root,body,_lens(rim,center,bone),'EyewearLens'+str(side),lens)
  inners.append(center+Vector3(-sign_*width,.003,0))
  var hinge=center+Vector3(sign_*width,.002,-.001)
  var ear=Q.project(query,Vector3(sign_*.092,ey-.008,middle.z-.095),Vector3.RIGHT*sign_,.065)
  var support:Vector3=ear.get('position',Vector3(sign_*.08,ey-.008,middle.z-.09));support+=Vector3(sign_*.003,.006,0)
  var temple=_bezier(hinge,hinge+Vector3(sign_*.006,0,-.025),support+Vector3(0,.003,.035),support,16)
  temple.append_array(_bezier(support,support+Vector3(0,0,-.009),support+Vector3(-sign_*.002,-.017,-.009),support+Vector3(-sign_*.003,-.022,.002),10).slice(1));paths.append(temple)
  var pad_point=Vector3(sign_*.009,ey-.007,front-.004);W._add_mesh(root,body,W._disc(pad_point,.0028,.0042,bone),'NosePad'+str(side),pad)
 paths.append(_bezier(inners[0],Vector3(-.005,ey+.008,front+.001),Vector3(.005,ey+.008,front+.001),inners[1],12))
 if style=='aviator':paths.append(_bezier(inners[0]+Vector3(0,.007,0),Vector3(-.006,ey+.016,front),Vector3(.006,ey+.016,front),inners[1]+Vector3(0,.007,0),10))
 W._add_mesh(root,body,W._tubes(paths,radius,bone),'EyewearFrames',frame)
static func _bezier(a:Vector3,b:Vector3,c:Vector3,d:Vector3,steps:int)->PackedVector3Array:
 var result=PackedVector3Array()
 for i in steps+1:
  var t=float(i)/steps;var u=1.-t;result.append(a*u*u*u+b*3.*u*u*t+c*3.*u*t*t+d*t*t*t)
 return result
static func _lens(rim:PackedVector3Array,center:Vector3,bone:int)->ArrayMesh:
 var surface=SurfaceTool.new();surface.begin(Mesh.PRIMITIVE_TRIANGLES)
 for i in rim.size()-1:
  for point in [center+Vector3(0,0,-.0008),rim[i+1]+Vector3(0,0,-.0004),rim[i]+Vector3(0,0,-.0004)]:
   surface.set_normal(Vector3((point.x-center.x)*.8,(point.y-center.y)*.8,1.).normalized());surface.set_bones(PackedInt32Array([bone,0,0,0]));surface.set_weights(PackedFloat32Array([1,0,0,0]));surface.add_vertex(point)
 return surface.commit()
