extends RefCounted
## Original external game-art archery profiles; no operating mechanism simulation.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func mid(c:Dictionary,k:String,d:String)->String:return str(c.get("materials",{}).get(k,d))
static func part(root:Node3D,mesh:Mesh,label:String,c:Dictionary,key:String,fallback:String,volume:float=0)->MeshInstance3D:
 var material:=mid(c,key,fallback)
 return G.mesh_node(root,mesh,label,M.make(material,float(c.get("condition",1)),int(c.get("seed",0)),float(c.get("quality",1))),material,volume)
static func fixed(root:Node3D,mesh:Mesh,label:String,c:Dictionary,material:String)->MeshInstance3D:
 return G.mesh_node(root,mesh,label,M.make(material,float(c.get("condition",1)),int(c.get("seed",0)),float(c.get("quality",1))),material)
static func warp_mesh(mesh:Mesh,fn:Callable)->ArrayMesh:
 var a:Array=mesh.surface_get_arrays(0);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX]
 for i in v.size():v[i]=fn.call(v[i])
 a[Mesh.ARRAY_VERTEX]=v
 var result:=ArrayMesh.new();result.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
 var st:=SurfaceTool.new();st.create_from(result,0);st.generate_normals();st.generate_tangents();return st.commit()
static func rounded_path(points:Array,steps:int=7)->Array:
 var out:Array=[]
 for j in range(points.size()-1):
  var a:Vector3=points[maxi(j-1,0)];var b:Vector3=points[j];var cc:Vector3=points[j+1];var d:Vector3=points[mini(j+2,points.size()-1)]
  for i in range(steps):out.append(b.cubic_interpolate(cc,a,d,float(i)/steps))
 out.append(points[-1]);return out
static func contact(root:Node3D,label:String,point:Vector3,target:String,tolerance:float)->void:
 var rows:Array=root.get_meta("intended_contacts",[]);rows.append({"id":label,"point":[point.x,point.y,point.z],"target_path":target,"max_gap_m":tolerance});root.set_meta("intended_contacts",rows)
static func build(root:Node3D,c:Dictionary,id:String)->void:
 if id=="crossbow":crossbow(root,c)
 else:bow(root,c)
 root.set_meta("archery_art_version","0.2.0")
 root.set_meta("external_game_prop_only",true)
 root.set_meta("sockets",[])

static func bow(root:Node3D,c:Dictionary)->void:
 var h:float=p(c,"length",1.5);var width:float=p(c,"limb_width",.038);var grip_length:float=minf(p(c,"grip_length",.14),h*.22)
 var rng:=RandomNumberGenerator.new();rng.seed=int(c.get("seed",731))+7331
 var style:int=rng.randi_range(0,2);var recurve:float=p(c,"recurve",.35);var body:String=mid(c,"body","hardwood")
 var quality:float=float(c.get("quality",1));var rows:int=56+int(c.get("lod",1))*16;var sides:int=16
 var brace:float=h*(.085+rng.randf_range(-.012,.012));var reflex:float=(.022+.012*style)*recurve
 if body=="composite":reflex*=1.35
 var section:Callable=func(t:float)->Vector4:
  var distance:float=absf(t-.5)*2;var tip:float=smoothstep(.77,1,distance)
  var cx:float=brace*sin(t*PI)-reflex*sin(tip*PI)
  var central:float=exp(-pow((t-.5)*h/maxf(grip_length*.52,.03),4))
  var halfwidth:float=lerpf(width*.52,width*.14,pow(distance,1.55))*(1-.20*central)
  var halfdepth:float=lerpf(.0105,.0035,pow(distance,1.25))+.0050*central
  halfwidth*=1+(1-quality)*.025*sin(t*PI*3+style)
  return Vector4(cx,h*t,halfdepth,halfwidth)
 var rings:Array=[]
 for j in range(rows+1):
  var s:Vector4=section.call(float(j)/rows);rings.append(Vector3(s.y,s.z,s.w))
 var mesh:=warp_mesh(G.loft(rings,sides,0,0,0,3.3 if body=="composite" else 2.1 if body=="bamboo" else 2.7),func(v:Vector3)->Vector3:
  var s:Vector4=section.call(v.y/h);return v+Vector3(s.x,0,0))
 part(root,mesh,"BowStaveBody",c,"body","hardwood",h*width*.011)
 var grip_rows:Array=[];var low:float=.5-grip_length/h*.5;var high:float=.5+grip_length/h*.5
 for i in range(13):
  var s:Vector4=section.call(lerpf(low,high,float(i)/12));grip_rows.append(Vector3(s.y,s.z+.002,s.w+.002))
 var sleeve:=warp_mesh(G.loft(grip_rows,20,0,0,0,2.5),func(v:Vector3)->Vector3:
  var s:Vector4=section.call(v.y/h);return v+Vector3(s.x,0,0))
 part(root,sleeve,"FittedGripBinding",c,"grip","leather",grip_length*width*.002)
 # Flat overlapping turns communicate a leather-wrapped handgrip rather than token wire.
 for j in range(6):
  var y:float=h*low+(j+.35)*grip_length/6;var s:Vector4=section.call(y/h);var edge:Array=[]
  for k in range(33):
   var a:float=TAU*k/32;edge.append(Vector3(s.x+cos(a)*(s.z+.0024),y+grip_length*.012*sin(a),sin(a)*(s.w+.0024)))
  fixed(root,G.tube(edge,.00065,5),"GripSeam"+str(j),c,mid(c,"grip","leather"))
 var lower:Vector4=section.call(0.0);var upper:Vector4=section.call(1.0)
 var a:=Vector3(lower.x,lower.y,0);var b:=Vector3(upper.x,upper.y,0)
 part(root,G.tube([a,b],.0013,8),"BowString",c,"fittings","woven_rope")
 for top in [false,true]:
  var lo:float=.973 if top else 0;var hi:float=1.0 if top else .027;var cap_rows:Array=[]
  for j in range(5):
   var s:Vector4=section.call(lerpf(lo,hi,float(j)/4));cap_rows.append(Vector3(s.y,s.z+.0012,s.w+.0012))
  var cap:=warp_mesh(G.loft(cap_rows,16,0,0,0,2.7),func(v:Vector3)->Vector3:
   var s:Vector4=section.call(v.y/h);return v+Vector3(s.x,0,0))
  fixed(root,cap,"HornTipCap"+str(top),c,"horn")
 if body=="bamboo":
  for t in [.14,.30,.70,.86]:
   var s:Vector4=section.call(t);var path:Array=[]
   for j in range(17):
    var a2:float=PI*float(j)/16;path.append(Vector3(s.x+cos(a2)*s.z,s.y,sin(a2)*s.w))
   fixed(root,G.tube(path,.0013,6),"BambooBackNode"+str(t),c,"bamboo")
 contact(root,"string_lower",a,"BowStaveBody",.008);contact(root,"string_upper",b,"BowStaveBody",.008)
 root.set_meta("seed_style",["long_flat_limb","soft_recurve","narrow_shouldered"][style])
 root.set_meta("assemblies",{"body":["BowStaveBody"],"connections":["BowString","FittedGripBinding"]})

static func crossbow(root:Node3D,c:Dictionary)->void:
 var length:float=p(c,"length",.75);var span:float=p(c,"width",.7);var thickness:float=p(c,"thickness",.055)
 var drop:float=p(c,"stock_drop",.033);var limb_width:float=p(c,"limb_width",.032)
 var rng:=RandomNumberGenerator.new();rng.seed=int(c.get("seed",731))+9329;var style:int=rng.randi_range(0,2)
 var front:float=length*.84;var top:float=.15;var rows:int=48;var cross_power:float=4.2 if mid(c,"body","hardwood") in ["polymer","composite"] else 3.5
 cross_power+=.65*(1-float(c.get("quality",1)))-.18*(1-float(c.get("condition",1)))
 var shoulder_at:float=rng.randf_range(.265,.315);var palm_at:float=rng.randf_range(.43,.49);var stock_scale:float=rng.randf_range(.94,1.06)
 var section:Callable=func(t:float)->Vector4:
  var butt:float=1-smoothstep(.08,.32,t);var shoulder:float=exp(-pow((t-shoulder_at)*9,2));var palm:float=exp(-pow((t-palm_at)*9,2))
  var halfwidth:float=thickness*(.44+.17*butt-.09*shoulder+.04*palm)
  var halfheight:float=thickness*(.35+.30*butt+.12*palm)
  var cy:float=top-halfheight-drop*butt
  halfwidth*=stock_scale*(1+.04*style*sin(t*PI))
  return Vector4(halfwidth,cy,halfheight,t*length)
 var stock_rows:Array=[]
 for j in range(rows+1):
  var s:Vector4=section.call(float(j)/rows);stock_rows.append(Vector3(s.w,s.x,s.z))
 var stock:=warp_mesh(G.loft(stock_rows,20,0,0,0,cross_power),func(v:Vector3)->Vector3:
  var s:Vector4=section.call(v.y/length);return Vector3(v.x,s.y+v.z,v.y))
 # Axis permutation above mirrors the section, so correct clockwise indices explicitly.
 stock=reverse_faces(stock)
 part(root,stock,"ShapedStockBody",c,"body","hardwood",length*thickness*thickness*.70)
 var limb_rows:Array=[];var bend:float=.085+.012*style;var limb_material:String=mid(c,"limbs","composite")
 for j in range(49):
  var u:float=float(j)/48;var t:float=absf(u-.5)*2;var halfdepth:float=lerpf(.005 if limb_material in ["steel","stainless_steel"] else .009 if limb_material=="hardwood" else .007,.0025,pow(t,1.3));var halfwidth:float=lerpf(limb_width*.70,limb_width*.20,pow(t,1.35))
  limb_rows.append(Vector3((u-.5)*span,halfdepth,halfwidth))
 var limb:=warp_mesh(G.loft(limb_rows,16,0,0,0,3.2),func(v:Vector3)->Vector3:
  var t:float=absf(v.y/(span*.5));return Vector3(v.y,top+.010-v.x,front-bend*t*t+v.z))
 part(root,limb,"FlatTaperedLimbBody",c,"limbs","composite",span*limb_width*.008)
 var mount_mid:=Vector3(0,top+.006,front)
 var fitting:String=mid(c,"fittings","steel")
 var is_fiber:bool=fitting in ["woven_rope","plant_fiber","cotton"]
 var mount:=fixed(root,G.rounded_box(Vector3(thickness*1.42,.039,limb_width*1.85),.004),"SeatedLimbMount",c,"hardwood" if is_fiber else fitting);mount.position=mount_mid
 if is_fiber:
  for band_index in range(3):
   var z:float=front+(band_index-1)*.009;var x:float=thickness*.74
   var wrap:Array=rounded_path([Vector3(-x,top-.040,z),Vector3(-x,top+.030,z),Vector3(x,top+.030,z),Vector3(x,top-.040,z),Vector3(-x,top-.040,z)])
   part(root,G.tube(wrap,.0022,8),"LimbCordBinding"+str(band_index),c,"fittings","woven_rope")
 var left:=Vector3(-span*.5,top+.010,front-bend);var right:=Vector3(span*.5,top+.010,front-bend)
 part(root,G.tube([left,right],.0015,8),"RestingBowString",c,"string","woven_rope")
 # Broad top bearing strips run along the tiller; this is exterior visual detail only.
 for side in [-1.0,1.0]:
  var rail:=fixed(root,G.rounded_box(Vector3(.006,.003,length*.46),.001),"TopRail"+str(side),c,"horn");rail.position=Vector3(side*.008,top+.001,length*.55)
 # Long grip sleeve follows the stock contour rather than a floating box.
 var grip_rows:Array=[]
 for j in range(13):
  var t:float=lerpf(.33,.51,float(j)/12);var s:Vector4=section.call(t);grip_rows.append(Vector3(s.w,s.x+.0018,s.z+.0018))
 var sleeve:=warp_mesh(G.loft(grip_rows,20,0,0,0,cross_power),func(v:Vector3)->Vector3:
  var s:Vector4=section.call(v.y/length);return Vector3(v.x,s.y+v.z,v.y))
 part(root,reverse_faces(sleeve),"StockGripBinding",c,"grip","leather",length*.18*thickness*.004)
 var guard_z:float=length*.44;var under:Vector4=section.call(.44);var y:float=under.y-under.z
 var guard:Array=rounded_path([Vector3(0,y+.004,guard_z-.035),Vector3(0,y-.040,guard_z-.045),Vector3(0,y-.050,guard_z+.025),Vector3(0,y+.004,guard_z+.050)])
 fixed(root,G.tube(guard,.0035,8),"TriggerGuard",c,"steel")
 var trigger_pivot:=Vector3(0,y+.008,guard_z+.018)
 var trigger_mesh:=warp_mesh(G.tube(rounded_path([trigger_pivot,Vector3(0,y-.019,guard_z+.012),Vector3(0,y-.030,guard_z)]),.003,8),func(v:Vector3)->Vector3:return v-trigger_pivot)
 var trigger:=fixed(root,trigger_mesh,"Trigger",c,"steel");trigger.position=trigger_pivot;trigger.set_meta("moving",true);trigger.set_meta("motion_type","hinge");trigger.set_meta("hinge_axis","X")
 var nose:Vector4=section.call(.985);var loop_y:float=nose.y;var half:float=thickness*.44
 var stirrup:Array=rounded_path([Vector3(-half,loop_y,length*.96),Vector3(-half-.018,loop_y,length+.035),Vector3(-half-.012,loop_y,length+.105),Vector3(half+.012,loop_y,length+.105),Vector3(half+.018,loop_y,length+.035),Vector3(half,loop_y,length*.96)])
 fixed(root,G.tube(stirrup,.0045,10),"ConnectedStirrup",c,"steel")
 for side in [-1.0,1.0]:
  var rivet:=fixed(root,G.loft([Vector3(-.002,.004,.004),Vector3(.002,.005,.005)],12),"MountPin"+str(side),c,"steel");rivet.rotation.z=side*PI*.5;rivet.position=Vector3(side*thickness*.72,top+.006,front)
 contact(root,"limb_mount",mount_mid,"FlatTaperedLimbBody",.012)
 contact(root,"stirrup_left",stirrup[0],"ShapedStockBody",.007);contact(root,"stirrup_right",stirrup[-1],"ShapedStockBody",.007)
 contact(root,"guard_front",guard[-1],"ShapedStockBody",.012);contact(root,"guard_rear",guard[0],"ShapedStockBody",.012)
 root.set_meta("seed_style",["slender_tiller","rounded_sporting_stock","broad_grip_stock"][style])
 root.set_meta("assemblies",{"body":["ShapedStockBody","FlatTaperedLimbBody"],"connections":["SeatedLimbMount","RestingBowString","ConnectedStirrup","TriggerGuard"]})
static func reverse_faces(mesh:ArrayMesh)->ArrayMesh:
 var a:Array=mesh.surface_get_arrays(0);var indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
 for i in range(0,indices.size(),3):var t:int=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=t
 a[Mesh.ARRAY_INDEX]=indices;var n:=ArrayMesh.new();n.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
 var st:=SurfaceTool.new();st.create_from(n,0);st.generate_normals();st.generate_tangents();return st.commit()
