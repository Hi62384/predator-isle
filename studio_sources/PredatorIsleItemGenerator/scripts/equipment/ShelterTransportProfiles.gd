extends RefCounted
## Exterior visual shelters/textiles/watercraft. No physical safety certification.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/MaterialToolConstruction.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
static var _detail_templates:Dictionary={}
static func supports(id:String)->bool:return id in ["shelter_profile_backend","bedroll_profile_backend","watercraft_profile_backend"]
static func p(c:Dictionary,k:String,d:float)->float:return float(c.get("parameters",{}).get(k,d))
static func enabled(c:Dictionary,k:String,d:bool=false)->bool:return bool(c.get("optional_components",{}).get(k,d))
static func part(r:Node3D,c:Dictionary,mesh:Mesh,label:String,key:String,fallback:String,volume:float=0)->MeshInstance3D:
 var mid=M.canonical_id(str(c.get("materials",{}).get(key,fallback)))
 if not mesh.get_meta("metric_uv",false):mesh=metric_mesh(mesh)
 var node=G.mesh_node(r,mesh,label,M.make(mid,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1))),mid,volume)
 node.set_meta("component_id",key);node.set_meta("uv_units","metres")
 if mid=="fur":detail_surface(node,c,mid,"curly_teddy_natural",.30)
 return node
static func detail_surface(node:MeshInstance3D,c:Dictionary,mid:String,prefix:String,tile:float)->void:
 var cache_key=mid+prefix+str(c.get("condition",1))+str(c.get("quality",1))+str(posmod(int(c.get("seed",731)),5))
 var owner=node.get_parent();var instances:Dictionary=owner.get_meta("_shelter_surface_refs",{})
 if instances.has(cache_key):node.material_override=instances[cache_key];return
 if _detail_templates.has(cache_key):
  instances[cache_key]=_detail_templates[cache_key].duplicate();owner.set_meta("_shelter_surface_refs",instances);node.material_override=instances[cache_key];return
 var base=M.make(mid,1.0,int(c.get("seed",731)),1.0).duplicate()
 base.albedo_texture=M._texture("shelter_detail/"+prefix+"_albedo.png");base.normal_texture=M._texture("shelter_detail/"+prefix+"_normal.png");base.roughness_texture=M._texture("shelter_detail/"+prefix+"_roughness.png")
 if mid=="fur":
  base.albedo_texture=M._texture("photographic/curly_teddy_natural_diff_1k.png");base.normal_texture=M._texture("photographic/curly_teddy_natural_nor_gl_1k.png");base.roughness_texture=M._texture("photographic/curly_teddy_natural_rough_1k.png")
 base.albedo_color=Color(.48,.43,.36,1) if mid=="fur" else Color.WHITE;base.normal_enabled=true;base.normal_scale=1.5 if mid=="fur" else .15;base.uv1_scale=Vector3.ONE;base.set_meta("physical_tile_m",tile)
 if base.has_meta("physical_tile_m_uv"):base.remove_meta("physical_tile_m_uv")
 base=M.age_authored(base,mid,float(c.get("condition",1)),float(c.get("quality",1)),int(c.get("seed",731)));base.set_meta("custom_surface",true);base.set_meta("surface_source","Poly Haven Curly Teddy Natural CC0 photographic manufactured fleece pile; game fur-surface approximation, not an animal-pelt scan" if mid=="fur" else "Original procedural "+prefix)
 if _detail_templates.size()>=16:_detail_templates.erase(_detail_templates.keys()[0])
 _detail_templates[cache_key]=base;instances[cache_key]=base.duplicate();owner.set_meta("_shelter_surface_refs",instances);node.material_override=instances[cache_key]
static func metric_mesh(mesh:Mesh)->ArrayMesh:
 var output=ArrayMesh.new()
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var uv=PackedVector2Array()
  for i in vertices.size():
   var v=vertices[i];var n=normals[i].abs()
   uv.append(Vector2(v.z,v.y) if n.x>n.y and n.x>n.z else Vector2(v.x,v.z) if n.y>n.z else Vector2(v.x,v.y))
  a[Mesh.ARRAY_TEX_UV]=uv;var one=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(output)
 output.set_meta("metric_uv",true);return output
static func endgrain_uv(mesh:Mesh,center:Vector3,radius:float)->ArrayMesh:
 # Isolated cut-disc UV repair: preserve vertices, normals, indices and winding.
 var output=ArrayMesh.new()
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var vertices:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV];var indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
  for j in range(0,indices.size(),3):
   var i0=indices[j];var i1=indices[j+1];var i2=indices[j+2]
   if absf(vertices[i0].z-vertices[i1].z)>.00001 or absf(vertices[i0].z-vertices[i2].z)>.00001:continue
   for i in [i0,i1,i2]:uv[i]=Vector2(.5+(vertices[i].x-center.x)/(2*radius),.5+(vertices[i].y-center.y)/(2*radius))
  a[Mesh.ARRAY_TEX_UV]=uv;var one=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();var tangent_mesh=st.commit();a[Mesh.ARRAY_TANGENT]=tangent_mesh.surface_get_arrays(0)[Mesh.ARRAY_TANGENT];output.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
 output.set_meta("metric_uv",true);return output
static func scale_uv(mesh:Mesh,scale_uv_value:Vector2)->ArrayMesh:
 var output=ArrayMesh.new()
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var uv:PackedVector2Array=a[Mesh.ARRAY_TEX_UV]
  for i in uv.size():uv[i]*=scale_uv_value
  a[Mesh.ARRAY_TEX_UV]=uv;var one=ArrayMesh.new();one.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a);var st=SurfaceTool.new();st.create_from(one,0);st.generate_tangents();st.commit(output)
 output.set_meta("metric_uv",true);return output
static func contact(r:Node3D,id:String,point:Vector3,target:String,gap:float=.003)->void:
 var contacts=r.get_meta("intended_contacts",[]);contacts.append({"id":id,"point":[point.x,point.y,point.z],"target_path":target,"max_gap_m":gap});r.set_meta("intended_contacts",contacts)
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 if not supports(str(bp.get("id",""))):return null
 var families={"shelter_profile_backend":["lean_to","tarp","a_frame","ridge","dome","field_tent"],"bedroll_profile_backend":["sleeping_mat","fur_bedroll","padded_bedroll","sleeping_bag"],"watercraft_profile_backend":["log_raft","bamboo_raft","platform_raft","outrigger","primitive_boat"]}
 if str(c.get("profile_id","")) not in families[str(bp.id)]:return null
 var r=Node3D.new();r.name=str(c.profile_id).to_pascal_case();r.set_meta("complete",true)
 match str(bp.id):
  "shelter_profile_backend":shelter(r,c)
  "bedroll_profile_backend":bedroll(r,c)
  "watercraft_profile_backend":watercraft(r,c)
 return r
# A stitched closed textile layer: both faces and the actual thin perimeter, not double-sided shading.
static func sheet(points:Array,thickness:float,soft_edges:bool=false)->ArrayMesh:
 var v=[];var uv=[];var ny=points.size()-1;var nx=points[0].size()-1
 var upper=[];var lower=[];var tex=[]
 for j in range(ny+1):
  var row=[];var horizontal=0.0
  for i in range(nx+1):
   if i>0:horizontal+=points[j][i].distance_to(points[j][i-1])
   var vertical=0.0
   for k in range(1,j+1):vertical+=points[k][i].distance_to(points[k-1][i])
   row.append(Vector2(horizontal,vertical))
  tex.append(row)
 for j in range(ny+1):
  var up=[];var lo=[]
  for i in range(nx+1):
   var dx:Vector3=points[j][mini(nx,i+1)]-points[j][maxi(0,i-1)]
   var dz:Vector3=points[mini(ny,j+1)][i]-points[maxi(0,j-1)][i]
   var normal=dz.cross(dx).normalized();if normal.length_squared()<.1:normal=Vector3.UP
   var compression=cloth_compression(float(i)/nx,float(j)/ny) if soft_edges else 1.0
   up.append(points[j][i]+normal*thickness*.5*compression);lo.append(points[j][i]-normal*thickness*.5*compression)
  upper.append(up);lower.append(lo)
 for j in range(ny):
  for i in range(nx):
   var a:Vector3=upper[j][i];var b:Vector3=upper[j][i+1];var cc:Vector3=upper[j+1][i+1];var d:Vector3=upper[j+1][i]
   G._quad(v,uv,a,b,cc,d,tex[j][i],tex[j][i+1],tex[j+1][i+1],tex[j+1][i])
   a=lower[j][i];b=lower[j+1][i];cc=lower[j+1][i+1];d=lower[j][i+1]
   G._quad(v,uv,a,b,cc,d,tex[j][i],tex[j+1][i],tex[j+1][i+1],tex[j][i+1])
 var boundary=[]
 for i in range(nx+1):boundary.append(Vector2i(i,0))
 for j in range(1,ny+1):boundary.append(Vector2i(nx,j))
 for i in range(nx-1,-1,-1):boundary.append(Vector2i(i,ny))
 for j in range(ny-1,0,-1):boundary.append(Vector2i(0,j))
 for k in boundary.size():
  var a:Vector2i=boundary[k];var b:Vector2i=boundary[(k+1)%boundary.size()]
  G._quad(v,uv,upper[a.y][a.x],lower[a.y][a.x],lower[b.y][b.x],upper[b.y][b.x],Vector2.ZERO,Vector2(0,thickness),Vector2(.1,thickness),Vector2(.1,0))
 var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES)
 for i in v.size():
  st.set_smooth_group((int(i/6)%2)+1 if i<nx*ny*12 else -1);st.set_uv(uv[i]);st.add_vertex(v[i])
 st.generate_normals();st.generate_tangents();st.index();var output=st.commit();output.set_meta("metric_uv",true);return output
static func cloth_compression(u:float,t:float)->float:
 return .16+.84*pow(maxf(0,sin(u*PI)*sin(t*PI)),.22)
static func offset_grid(points:Array,distance:float,soft_edges:bool=false)->Array:
 var output=[];var rows=points.size()-1;var cols=points[0].size()-1
 for j in range(rows+1):
  var row=[]
  for i in range(cols+1):
   var dx:Vector3=points[j][mini(cols,i+1)]-points[j][maxi(0,i-1)];var dz:Vector3=points[mini(rows,j+1)][i]-points[maxi(0,j-1)][i]
   row.append(points[j][i]+dz.cross(dx).normalized()*distance*(cloth_compression(float(i)/cols,float(j)/rows) if soft_edges else 1.0))
  output.append(row)
 return output
static func roof(c:Dictionary,u:float,v:float)->Vector3:
 var id=str(c.profile_id);var w=p(c,"width",1.8);var l=p(c,"length",2.3);var h=p(c,"height",1.35);var x=(u-.5)*w;var z=(v-.5)*l;var y=h
 var slope=p(c,"roof_slope",1.0);var wave=sin(u*PI)*sin(v*PI);var phase=float(int(c.get("seed",731))%43)/43
 if id=="lean_to":y=h*(.25+.75*u)
 elif id=="tarp":y=h*(.78+.22*(1-absf(u*2-1)))
 elif id in ["a_frame","ridge","field_tent"]:y=h*((.27 if id!="a_frame" else .035)+(1-(.27 if id!="a_frame" else .035))*(1-absf(u*2-1)*slope))
 else:
  y=.08+h*pow(maxf(0,1-pow(u*2-1,2)),.65)*pow(maxf(0,1-pow(v*2-1,2)),.45)
  y+=h*.48*exp(-pow((u-.5)*6,4))*pow(1-v,18)
 y-=h*(.025+phase*.018)*wave
 var cloth_strength:float=lerpf(.45,1.0,1.0-float(c.get("quality",.8)))
 y+=minf(h*.025,.028)*cloth_strength*(.55*sin(u*PI*9+v*4.0+phase)+.32*sin(v*PI*7-u*5.0+phase))*wave
 return Vector3(x,maxf(.035,y),z)
static func shelter(r:Node3D,c:Dictionary)->void:
 var id=str(c.profile_id);var w=p(c,"width",1.8);var l=p(c,"length",2.3);var h=p(c,"height",1.35);var n=[14,20,28][clampi(int(c.get("lod",0)),0,2)];var rows=[]
 for j in range(n+1):
  var row=[]
  for i in range(n+1):row.append(roof(c,float(i)/n,float(j)/n))
  rows.append(row)
 part(r,c,sheet(rows,.0025),"TailoredWeatherCover","cover","canvas",w*l*.003)
 var support_names=[]
 if id=="dome":
  for reverse in [false,true]:
   var path=[]
   for j in range(33):
    var t=float(j)/32;path.append(roof(c,t,1-t if reverse else t)-Vector3(0,.012,0))
   var name="CrossingFlexiblePole"+str(reverse);support_names.append(name);part(r,c,G.tube(path,.013,10),name,"supports","fiberglass_composite")
 else:
  var count=3 if enabled(c,"extra_supports") else 2
  for j in range(count):
   var v=float(j)/maxf(1,count-1)
   for u in ([0.0,1.0] if id in ["lean_to","tarp"] else [.5]):
    var end=roof(c,u,v);var name="SeatedSupport"+str(support_names.size());support_names.append(name)
    support(r,c,Vector3(end.x,-.015,end.z),end+Vector3(0,.012,0),name)
    contact(r,"pole_to_cover_"+name,end,"TailoredWeatherCover")
  var ridge=[]
  for j in range(25):ridge.append(roof(c,.5,float(j)/24)-Vector3(0,.012,0))
  var name="RidgeSupport";support_names.append(name);part(r,c,G.tube(ridge,.017,12),name,"supports","hardwood")
 # Visible stitched edge lies on the cover, never floating beyond its extent.
 for side in [0,1]:
  var edge=[]
  for j in range(33):edge.append(roof(c,float(side),float(j)/32))
  part(r,c,G.tube(edge,.003,6),"BoundCoverEdge"+str(side),"cover","canvas")
 if id in ["a_frame","ridge","field_tent"]:
  var entrance_count=int(p(c,"entrance_count",1));var coverage=p(c,"wall_coverage",1.0)
  r.set_meta("entrance_state",{"open_ends":["negative_z","positive_z"] if entrance_count==2 else ["negative_z"],"clear_width_m":w*.32,"vertical_open_section_m":h*.60,"note":"Static deployed low shelter; rear end closed when one entrance is selected. Upper opening tapers toward ridge."})
  for end in [-1,1]:
   var open_door=end==-1 or entrance_count==2
   for side in [-1,1]:
    var edge_height=roof(c,0,0).y;var foot=-.005+(1-coverage)*h*.35;var gap=w*.16 if open_door else .004
    var poly=PackedVector2Array([Vector2(side*gap,foot),Vector2(side*w*.5,foot),Vector2(side*w*.5,edge_height),Vector2(0,h-.008),Vector2(side*gap,h*.60 if open_door else foot)])
    var panel=part(r,c,G.profile(poly,.0025,0),"EntrancePanel"+str(end)+"_"+str(side),"cover","canvas");panel.position.z=end*l*.5
    var hem=[]
    for point in poly:hem.append(Vector3(point.x,point.y,end*l*.5-.002*end))
    if hem[-1].distance_to(hem[0])>.00001:hem.append(hem[0])
    for segment in range(hem.size()-1):
     if hem[segment].distance_to(hem[segment+1])>.00001:part(r,c,G.tube([hem[segment],hem[segment+1]],.002,6),"BoundEntranceHem"+str(end)+"_"+str(side)+"_"+str(segment),"cover","canvas")
  if id in ["a_frame","ridge","field_tent"]:
   for side in [-1,1]:
    var wall=[]
    for j in range(17):
     var row=[];var t=float(j)/16
     for i in range(9):
      var u=float(i)/8;var roof_point=roof(c,float(0 if side<0 else 1),t)
      row.append(Vector3(side*w*.5+side*.012*sin(u*PI)*sin(t*PI*5),lerpf(-.005,roof_point.y,u),roof_point.z))
     wall.append(row)
    part(r,c,sheet(wall,.0025),"AttachedSideWall"+str(side),"cover","canvas")
 if id=="dome":
  for edge in range(3):
   var skirt=[]
   for j in range(17):
    var t=float(j)/16;var at=roof(c,float(edge) if edge<2 else t,t if edge<2 else 1.0)
    skirt.append([Vector3(at.x,-.005,at.z),at])
   part(r,c,sheet(skirt,.0025),"SeatedDomeSkirt"+str(edge),"cover","canvas")
 var line_names=[];var anchor_names=[]
 for u in [0.0,1.0]:
  for v in [0.0,1.0]:
   var start=roof(c,u,v);var stone_anchor=M.material_family(str(c.materials.get("anchors","hardwood")))=="stone";var end=Vector3(start.x*1.30,.075 if stone_anchor else .035,start.z*1.22);var path=[]
   for j in range(17):
    var t=float(j)/16;path.append(start.lerp(end,t)-Vector3(0,.035*sin(t*PI),0))
   var name="TensionGuyLine"+str(line_names.size());line_names.append(name);part(r,c,G.tube(path,.0035,6),name,"guy_lines","braided_natural_rope")
   name="GroundAnchor"+str(anchor_names.size());anchor_names.append(name)
   if M.material_family(str(c.materials.get("anchors","hardwood")))=="stone":
    var stone=part(r,c,G.rounded_box(Vector3(.16,.075,.14),.028),name,"anchors","granite");stone.position=Vector3(end.x,.038,end.z)
   else:support(r,c,end-Vector3(.02,.0525,.012),end+Vector3(.02,.0525,-.012),name,"anchors",.012)
   contact(r,"line_to_cover_"+name,start,"TailoredWeatherCover");contact(r,"line_to_anchor_"+name,end,name,.004)
   var loop=[]
   for j in range(17):
    var a=TAU*j/16;loop.append(start+Vector3(cos(a)*.018,.004,sin(a)*.018))
   part(r,c,G.tube(loop,.002,6) if M.material_family(str(c.materials.get("connectors","canvas"))) in ["metals","cordage"] else A.band(loop,.01,.0015),"CornerConnector"+str(r.get_child_count()),"connectors","canvas")
 if enabled(c,"floor",id not in ["lean_to","tarp"]):
  var floor_rows=[]
  for j in range(9):
   var row=[]
   for i in range(9):row.append(Vector3((float(i)/8-.5)*w*.91,.012,(float(j)/8-.5)*l*.94))
   floor_rows.append(row)
  part(r,c,sheet(floor_rows,.004),"FittedGroundsheet","floor","waterproof_fabric",w*l*.004)
 if enabled(c,"inner_lining"):
  var lining=[]
  for j in range(n+1):
   var row=[]
   for i in range(n+1):row.append(roof(c,.03+float(i)/n*.94,.03+float(j)/n*.94)-Vector3(0,.018,0))
   lining.append(row)
  part(r,c,sheet(lining,.0015),"InnerTextileLining","inner_lining","cloth",w*l*.0015)
 r.set_meta("assemblies",{"cover":["TailoredWeatherCover"],"supports":support_names,"lines":line_names,"anchors":anchor_names})
 r.set_meta("deployment_note","Deployed shelter preview; ground anchors are visual sockets, not terrain deformation or structural certification.")
 r.set_meta("sockets",[{"id":"ridge_lantern","position":[0,h-.12,0],"compatible":[]}])
static func support(r:Node3D,c:Dictionary,a:Vector3,b:Vector3,name:String,key:String="supports",radius:float=.018)->void:
 var mid=str(c.get("materials",{}).get(key,"hardwood"));part(r,c,G.tube([a,b],radius,12),name,key,"hardwood")
 if mid=="bamboo":
  var count=maxi(2,int(a.distance_to(b)/.28))
  for j in range(1,count):
   var at=a.lerp(b,float(j)/count);var tangent=(b-a).normalized();part(r,c,G.tube([at-tangent*.004,at+tangent*.004],radius*1.11,12),name+"CulmNode"+str(j),key,"bamboo")
static func bedroll(r:Node3D,c:Dictionary)->void:
 var id=str(c.profile_id);var w=p(c,"width",.72);var l=p(c,"length",1.95);var thick=p(c,"thickness",.035);var packed=p(c,"packed_size",.25);var points=[];var rows=[20,32,44][clampi(int(c.get("lod",0)),0,2)];var cols=[8,12,16][clampi(int(c.get("lod",0)),0,2)]
 var bend_start=1.0-packed;var turns=minf(1.3,packed*l/(TAU*(.075+thick*.6)))
 if packed>.01:rows=maxi(rows,ceili(turns*[12,20,28][clampi(int(c.get("lod",0)),0,2)]/packed))
 for j in range(rows+1):
  var t=float(j)/rows;var z=(t-.5)*l;var y=.018+thick*.5
  if packed>.01 and t>bend_start and id!="sleeping_bag":
   var q=(t-bend_start)/maxf(.001,packed);var angle=q*TAU*turns;var start_radius=.075+(thick+.009)*turns;var radius=lerpf(start_radius,.075,q)
   z=(bend_start-.5)*l+radius*sin(angle);y+=start_radius-radius*cos(angle)
  var row=[]
  for i in range(cols+1):
   var u=float(i)/cols;var quilt=(.008 if id in ["padded_bedroll","sleeping_bag"] else .003)*pow(maxf(0,sin(u*PI)),.6)*pow(sin(t*PI*8),2)
   var outline=(.72+.28*sin(t*PI)) if id=="sleeping_bag" else .88+.12*pow(maxf(0,sin(t*PI)),.25)
   var crease=-thick*.5*(1-cloth_compression(u,t))
   var roll_warp=.006*sin(u*PI*2+float(int(c.get("seed",731))%7))*maxf(0,(t-bend_start)/maxf(.01,packed))
   var soft_end=signf(.5-t)*l*.045*pow(absf(u*2-1),4)*pow(absf(t*2-1),4) if id=="sleeping_bag" else 0.0
   var slack=.003*sin(t*PI*13+u*4)*pow(absf(u*2-1),3)*sin(t*PI) if id=="sleeping_bag" else 0.0
   row.append(Vector3((u-.5)*w*outline*(1-.025*sin(t*PI)*sin(float(int(c.get("seed",731))%19)+t*PI*2)),y+quilt+crease+roll_warp+slack,z+roll_warp*.7+soft_end))
  points.append(row)
 var top_points=offset_grid(points,thick*.5,true)
 part(r,c,sheet(top_points,.003,true),"ContinuousSleepingSurface","surface","wool_felt",w*l*.003)
 var insulation=part(r,c,sheet(points,maxf(.006,thick-.004),true),"FittedInsulationCore","insulation","foam",w*l*maxf(.006,thick-.004)*.65)
 if id=="sleeping_bag":insulation.scale=Vector3(.97,.92,.97)
 if str(c.materials.get("surface",""))=="fur":
  var rng=RandomNumberGenerator.new();rng.seed=int(c.get("seed",731))+93
  for side in [-1,1]:
   for j in range(72):
    var row_index=clampi(int((.03+float(j)/72*.93)*rows),1,rows-1);var point:Vector3=top_points[row_index][0 if side<0 else cols]
    var path=[point,point+Vector3(side*.002,.002,0),point+Vector3(side*rng.randf_range(.003,.007),rng.randf_range(.001,.004),.001)]
    part(r,c,G.tube(path,.00065,4),"PeltFringe"+str(side)+"_"+str(j),"surface","fur")
 for side in [-1,1]:
  var at=Vector3(side*w*.32,.022+thick,-l*.44);var strap=[]
  for j in range(25):
   var t=float(j)/24;strap.append(at+Vector3(.018*sin(t*TAU),-.016*sin(t*PI),-.11*t))
  part(r,c,G.tube(strap,.003,6) if M.material_family(str(c.materials.get("storage_straps","leather")))=="cordage" else A.band(strap,.018,.002),"AttachedStorageStrap"+str(side),"storage_straps","leather")
 if id=="sleeping_bag":
  var wrapper=offset_grid(points,-.004,true)
  for row in wrapper:
   for i in row.size():
    row[i].x*=1.015;row[i].z*=1.012
  part(r,c,sheet(wrapper,thick+.004,true),"EnclosedSleepingBagEdges","outer_cover","waterproof_fabric")
  var cover=[]
  for j in range(25):
   var t=float(j)/24;var row=[]
   for i in range(17):
    var u=float(i)/16;var width=w*(.72+.28*sin((.27+t*.68)*PI));var rise=pow(maxf(0,sin(u*PI)),.7)*(.040+thick*.7+.008*pow(sin(t*PI*7),2))
    var foot_round=-l*.040*pow(absf(u*2-1),4)*pow(t,6)
    var edge_slack=.003*sin(t*PI*11+u*5)*pow(absf(u*2-1),3)*sin(t*PI)
    row.append(Vector3((u-.5)*width,.021+thick*.16+rise+edge_slack,(-.23+t*.68)*l+foot_round))
   cover.append(row)
  part(r,c,sheet(cover,.008),"FittedSleepingBagCover","outer_cover","waterproof_fabric",w*l*.003)
  for row_index in [4,8,12,16,20]:
   var seam=[]
   for point in cover[row_index]:seam.append(point+Vector3(0,.0045,0))
   part(r,c,G.tube(seam,.001,5),"QuiltedCoverSeam"+str(row_index),"outer_cover","waterproof_fabric")
  var toe=[]
  for j in range(5):
   var row=[]
   for point in cover[-1]:row.append(Vector3(point.x,lerpf(.012,point.y,float(j)/4),point.z))
   toe.append(row)
  part(r,c,sheet(toe,.003),"ClosedFootPocket","outer_cover","waterproof_fabric")
 else:
  var under=[]
  for j in points.size():
   var newrow=[]
   for i in points[j].size():
    var dx:Vector3=points[j][mini(cols,i+1)]-points[j][maxi(0,i-1)];var dz:Vector3=points[mini(rows,j+1)][i]-points[maxi(0,j-1)][i]
    newrow.append(points[j][i]-dz.cross(dx).normalized()*(thick*.5+.002))
   under.append(newrow)
  under=offset_grid(points,-thick*.5-.002,true)
  part(r,c,sheet(under,.003,true),"OuterBackingLayer","outer_cover","canvas",w*l*.003)
 if id=="padded_bedroll":
  for j in range(1,10+int(c.get("seed",731))%4):
   var t=float(j)/(10+int(c.get("seed",731))%4);if t>bend_start and id!="sleeping_bag":continue
   var row_index=mini(rows,int(t*rows));var path=[]
   for point in top_points[row_index]:path.append(point+Vector3(0,.0015,0))
   part(r,c,G.tube(path,.0012,5),"QuiltSeam"+str(j),"surface","cloth")
 if enabled(c,"groundsheet"):
  var floor_rows=[]
  var floor_steps=16 if id=="sleeping_bag" else 2
  for j in range(floor_steps+1):
   var row=[];var t=float(j)/floor_steps
   for i in range(floor_steps+1):
    var u=float(i)/floor_steps;var contour=(.72+.28*sin(t*PI)) if id=="sleeping_bag" else 1.0
    var rounded_end=signf(.5-t)*l*.045*pow(absf(u*2-1),4)*pow(absf(t*2-1),4) if id=="sleeping_bag" else 0.0
    row.append(Vector3((u-.5)*w*(1.045 if id=="sleeping_bag" else 1.12)*contour,.004+.0015*sin(u*PI)*sin(t*PI*3),(t-.5)*l*1.025+rounded_end))
   floor_rows.append(row)
  part(r,c,sheet(floor_rows,.002),"Groundsheet","groundsheet","waterproof_fabric",w*l*.002)
 if enabled(c,"pillow"):
  var pillow=part(r,c,G.rounded_box(Vector3(w*.65,.07,.25),.03),"FilledPillow","pillow","cloth",w*.65*.25*.01);pillow.position=Vector3(0,thick+.045,-l*.35)
 if enabled(c,"hood") and id=="sleeping_bag":
  # Sewn horseshoe hood: outer edge joins lower envelope, raised inner edge frames a real opening.
  var hood=[];var rim=[]
  for j in range(25):
   var angle=PI*float(j)/24;var row=[]
   for i in range(7):
    var t=float(i)/6;var radius_x=lerpf(w*.41,w*.24,t);var radius_z=lerpf(l*.27,l*.155,t)
    var height=lerpf(.021+thick*.16,.075+thick,t)+.025*sin(t*PI)*sin(angle)
    row.append(Vector3(cos(angle)*radius_x,height,-l*.23-sin(angle)*radius_z))
   hood.append(row);rim.append(row[-1]+Vector3(0,.004,0))
  part(r,c,sheet(hood,.009),"ShapedHeadHood","hood","waterproof_fabric")
  part(r,c,G.tube(rim,.008,8),"PaddedHoodOpening","hood","waterproof_fabric")
 r.set_meta("assemblies",{"surface":["ContinuousSleepingSurface"],"insulation":["FittedInsulationCore"],"cover":["FittedSleepingBagCover" if id=="sleeping_bag" else "OuterBackingLayer"]})
 r.set_meta("packed_state","partially_rolled" if packed>.01 and id!="sleeping_bag" else "deployed")
 r.set_meta("sockets",[{"id":"carry_bag","position":[0,.15,l*.30],"compatible":[]}])
static func watercraft(r:Node3D,c:Dictionary)->void:
 var id=str(c.profile_id);var w=p(c,"width",1.5);var l=p(c,"length",2.8);var count=clampi(int(p(c,"float_count",7)),4,12);var names=[];var beam_names=[]
 if id=="primitive_boat":
  r.set_meta("construction_style","dugout_carved_timber_hull")
  var hc=c.duplicate(true);hc.materials={"body":str(c.materials.get("floats","hardwood")),"fittings":str(c.materials.get("cross_members","hardwood"))};hc.parameters={"width":w,"length":l}
  H._transport(r,hc,"canoe")
  for node in r.find_children("*","MeshInstance3D",true,false):
   node.mesh=metric_mesh(node.mesh)
   var component="floats" if str(node.name)=="HullShell" else "cross_members"
   node.set_meta("component_id",component);node.set_meta("uv_units","metres")
   node.material_override=M.make(str(c.materials.get(component,"hardwood")),float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1)))
  if not enabled(c,"seats"):
   for child in r.get_children():
    if str(child.name).begins_with("Seat"):child.free()
  for end in [-1,1]:
   var cap=PackedVector2Array()
   for i in range(17):
    var a=-PI*.5+PI*float(i)/16;cap.append(Vector2(sin(a)*w*.0205,w*.42*(1-cos(a))+.035))
   var wall=part(r,c,G.profile(cap,.018,.001),"ClosedHullEnd"+str(end),"floats","hardwood");wall.position.z=end*(l*.5-.004)
  r.set_meta("assemblies",{"floats":["HullShell","ClosedHullEnd-1","ClosedHullEnd1"],"cross_members":["Gunwale0","Gunwale16"]});return
 var diameter=w/count*.96;var radius=diameter*.5;var bamboo=str(c.materials.get("floats",""))=="bamboo"
 var beam_y=radius+.012+(radius if bamboo else radius*(.90+.10*sin(.19*PI)))+.0325
 for i in range(count):
  var x=(float(i)/(count-1)-.5)*(w-diameter);var row=[];var seed_value=int(c.get("seed",731))+i*31
  var front_shift=(float(posmod(seed_value,13))/12-.5)*l*.065
  var back_shift=(float(posmod(seed_value*7,11))/10-.5)*l*.065
  var name="BuoyantLog"+str(i);names.append(name)
  if bamboo:
   part(r,c,scale_uv(G.pipe([Vector3(x,radius+.012,-l*.5+front_shift),Vector3(x,radius+.012,l*.5+back_shift)],radius,radius*.16,20),Vector2(TAU*radius,1)),name,"floats","bamboo",PI*radius*radius*l*.28)
   for j in range(1,8):
    var z=(float(j)/8-.5)*l
    part(r,c,scale_uv(G.pipe([Vector3(x,radius+.012,z-.004),Vector3(x,radius+.012,z+.004)],radius*1.035,radius*.20,20),Vector2(TAU*radius,1)),name+"Node"+str(j),"floats","bamboo")
  else:
   for j in range(17):
    var t=float(j)/16;var rr=radius*(.90+.10*sin(t*PI));var shift=lerpf(front_shift,back_shift,t)*pow(absf(t*2-1),5)
    row.append(Vector3((t-.5)*l+shift,rr,rr))
   var log=part(r,c,scale_uv(G.loft(row,20,0,.006,seed_value),Vector2(TAU*radius,l)),name,"floats","hardwood",PI*radius*radius*l)
   log.rotation.x=PI*.5;log.position=Vector3(x,radius+.012,0)
   for end in [-1,1]:
    var z=-l*.5+front_shift if end<0 else l*.5+back_shift
    var cut_mesh=endgrain_uv(G.tube([Vector3(x,radius+.012,z-.001),Vector3(x,radius+.012,z+.001)],radius*.90,20),Vector3(x,radius+.012,z),radius*.90)
    var cap=part(r,c,cut_mesh,"CutEnd"+str(i)+"_"+str(end),"floats","hardwood")
    cap.set_meta("surface_construction","cross_cut_endgrain");cap.set_meta("uv_units","normalized");detail_surface(cap,c,str(c.materials.get("floats","hardwood")),"endgrain_v2",1.0)
 for z in [-l*.31,l*.31]:
  var name="TransverseCrossmember"+str(beam_names.size());beam_names.append(name);var beam=part(r,c,G.rounded_box(Vector3(w+.08,.065,.095),.01),name,"cross_members","hardwood");beam.position=Vector3(0,beam_y,z)
  for i in range(count):
   var x=(float(i)/(count-1)-.5)*(w-diameter);var path=[]
   for j in range(65):
    var a=TAU*2*j/64;path.append(Vector3(x+.010*(float(j)/64-.5),beam_y-.020+sin(a)*.0565,z+cos(a)*.065))
   contact(r,"beam_to_float_"+str(r.get_child_count()),Vector3(x,beam_y-.0325,z),"BuoyantLog"+str(i),.003)
   part(r,c,A.band(path,.018,.002) if M.material_family(str(c.materials.get("connections","")))=="metals" else G.tube(path,.004,6),"CrossmemberLashing"+str(r.get_child_count()),"connections","braided_natural_rope")
 if id in ["platform_raft","outrigger"] or enabled(c,"cargo_platform"):
  var area=p(c,"deck_area",.72)
  for j in range(7):
   var length_variation=1.0+(float(posmod(int(c.get("seed",731))+j*17,9))/8-.5)*.035
   var name="DeckBoard"+str(j);var board=part(r,c,G.rounded_box(Vector3(w*area/7-.014,.025,l*.72*length_variation),.002),name,"deck","hardwood");board.position=Vector3((float(j)/6-.5)*(w*area-w*area/7),beam_y+.045,0)
   contact(r,"deck_to_crossbeam_"+str(j),Vector3(board.position.x,beam_y+.0325,-l*.31),"TransverseCrossmember0",.003)
 if id=="outrigger" or enabled(c,"outriggers"):
  for side in [-1,1]:
   var float_path=[Vector3(side*w*.83,radius*.7,-l*.36),Vector3(side*w*.83,radius*.7,l*.36)]
   part(r,c,G.tube(float_path,radius*.7,16),"OutriggerFloat"+str(side),"floats","hardwood")
   for z in [-l*.28,l*.28]:part(r,c,G.tube([Vector3(side*w*.36,diameter+.06,z),Vector3(side*w*.83,radius*1.25,z)],.025,12),"OutriggerArm"+str(r.get_child_count()),"cross_members","hardwood")
 if enabled(c,"seats"):
  var seat=part(r,c,G.rounded_box(Vector3(w*.75,.045,.24),.008),"BenchSeat","cross_members","hardwood");seat.position=Vector3(0,beam_y+.055,l*.31)
 if bamboo:
  var base=M.make("bamboo",1.0,int(c.get("seed",731)),1.0).duplicate();base.albedo_color=Color(.66,.70,.46,1)
  base=M.age_authored(base,"bamboo",float(c.get("condition",1)),float(c.get("quality",1)),int(c.get("seed",731)));base.set_meta("custom_surface",true)
  for node in r.find_children("*","MeshInstance3D",true,false):
   if str(node.get_meta("material_id",""))=="bamboo":node.material_override=base
 r.set_meta("assemblies",{"floats":names,"cross_members":beam_names});r.set_meta("displacement_litres_estimate",count*PI*radius*radius*l*1000)
 r.set_meta("stat_note","Geometric displacement estimate only; no certified buoyancy, load or stability simulation.")

