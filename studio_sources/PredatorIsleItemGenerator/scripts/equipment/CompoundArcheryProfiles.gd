extends RefCounted
## Original compound archery game-art assemblies. Fixed authored exterior modules only.
const Smooth=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/SelectiveNormals.gd")
const Accessories=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryAttachments.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryFamilyProfiles.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func p(c:Dictionary,k:String,d:float)->float:return B.p(c,k,d)
static func enabled(c:Dictionary,k:String,d:bool)->bool:return B.enabled(c,k,d)
static func supports(id:String)->bool:return id in ["compound_bow","compound_crossbow"]
static func module(root:Node3D,c:Dictionary,id:String,name:String,key:String,fallback:String)->Node3D:
 var scene=load("res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+id+".tscn") as PackedScene
 if scene==null:return null
 var node=scene.instantiate() as Node3D;node.name=name;root.add_child(node);var material_id=B.mid(c,key,fallback)
 for child in node.find_children("*","MeshInstance3D",true,false):
  child.material_override=M.make(material_id,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1)));child.set_meta("material_id",material_id);child.set_meta("component_id",key)
 if id.begins_with("cam_"):style_exterior_module(node,c,id)
 for child in node.find_children("*","MeshInstance3D",true,false):
  # All authored decorative exterior surfaces use the same metre-space
  # mapping as their generated neighbours, instead of arbitrary module UVs.
  child.mesh=B.metric_uv(child.mesh)
  child.set_meta("uv_units","metres");child.set_meta("uv_mapping","planar")
  if id.begins_with("cam_"):
   var rim:bool=child.name=="RoundedOuterRim"
   var hub:bool=child.name=="AxleHub"
   child.set_meta("surface_finish_settings",[{"zone":"satin_rim" if rim else "hub_finish" if hub else "dark_exterior_panel","albedo_scale":.88 if rim else .78 if hub else .65,"roughness_min":.45 if rim else .58,"roughness_scale":1.1 if rim else 1.25}])
 return node

# Static, nonfunctional exterior artwork only. The existing module, rim and attachment
# interfaces remain intact; no working groove, timing or mechanism is generated.
static func style_exterior_module(node:Node3D,c:Dictionary,id:String)->void:
 var radius:float=float(node.get_meta("fixed_visual_radius_m",.05))
 var profile:String=str(c.get("profile_id","compact"))
 for i in range(3):
  var web:=node.get_node_or_null("SweptMachinedWeb"+str(i)) as MeshInstance3D
  if not web:continue
  var outline:=PackedVector2Array()
  var phase:float=TAU*float(i)/3.0
  for side in [-1.0,1.0]:
   for j in range(21):
    var t:float=float(j if side<0 else 20-j)/20.0
    var r:float=lerpf(radius*.20,radius*.96,t)
    var width:float=lerpf(.52,.24,t)+.20*pow(sin(t*PI),1.6)
    var sweep:float=(.62 if id=="cam_hunting" else .36)*sin(t*PI*.5)
    var theta:float=phase+sweep+side*width
    outline.append(Vector2(cos(theta)*r,sin(theta)*r))
  web.mesh=Smooth.smooth_curves(G.profile(outline,radius*.14,radius*.035),43.0)
  web.set_meta("surface_finish_settings",[{"zone":"exterior_sculpted_panel","albedo_scale":.90,"roughness_min":.44,"roughness_scale":1.15}])
 node.set_meta("exterior_art_style",profile+"_sculpted_panel_v2")
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 var id:String=str(bp.get("id",""));var profile:String=str(c.get("profile_id",""))
 if not supports(id) or profile not in (["compact","hunting","long"] if id=="compound_bow" else ["compact","hunting","heavy"]):return null
 for file in ["cam_compact","cam_hunting","release_exterior"]:
  if not ResourceLoader.exists("res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+file+".tscn") or not load("res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+file+".tscn") is PackedScene:return null
 if not Accessories.modules_available(c):return null
 var root=Node3D.new();root.name="CompoundBow" if id=="compound_bow" else "CompoundCrossbow";root.set_meta("profile_id",profile);root.set_meta("external_game_prop_only",true);root.set_meta("complete",true);root.set_meta("animation_clips",false)
 if id=="compound_bow":bow(root,c,profile)
 else:crossbow(root,c,profile)
 exterior_finish(root,c)
 root.set_meta("exterior_art_revision",2)
 return root

# Visual contrast and realistic matte coatings for static in-game artwork.
# No functional geometry, mechanical dimensions or operating behavior changes.
static func exterior_finish(root:Node3D,c:Dictionary)->void:
 for node in root.find_children("*","MeshInstance3D",true,false):
  var mesh:MeshInstance3D=node
  var role:String=str(mesh.get_meta("component_id",""))
  if mesh.has_meta("surface_finish_settings"):continue
  var mid:String=M.canonical_id(str(mesh.get_meta("material_id","")))
  if role in ["riser","chassis","cam_guards"] and M.material_family(mid)=="metals":
   mesh.set_meta("surface_finish_settings",[{"zone":"matte_coated_exterior","albedo_scale":.65,"roughness_min":.55,"roughness_scale":1.08,"normal_scale_multiplier":.96}])
  elif role in ["riser","chassis","cam_guards"] and mid=="hard_polymer":
   mesh.set_meta("surface_finish_settings",[{"zone":"molded_matte_exterior","albedo_scale":.65,"roughness_min":.82,"normal_scale_multiplier":.8}])
  elif role=="limbs" and mid in ["carbon_fiber_composite","fiberglass_composite"]:
   mesh.set_meta("surface_finish_settings",[{"zone":"resin_composite_exterior","albedo_scale":.88,"roughness_min":.49,"roughness_scale":1.12}])
static func bow(root:Node3D,c:Dictionary,profile:String)->void:
 var h=p(c,"axle_height",.88);var offset=p(c,"riser_offset",.12);var split=p(c,"limb_spacing",.040);var grip_y=p(c,"grip_position",.48)*h
 var seed_value=int(c.get("seed",731));var shoulder=.015*sin(seed_value*.713)
 var low=h*.22;var high=h*.78
 var silhouette:float={"compact":.020,"hunting":.042,"long":.055}.get(profile,.035)
 var spine:Callable=func(t:float)->float:return offset+silhouette*sin(t*PI)+shoulder*sin(t*PI*2)
 var detail=44+int(c.get("lod",1))*16
 var outline=PackedVector2Array()
 for side in [-1.0,1.0]:
  for j in range(detail+1):
   var t=float(j if side<0 else detail-j)/detail;var y=lerpf(low,high,t)
   var neck=exp(-pow((y-grip_y)/.095,4));var width=.022-.009*neck+.010*pow(absf(sin(t*PI*2)),1.6)*sin(t*PI)
   outline.append(Vector2(spine.call(t)+side*width,y))
 var main=B.part(root,Smooth.smooth_curves(G.profile(outline,.030,.004),45.0),"ContouredRiserSpine",c,"riser","aluminum_alloy")
 main.set_meta("surface_finish_settings",[{"zone":"machined_riser","albedo_scale":.84,"roughness_min":.46,"roughness_scale":1.12,"normal_scale_multiplier":.90}])
 # Broad machined webs with planar cheeks, not paired polished tubular horns.
 for region in [[low,grip_y-.075],[grip_y+.075,high]]:
  var web=PackedVector2Array();var web_steps=38+int(c.get("lod",1))*14
  for side in [-1.0,1.0]:
   for j in range(web_steps+1):
    var t=float(j if side<0 else web_steps-j)/web_steps;var y=lerpf(region[0],region[1],t)
    var center_x=spine.call((y-low)/(high-low))+minf(.061,(region[1]-region[0])*.32)*sin(t*PI)
    var width=.008+.009*pow(sin(t*PI),2)
    web.append(Vector2(center_x+side*width,y))
  var window=B.part(root,Smooth.smooth_curves(G.profile(web,.023,.003),45.0),"OpenRiserWindow"+str(region[0]),c,"riser","aluminum_alloy")
  window.set_meta("surface_finish_settings",[{"zone":"machined_riser","albedo_scale":.84,"roughness_min":.46,"roughness_scale":1.12,"normal_scale_multiplier":.90}])
 var grip=[]
 for j in range(13):
  var t=float(j)/12;grip.append(Vector3(grip_y-.07+t*.14,.017+.003*sin(t*PI),.016+.002*sin(t*PI)))
 B.part(root,B.warp_mesh(G.loft(grip,16,0,0,0,2.8),func(v:Vector3)->Vector3:return v+Vector3(spine.call((v.y-low)/(high-low))-.003,0,0)),"ContouredGripPanels",c,"grip","natural_rubber")
 var cam_id="cam_compact" if profile=="compact" else "cam_hunting";var radius=.050 if profile=="compact" else .061
 for upper in [false,true]:
  var inner=high if upper else low;var outer=h if upper else 0.0;var anchor_x=spine.call(1 if upper else 0)
  var pocket=B.part(root,G.profile(PackedVector2Array([Vector2(-.025,-.016),Vector2(.015,-.023),Vector2(.029,-.008),Vector2(.022,.018),Vector2(-.019,.022),Vector2(-.028,.008)]),split+.026,.003),"SeatedLimbPocket"+str(upper),c,"riser","aluminum_alloy");pocket.position=Vector3(anchor_x,inner,0)
  for side in [-1.0,1.0]:
   var rows=[]
   for j in range(25):
    var t=float(j)/24;rows.append(Vector3(lerpf(inner,outer,t),.0065*(1-.35*t),.010))
   # Bottom limb rows descend: loft requires ascending longitudinal rows.
   if not upper:rows.reverse()
   var limb=B.part(root,B.warp_mesh(G.loft(rows,12,0,0,0,3.2),func(v:Vector3)->Vector3:
    var t=(v.y-inner)/(outer-inner);return Vector3(v.x+lerpf(anchor_x,0.0,t)+.025*sin(t*PI),v.y,v.z+side*split*.5)),"SplitCompositeLimb"+str(upper)+str(side),c,"limbs","carbon_fiber_composite")
  var axle=B.part(root,G.tube([Vector3(0,outer,-split*.65),Vector3(0,outer,split*.65)],.0045,10),"CamAxle"+str(upper),c,"cam_modules","aluminum_alloy")
  var cam=module(root,c,cam_id,"AuthoredCam"+str(upper),"cam_modules","aluminum_alloy");cam.position=Vector3(0,outer,0);cam.set_meta("moving",true);cam.set_meta("hinge_axis","Z")
  B.contact(root,"cam_axle_"+str(upper),Vector3(0,outer,split*.5),"CamAxle"+str(upper),.006)
  if enabled(c,"cam_guards",false):
   var arc=[]
   for j in range(25):
    var a=PI*float(j)/24+(0 if upper else PI);arc.append(Vector3(cos(a)*(radius+.010),outer+sin(a)*(radius+.010),.016))
   B.part(root,G.tube(arc,.003,8),"ProtectiveCamGuard"+str(upper),c,"cam_guards","aluminum_alloy")
   for side in [-1.0,1.0]:B.part(root,G.tube([Vector3(side*(radius+.010),outer,.016),Vector3(0,outer,split*.5)],.0025,6),"GuardBracket"+str(upper)+str(side),c,"cam_guards","aluminum_alloy")
 B.part(root,G.tube([Vector3(-radius,0,0),Vector3(-radius,h,0)],.0015,8),"Bowstring",c,"string","synthetic_rope")
 for side in [-1.0,1.0]:B.part(root,G.tube([Vector3(radius*.8,0,side*.006),Vector3(radius*.8,h,-side*.006)],.0011,6),"ControlCable"+str(side),c,"string","synthetic_rope")
 B.contact(root,"string_lower",Vector3(-radius,0,0),"AuthoredCamfalse/RoundedOuterRim",.002);B.contact(root,"string_upper",Vector3(-radius,h,0),"AuthoredCamtrue/RoundedOuterRim",.002)
 Accessories.apply(root,c,true,Vector3(spine.call((grip_y-low)/(high-low)),grip_y,0),true)
static func crossbow(root:Node3D,c:Dictionary,profile:String)->void:
 var length=p(c,"length",.78);var span=p(c,"limb_span",.56);var top=.16;var front=length*.83;var thick=p(c,"chassis_width",.052)
 var rows=[];var detail=42+int(c.get("lod",1))*16
 for j in range(detail+1):
  var t=float(j)/detail;var butt=1-smoothstep(.10,.35,t);var shoulder=exp(-pow((t-.23)*11,2));var fore=exp(-pow((t-.65)*8,2));rows.append(Vector3(t*length,thick*(.39+.15*butt+.08*shoulder+.07*fore),.017+.034*butt+.008*fore))
 var stock=Smooth.smooth_curves(B.reverse_faces(B.warp_mesh(G.loft(rows,36,0,0,0,3.1),func(v:Vector3)->Vector3:return Vector3(v.x,top-.030+v.z,v.y))),42.0)
 B.part(root,stock,"ShapedChassis",c,"chassis","hard_polymer",length*thick*.03)
 # Distinct shouldered grip and open triangular stock strut, not a featureless flat plank.
 var grip=B.part(root,B.warp_mesh(G.loft([Vector3(0,.021,.024),Vector3(.06,.017,.022),Vector3(.115,.018,.025)],16,0,0,0,2.7),func(v:Vector3)->Vector3:return Vector3(v.x,top-.125+v.y,length*.43+.28*v.y+v.z)),"PistolGrip",c,"grip","natural_rubber")
 var strut_outline:=PackedVector2Array([Vector2(length*.04,top-.044),Vector2(length*.085,top-.092),Vector2(length*.14,top-.108),Vector2(length*.32,top-.118),Vector2(length*.39,top-.070),Vector2(length*.39,top-.037),Vector2(length*.30,top-.088),Vector2(length*.14,top-.079),Vector2(length*.085,top-.045)])
 var strut=B.part(root,B.reverse_faces(B.warp_mesh(G.profile(strut_outline,thick*.72,.006),func(v:Vector3)->Vector3:return Vector3(v.z,v.y,v.x))),"OpenStockStrut",c,"chassis","hard_polymer")
 var nose=B.part(root,G.profile(PackedVector2Array([Vector2(-.050,-.014),Vector2(.050,-.014),Vector2(.045,.010),Vector2(.018,.025),Vector2(-.018,.025),Vector2(-.045,.010)]),.055,.004),"LimbBridge",c,"chassis","aluminum_alloy");nose.position=Vector3(0,top,front)
 var cam_id="cam_compact" if profile=="compact" else "cam_hunting";var radius=.050 if profile=="compact" else .061
 for side in [-1.0,1.0]:
  for rail in [-1.0,1.0]:
   var rr=[]
   for j in range(25):
    var t=float(j)/24;rr.append(Vector3(t,.0055,.010))
   # Build a monotonic span loft; rotation has positive determinant.
   var limb=B.part(root,B.warp_mesh(G.loft(rr,12,0,0,0,3.2),func(v:Vector3)->Vector3:
    var t=v.y;return Vector3(side*(.035+t*(span*.5-.035)),top-v.x,front-.13*t+.020*sin(t*PI)+v.z+rail*.018)),"SplitProd"+str(side)+str(rail),c,"limbs","carbon_fiber_composite")
   if side<0:limb.mesh=B.reverse_faces(limb.mesh)
  var cam=module(root,c,cam_id,"AuthoredCamLeft" if side<0 else "AuthoredCamRight","cam_modules","aluminum_alloy");cam.rotation.x=PI*.5;cam.position=Vector3(side*span*.5,top,front-.13)
  B.part(root,G.tube([cam.position+Vector3(0,-.025,0),cam.position+Vector3(0,.025,0)],.004,10),"CamAxle"+str(side),c,"cam_modules","aluminum_alloy")
 var release=module(root,c,"release_exterior","ReleaseAssembly","release_assembly","steel");release.position=Vector3(0,top-.006,length*.46)
 B.part(root,G.tube([Vector3(-span*.5,top,front-.13-radius),Vector3(span*.5,top,front-.13-radius)],.0015,8),"String",c,"string","synthetic_rope")
 B.part(root,G.tube([Vector3(-span*.5,top-.009,front-.13+radius*.8),Vector3(span*.5,top-.009,front-.13+radius*.8)],.0012,6),"Cable",c,"string","synthetic_rope")
 if enabled(c,"foregrip",true):
  var fg=B.part(root,G.rounded_box(Vector3(thick*.90,.034,length*.17),.010),"Foregrip",c,"foregrip","natural_rubber");fg.position=Vector3(0,top-.060,length*.65)
 if enabled(c,"stock_padding",true):
  var pad=B.part(root,G.rounded_box(Vector3(thick*1.25,.105,.018),.012),"ButtPad",c,"stock_padding","natural_rubber");pad.position=Vector3(0,top-.028,-.004)
 B.contact(root,"left_string",Vector3(-span*.5,top,front-.13-radius),"AuthoredCamLeft/RoundedOuterRim",.003);B.contact(root,"right_string",Vector3(span*.5,top,front-.13-radius),"AuthoredCamRight/RoundedOuterRim",.003)

 Accessories.reload_component(root,c,Vector3(thick*.56,top-.028,length*.48))
 Accessories.apply(root,c,false,Vector3(0,top,length*.50),true)
