extends RefCounted
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const SPEARS=["staff","short_spear","long_spear","broad_headed","polearm"]
const SHIELDS=["buckler","round","oval","kite","heater","rectangular","tower"]
static func supports(id:String)->bool:return id in ["staff","spear","round_shield","kite_shield","tower_shield"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func enabled(c:Dictionary,k:String,d:bool)->bool:return bool(c.get("optional_components",{}).get(k,d))
static func mat(c:Dictionary,k:String,d:String)->String:return M.canonical_id(str(c.get("materials",{}).get(k,d)))
static func part(r:Node3D,c:Dictionary,mesh:Mesh,name:String,key:String,fallback:String,volume:float=0)->MeshInstance3D:
 var mid=mat(c,key,fallback);var n=G.mesh_node(r,mesh,name,M.make(mid,float(c.get("condition",1)),int(c.get("seed",1)),float(c.get("quality",1))),mid,volume)
 n.set_meta("component_id",key);n.set_meta("uv_units","metres");return n
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 if not supports(str(bp.get("id",""))):return null
 var id:String=str(c.get("profile_id",""))
 if id not in SPEARS and id not in SHIELDS:return null
 var r=Node3D.new();r.name="SpearStaff" if id in SPEARS else "Shield";r.set_meta("profile_id",id);r.set_meta("complete",true)
 if id in SPEARS:_spear(r,c,id)
 else:_shield(r,c,id)
 return r
static func metric(mesh:ArrayMesh,perimeter:float,height:float)->ArrayMesh:
 var result=ArrayMesh.new()
 for s in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(s);var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV];var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
  for i in uv.size():uv[i]=Vector2(v[i].x,v[i].z) if absf(n[i].y)>.85 else Vector2(uv[i].x*perimeter,uv[i].y*height)
  a[Mesh.ARRAY_TEX_UV]=uv;var one=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(result)
 return result
static func _spear(r:Node3D,c:Dictionary,id:String)->void:
 var length=p(c,"length",1.8);var radius=p(c,"diameter",.028)*.5;var taper=p(c,"taper",.20);var bend=p(c,"curvature",.012)
 var shaftmat=mat(c,"shaft","hardwood");var bamboo=shaftmat=="bamboo";var metal=M.material_family(shaftmat)=="metals"
 if bamboo or metal:bend*=.12
 var seed_value=int(c.get("seed",731));var rng=RandomNumberGenerator.new();rng.seed=seed_value+733
 var shoulder=rng.randf_range(.35,.60);var asym=rng.randf_range(-1,1);var rows=[];var sides=12+int(c.get("lod",1))*4
 for j in range(41):
  var t=float(j)/40;var rad=radius*(1-taper*t+.07*exp(-pow((t-shoulder)*5,2)))
  if bamboo:rad=radius*(1-taper*t*.6)
  rows.append(Vector3(t*length,rad,rad*(.89+.04*asym if not metal and not bamboo else 1)))
 part(r,c,metric(G.loft(rows,sides,bend,0,seed_value),TAU*radius,length),"TaperedShaft","shaft","hardwood",PI*radius*radius*length*(.25 if metal else .85))
 if bamboo:
  var count=clampi(int(length/.28),3,9)
  for j in range(1,count):
   var t=float(j)/count;var rad=radius*(1-taper*t*.6)
   var node=part(r,c,metric(G.loft([Vector3(t*length-.004,rad*1.01,rad*1.01),Vector3(t*length,rad*1.12,rad*1.12),Vector3(t*length+.006,rad*1.01,rad*1.01)],sides),TAU*rad,.010),"CulmNode"+str(j),"shaft","bamboo")
   node.position.x=bend*sin(t*PI)*t
 var gy=length*.43;var gl=p(c,"grip_length",.24);var gr=radius*(1-taper*.43+.07*exp(-pow((.43-shoulder)*5,2)))+.002
 var gripmat=mat(c,"grip","leather");var gripmesh:ArrayMesh
 if M.material_family(gripmat)=="cordage":
  var coil=[];var turns=clampi(int(gl/.004),12,70)
  for j in range(turns*10+1):
   var t=float(j)/(turns*10);var yy=gy-gl*.5+t*gl;var u=yy/length;var rr=radius*(1-taper*u+.07*exp(-pow((u-shoulder)*5,2)))+.0018
   if bamboo:rr=radius*(1-taper*u*.6)+.0018
   coil.append(Vector3(bend*sin(u*PI)*u+cos(t*turns*TAU)*rr,yy,sin(t*turns*TAU)*rr))
  gripmesh=G.tube(coil,.0018,6)
 else:
  var griprows=[]
  for j in range(33):
   var t=float(j)/32;var yy=gy-gl*.5+t*gl;var u=yy/length;var rr=radius*(1-taper*u+.07*exp(-pow((u-shoulder)*5,2)))+.002
   if bamboo:rr=radius*(1-taper*u*.6)+.002
   if gripmat=="natural_rubber":rr+=.0012*pow(.5+.5*cos(t*TAU*8),4)
   griprows.append(Vector3(yy,rr,rr))
  gripmesh=G.loft(griprows,sides)
  var ga=gripmesh.surface_get_arrays(0);var gv:PackedVector3Array=ga[Mesh.ARRAY_VERTEX]
  for j in gv.size():
   var u=gv[j].y/length;gv[j].x+=bend*sin(u*PI)*u
  ga[Mesh.ARRAY_VERTEX]=gv;var gm=ArrayMesh.new();gm.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,ga);var gs=SurfaceTool.new();gs.create_from(gm,0);gs.generate_normals();gs.generate_tangents();gripmesh=gs.commit()
 part(r,c,gripmesh,"FittedHandGrip","grip","leather")
 if gripmat in ["leather","canvas"]:
  var seam=[]
  for j in range(17):
   var t=float(j)/16;var yy=gy-gl*.5+t*gl;var u=yy/length;var rr=radius*(1-taper*u+.07*exp(-pow((u-shoulder)*5,2)))+.0026
   if bamboo:rr=radius*(1-taper*u*.6)+.0026
   seam.append(Vector3(bend*sin(u*PI)*u,yy,rr))
  part(r,c,A.band(seam,.006,.001),"GripOverlapSeam","grip","leather")
 if enabled(c,"end_cap",true):part(r,c,metric(G.loft([Vector3(-.006,radius*.95,radius*.95),Vector3(.025,radius*1.04,radius*1.04)],sides),TAU*radius,.031),"HeelCap","end_cap","steel")
 if enabled(c,"point",id!="staff"):
  var hl=p(c,"head_length",.26);var width=p(c,"head_width",.055);var thick=p(c,"head_thickness",.008);var stone=M.material_family(mat(c,"head","steel"))=="stone"
  var rings=[];var centers=[];var n=24
  for j in range(n+1):
   var t=float(j)/n;var shape=sin(pow(t,.72)*PI)
   if id=="long_spear":shape=sin(pow(t,.48)*PI)*(.8+.2*t)
   elif id=="broad_headed":shape=pow(sin(t*PI),.72)
   elif id=="polearm":shape=pow(sin(t*PI),.62)*(1+.24*sin(t*PI))
   shape=maxf(.025,shape);rings.append(Vector3(length-.018+t*hl,width*.5*shape,thick*.5*maxf(.12,shape)));centers.append(width*(.35 if id=="polearm" else .05*asym)*sin(t*PI))
  var mesh=G.loft(rings,8 if stone else 12,0,.035 if stone else 0,seed_value,1.2 if stone else 1.0)
  var arrays=mesh.surface_get_arrays(0);var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
  for j in vertices.size():
   var t=clampf((vertices[j].y-length+.018)/hl*n,0,n);var k=mini(int(t),n-1);vertices[j].x+=lerpf(centers[k],centers[k+1],t-k)
  arrays[Mesh.ARRAY_VERTEX]=vertices;var shaped=ArrayMesh.new();shaped.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);var st=SurfaceTool.new();st.create_from(shaped,0);st.generate_normals();st.generate_tangents()
  part(r,c,metric(st.commit(),width*2,hl),"LeafPoint" if id!="polearm" else "SweptPoleBlade","head","steel",hl*width*thick*.28)
  var top=radius*(1-taper)
  part(r,c,metric(G.loft([Vector3(length-.10,top*1.12,top*1.12),Vector3(length-.035,top*1.10,top*1.10),Vector3(length+.025,width*.16,thick*.65)],sides),TAU*top,.125),"SeatedPointSocket","head" if mat(c,"connection","steel") in ["leather","braided_natural_rope"] else "connection","steel",TAU*top*.10*.002)
  if M.material_family(mat(c,"connection","steel"))=="cordage":
   var cord=[]
   for j in range(97):
    var t=float(j)/96;var angle=t*TAU*8;cord.append(Vector3(cos(angle)*(top*1.12+.0015),length-.09+t*.052,sin(angle)*(top*1.12+.0015)))
   part(r,c,G.tube(cord,.0018,6),"NeckBinding","connection","braided_natural_rope")
  if mat(c,"connection","steel")=="leather":
   for yy in [length-.080,length-.046]:
    var path=[]
    for j in range(33):
     var a=float(j)/32*TAU;path.append(Vector3(cos(a)*(top*1.12+.0015),yy,sin(a)*(top*1.12+.0015)))
    part(r,c,A.band(path,.022,.0025),"BroadLeatherRetention"+str(yy),"connection","leather")
 if enabled(c,"reinforcement",false):
  for at in [.18,.74]:
   var rr=radius*(1-taper*at)+.002;var band=part(r,c,metric(G.loft([Vector3(length*at-.016,rr,rr),Vector3(length*at+.016,rr,rr)],sides),TAU*rr,.032),"ShaftReinforcement"+str(at),"reinforcement","leather")
   band.position.x=bend*sin(at*PI)*at
 var assemblies={"shaft":["TaperedShaft"],"grip":["FittedHandGrip"]}
 if r.has_node("LeafPoint") or r.has_node("SweptPoleBlade"):
  assemblies["point"]=["SweptPoleBlade" if r.has_node("SweptPoleBlade") else "LeafPoint"];assemblies["connection"]=["SeatedPointSocket"]
 r.set_meta("assemblies",assemblies);r.set_meta("sockets",[{"id":"sling_mount","position":[0,length*.25,-radius],"compatible":[]}])
static func perimeter_binding(edge:Array,height:float,depth:float,width:float)->ArrayMesh:
 var v=[];var uv=[];var center=Vector3(0,height*.5,0)
 for j in range(edge.size()-1):
  var a:Vector3=edge[j];var b:Vector3=edge[j+1];var ra=Vector3(a.x,a.y-center.y,0).normalized();var rb=Vector3(b.x,b.y-center.y,0).normalized()
  var ai=a-ra*width*.5;var ao=a+ra*width*.5;var bi=b-rb*width*.5;var bo=b+rb*width*.5;var z=Vector3(0,0,depth*.5)
  A.quad(v,uv,ao-z,bo-z,bo+z,ao+z,(ra+rb).normalized())
  A.quad(v,uv,ai-z,ai+z,bi+z,bi-z,-(ra+rb).normalized())
  A.quad(v,uv,ai+z,ao+z,bo+z,bi+z,Vector3.BACK)
  A.quad(v,uv,ai-z,bi-z,bo-z,ao-z,Vector3.FORWARD)
 return G._mesh(v,uv,false)
static func outline(id:String,count:int=48)->PackedVector2Array:
 var polygon=PackedVector2Array()
 if id in ["buckler","round","oval"]:
  for i in range(count):
   var a=TAU*i/count;polygon.append(Vector2(cos(a)*.5,sin(a)*.5))
  return polygon
 var corners:PackedVector2Array
 if id=="kite":corners=PackedVector2Array([Vector2(0,-.5),Vector2(.45,.12),Vector2(.5,.32),Vector2(.35,.48),Vector2(0,.5),Vector2(-.35,.48),Vector2(-.5,.32),Vector2(-.45,.12)])
 elif id=="heater":corners=PackedVector2Array([Vector2(0,-.5),Vector2(.43,-.07),Vector2(.5,.5),Vector2(-.5,.5),Vector2(-.43,-.07)])
 else:corners=PackedVector2Array([Vector2(-.44,-.5),Vector2(.44,-.5),Vector2(.5,-.44),Vector2(.5,.44),Vector2(.44,.5),Vector2(-.44,.5),Vector2(-.5,.44),Vector2(-.5,-.44)])
 for j in corners.size():
  for k in range(6):polygon.append(corners[j].lerp(corners[(j+1)%corners.size()],float(k)/6))
 return polygon
static func surface_z(x:float,y:float,w:float,h:float,curve:float,id:String)->float:
 var u=clampf(x/(w*.5),-1,1);var v=clampf((y-h*.5)/(h*.5),-1,1)
 return curve*(1-u*u)*(1-v*v if id in ["buckler","round","oval","kite","heater"] else 1)
static func panel_mesh(c:Dictionary,id:String,w:float,h:float,th:float,curve:float)->ArrayMesh:
 var boundary=outline(id);var v=[];var uv=[];var rings=10;var wood=M.material_family(mat(c,"body","hardwood"))=="wood_plants";var organic=M.material_family(mat(c,"body","hardwood"))=="biological_solids";var phase=float(int(c.get("seed",731))%31)/31
 var point=func(i:int,t:float,front:bool)->Vector3:
  var q=boundary[posmod(i,boundary.size())]*t;var x=q.x*w;var y=q.y*h+h*.5;var z=surface_z(x,y,w,h,curve,id)
  if front and wood:z-=.0012*pow(absf(cos((x/w+phase)*PI*9)),24)*(1-pow(t,8))
  if front and organic:z+=.003*sin(t*PI*3)*(1-t)*sin(atan2(q.y,q.x)*6)
  return Vector3(x,y,z+(th*.5 if front else -th*.5))
 for front in [true,false]:
  var normal=Vector3(0,0,1 if front else -1)
  for i in boundary.size():
   var center:Vector3=point.call(i,0,front);var a:Vector3=point.call(i,1.0/rings,front);var b:Vector3=point.call(i+1,1.0/rings,front)
   A.tri(v,uv,center,a,b,normal,Vector2(center.x,center.y),Vector2(a.x,a.y),Vector2(b.x,b.y))
  for j in range(1,rings):
   for i in boundary.size():
    var a:Vector3=point.call(i,float(j)/rings,front);var b:Vector3=point.call(i+1,float(j)/rings,front);var cc:Vector3=point.call(i+1,float(j+1)/rings,front);var d:Vector3=point.call(i,float(j+1)/rings,front)
    A.quad(v,uv,a,b,cc,d,normal,Vector2(a.x,a.y),Vector2(b.x,b.y),Vector2(cc.x,cc.y),Vector2(d.x,d.y))
 for i in boundary.size():
  var a:Vector3=point.call(i,1,true);var b:Vector3=point.call(i+1,1,true);var cc:Vector3=point.call(i+1,1,false);var d:Vector3=point.call(i,1,false)
  var outward=Vector3((a.x+b.x)*.5,(a.y+b.y)*.5-h*.5,0).normalized();A.quad(v,uv,a,b,cc,d,outward,Vector2(a.x,a.y),Vector2(b.x,b.y),Vector2(cc.x,cc.y),Vector2(d.x,d.y))
 return G._mesh(v,uv,true)
static func shield_half_width(id:String,y:float,w:float,h:float)->float:
 var boundary=outline(id);var normalized_y=y/h-.5;var hits=[]
 for i in boundary.size():
  var a:Vector2=boundary[i];var b:Vector2=boundary[(i+1)%boundary.size()]
  if absf(a.y-b.y)<.000001:continue
  if normalized_y>=minf(a.y,b.y) and normalized_y<=maxf(a.y,b.y):hits.append(lerpf(a.x,b.x,(normalized_y-a.y)/(b.y-a.y))*w)
 if hits.size()<2:return 0.0
 return minf(absf(float(hits.min())),absf(float(hits.max())))
static func _shield(r:Node3D,c:Dictionary,id:String)->void:
 var w=p(c,"width",.65);var h=p(c,"height",.75);var th=p(c,"thickness",.012);var curve=p(c,"curvature",.06);var gy=clampf(p(c,"grip_position",.50),.30,.70)*h
 var variation=(float(int(c.get("seed",731))%17)/16-.5)*.07
 if id in ["kite","heater"]:w*=1+variation
 part(r,c,panel_mesh(c,id,w,h,th,curve),"CurvedShieldPanel","body","hardwood",w*h*th*(.65 if id in ["kite","heater"] else .8))
 for side in [-1.0,1.0]:
  var x=side*w*.20;var path=[];var low=h*.22;var high=h*.78;var margin=w*.055*.5+.008
  while low<high and shield_half_width(id,low,w,h)<absf(x)+margin:low+=h*.005
  while high>low and shield_half_width(id,high,w,h)<absf(x)+margin:high-=h*.005
  for j in range(17):
   var yy=lerpf(low,high,float(j)/16);path.append(Vector3(x,yy,surface_z(x,yy,w,h,curve,id)-th*.5-.004))
  part(r,c,A.band(path,w*.055,.008),"RearBacking"+str(side),"backing","hardwood",w*.055*h*.56*.008)
 var z=surface_z(0,gy,w,h,curve,id)-th*.5;var span=minf(w*.36,.19);var arch=[]
 for i in range(25):
  var t=float(i)/24;var x=lerpf(-span*.5,span*.5,t);arch.append(Vector3(x,gy,surface_z(x,gy,w,h,curve,id)-th*.5-.006-.055*sin(t*PI)))
 part(r,c,G.tube(arch,.012,12),"RearHandGrip","grip","leather",span*.0004)
 for x in [-span*.5,span*.5]:
  var mount=part(r,c,G.rounded_box(Vector3(.036,.052,.012),.004),"GripMount"+str(r.get_child_count()),"backing","steel");mount.position=Vector3(x,gy,surface_z(x,gy,w,h,curve,id)-th*.5-.003)
 var strap_names=[]
 for offset in [-.12,.12]:
  var yy=clampf(gy+offset,h*.22,h*.78);var path=[]
  while yy<h*.70 and shield_half_width(id,yy-.024,w,h)<.060:yy+=h*.005
  var strap_half=minf(w*.27,maxf(.025,minf(shield_half_width(id,yy-.024,w,h),shield_half_width(id,yy+.024,w,h))-.034))
  for i in range(33):
   var t=float(i)/32;var x=lerpf(-strap_half,strap_half,t);path.append(Vector3(x,yy,surface_z(x,yy,w,h,curve,id)-th*.5-.004-.07*sin(t*PI)))
  var name="RearArmStrap"+str(strap_names.size());strap_names.append(name)
  part(r,c,G.tube(path,.004,8) if M.material_family(mat(c,"straps","leather"))=="cordage" else A.band(path,.026,.0025),name,"straps","leather")
  for xx in [-strap_half,strap_half]:
   var anchor=part(r,c,G.rounded_box(Vector3(.042,.043,.012),.003),"StrapAnchor"+str(r.get_child_count()),"backing","steel");anchor.position=Vector3(xx,yy,surface_z(xx,yy,w,h,curve,id)-th*.5-.003)
 if enabled(c,"rim",true):
  var edge=[]
  for q in outline(id):edge.append(Vector3(q.x*w,q.y*h+h*.5,surface_z(q.x*w,q.y*h+h*.5,w,h,curve,id)))
  edge.append(edge[0]);var metalrim=M.material_family(mat(c,"rim","leather"))=="metals"
  part(r,c,perimeter_binding(edge,h,th+.004,.009 if metalrim else .014),"BoundPerimeter","rim","leather")
  if metalrim:
   for side in [-1,1]:
    var lip=[]
    for q in edge:lip.append(q+Vector3(0,0,side*(th*.5+.0015)))
    part(r,c,G.tube(lip,.0018,6),"ForgedRimLip"+str(side),"rim","steel")
  else:
   for j in range(0,edge.size()-1,3):
    var stitch=[edge[j]+Vector3(0,0,-th*.5-.002),edge[j]+Vector3(0,0,th*.5+.002)]
    part(r,c,G.tube(stitch,.00065,5),"RimBindingStitch"+str(j),"straps","leather")
 if enabled(c,"boss",id in ["buckler","round"]):
  var radius=p(c,"boss_radius",minf(w,h)*.16);var rings=[]
  for j in range(13):
   var t=float(j)/12;var rad=maxf(.001,radius*sqrt(maxf(0,1-t*t)));rings.append(Vector3(t*radius*.58,rad,rad))
  var boss=part(r,c,metric(G.loft(rings,32),TAU*radius,radius*.58),"RaisedBoss","boss","steel",PI*radius*radius*.002)
  boss.rotation.x=PI*.5;boss.position=Vector3(0,h*.5,curve+th*.5)
 if enabled(c,"padding",false):
  var pad=part(r,c,G.rounded_box(Vector3(w*.38,h*.30,.018),.008),"ArmPadding","padding","wool_felt",w*.38*h*.30*.018);pad.position=Vector3(0,gy,z-.012)
 if enabled(c,"reinforcement",false):
  var path=[]
  for i in range(25):
   var x=lerpf(-w*.35,w*.35,float(i)/24);path.append(Vector3(x,h*.68,surface_z(x,h*.68,w,h,curve,id)-th*.5-.006))
  part(r,c,A.band(path,.045,.012),"RearCrossBrace","reinforcement","steel",w*.7*.045*.012)
 r.set_meta("assemblies",{"body":["CurvedShieldPanel"],"grip":["RearHandGrip"],"straps":strap_names})
 r.set_meta("coverage_m2",w*h*(.65 if id in ["kite","heater"] else .8));r.set_meta("sockets",[{"id":"carry_sling","position":[0,gy,z-.03],"compatible":[]}])
