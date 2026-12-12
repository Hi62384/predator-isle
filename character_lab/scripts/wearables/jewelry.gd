extends RefCounted
static func add(root:Node3D,body:MeshInstance3D,config:Dictionary,eye_y:float,head_bone:int,metal:Material)->void:
 var W=load('res://character_lab/scripts/wearables/wearables.gd');var Q=load('res://character_lab/scripts/surface_query.gd');var query=root.get_meta('anchor_query');var sk:Skeleton3D=body.get_node_or_null(body.skeleton)
 var stone=W._material(Color(str(config.get('gem_color','#356d88'))),.08,.16);stone.resource_name='AccessoryGem';stone.clearcoat_enabled=true;stone.clearcoat=.8
 for side in ['L','R']:
  var selected=str(config.get('jewelry_side','both'));if selected!='both' and selected!=('left' if side=='L' else 'right'):continue
  var wrist=sk.find_bone('wrist.'+side);var elbow=sk.find_bone('lowerarm01.'+side)
  if wrist>=0 and elbow>=0 and str(config.get('bracelet','none'))!='none':
   var center=sk.get_bone_global_rest(wrist).origin;var axis=(center-sk.get_bone_global_rest(elbow).origin).normalized();center-=axis*.018
   var bone=W._bind_index(body,'wrist.'+side);var path=_fitted_ring(query,center,axis,.035,.003);var style=str(config.bracelet)
   if style=='beads':
    for i in range(0,path.size()-1,3):W._add_mesh(root,body,W._ellipsoid(path[i],Vector3.ONE*.0033,bone),'WristBead'+side+str(i),stone)
   elif style=='cuff':
    W._add_mesh(root,body,W._tubes([path],.0038,bone),'WristCuff'+side,metal)
    var second=PackedVector3Array()
    for p in path:second.append(p+axis*.009)
    W._add_mesh(root,body,W._tubes([second],.002,bone),'WristCuffEdge'+side,metal)
   else:W._add_mesh(root,body,W._tubes([path],.0015,bone),'WristChain'+side,metal)
  var finger=sk.find_bone('finger2-1.'+side);var next=sk.find_bone('finger2-2.'+side)
  if finger>=0 and next>=0 and str(config.get('ring','none'))!='none':
   var center=sk.get_bone_global_rest(finger).origin.lerp(sk.get_bone_global_rest(next).origin,.3);var axis=(sk.get_bone_global_rest(next).origin-sk.get_bone_global_rest(finger).origin).normalized();var bone=W._bind_index(body,'finger2-1.'+side);var path=_fitted_ring(query,center,axis,.012,.0011)
   W._add_mesh(root,body,W._tubes([path],.0012,bone),'FingerRing'+side,metal)
   if config.ring=='gem':
    var point=path[0]
    for p in path:
     if p.z<point.z:point=p
    W._add_mesh(root,body,W._ellipsoid(point,Vector3(.004,.003,.003),bone),'RingGem'+side,stone)
 var piercing=str(config.get('piercing','none'))
 if piercing!='none':
  var point=Vector3(.015,eye_y-.055,.15);var normal=Vector3.BACK
  if piercing=='septum':point=Vector3(0,eye_y-.066,.16)
  elif piercing=='lip ring':point=Vector3(.022,eye_y-.105,.13)
  elif piercing=='brow bar':point=Vector3(.048,eye_y+.026,.12)
  var hit=Q.project(query,point,normal,.09);point=hit.get('position',point)+normal*.0018
  if piercing=='nose stud':W._add_mesh(root,body,W._ellipsoid(point,Vector3.ONE*.0022,head_bone),'NoseStud',stone)
  elif piercing=='brow bar':
   var a=point+Vector3(-.003,-.005,0);var b=point+Vector3(.003,.005,0);W._add_mesh(root,body,W._tubes([PackedVector3Array([a,b])],.0008,head_bone),'BrowBar',metal)
   for p in [a,b]:W._add_mesh(root,body,W._ellipsoid(p,Vector3.ONE*.0016,head_bone),'BrowEnd'+str(p),metal)
  else:
   var path=PackedVector3Array();var radius=.0045 if piercing=='septum' else .0055
   for i in 33:
    var t=TAU*i/32.;path.append(point+Vector3(cos(t)*radius,sin(t)*radius-radius*.6,0))
   W._add_mesh(root,body,W._tubes([path],.00085,head_bone),'PiercingRing',metal)
 var hair_item=str(config.get('hair_accessory','none'))
 if hair_item!='none':
  var paths=[];var center=Vector3(.06,eye_y+.055,.03);var hit=Q.project(query,center,Vector3.RIGHT,.08);center=hit.get('position',center)+Vector3(.006,0,0)
  if hair_item=='barrette':
   paths.append(PackedVector3Array([center+Vector3(0,-.018,.003),center+Vector3(.002,.018,-.003)]))
   paths.append(PackedVector3Array([center+Vector3(0,-.018,-.002),center+Vector3(.002,.018,-.008)]))
  else:
   for i in 2:paths.append(PackedVector3Array([center+Vector3(i*.003,-.02,.005),center+Vector3(i*.003,.02,-.005),center+Vector3(i*.003,.018,-.01)]))
  W._add_mesh(root,body,W._tubes(paths,.001,head_bone),'HairAccessory',metal)
static func _fitted_ring(query,center:Vector3,axis:Vector3,radius:float,clearance:float)->PackedVector3Array:
 var Q=load('res://character_lab/scripts/surface_query.gd');var x=axis.cross(Vector3.UP).normalized()
 if x.length_squared()<.1:x=axis.cross(Vector3.RIGHT).normalized()
 var y=axis.cross(x).normalized();var path=PackedVector3Array()
 for i in 49:
  var t=TAU*i/48.;var direction=x*cos(t)+y*sin(t);var point=center+direction*radius;var hit=Q.project(query,point,direction,radius*1.5)
  path.append(hit.get('position',point)+direction*clearance)
 return path
