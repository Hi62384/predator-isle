extends RefCounted
## Actual individually authored exterior modules. No marker-only geometry or
## unimplemented electronics controls are presented as working components.
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
const LIGHTS=["flashlight","headlamp","lantern","floodlight","defensive"]
const DEVICES=["radio","motion_alarm","mineral_scanner","crystal_detector","crystal_beacon","portable_research"]
static func supports(id:String)->bool:return id in ["powered_light_profile_backend","electronic_device_profile_backend"]
static func generate(bp:Dictionary,c:Dictionary)->Node3D:
 var profile=str(c.get("profile_id",""));var light=str(bp.id)=="powered_light_profile_backend"
 if not supports(str(bp.id)) or not profile in (LIGHTS if light else DEVICES):return null
 var path="res://studio_sources/PredatorIsleItemGenerator/assets/modules/devices/"+profile+".glb"
 if not ResourceLoader.exists(path):return null
 var r=P.generate({"id":profile,"asset_path":path},c)
 if r==null:return null
 var scale_value=float(c.get("parameters",{}).get("size",1.0));r.scale=Vector3.ONE*scale_value
 var assemblies={};var sockets:Array=r.get_meta("sockets",[]);var contacts=[];var socket_points={};var all_nodes=r.find_children("*","MeshInstance3D",true,false)
 for n:MeshInstance3D in all_nodes:
  var extra=n.get_meta("extras",{});var role=str(extra.get("device_role","housing"));n.set_meta("component_id",role);n.set_meta("uv_units","metres")
  if str(n.name).to_lower().contains("antenna socket") or str(n.name).to_lower().contains("strap lug"):
   var tr:Transform3D=n.transform;var parent=n.get_parent()
   while parent!=r and parent is Node3D:tr=parent.transform*tr;parent=parent.get_parent()
   if not socket_points.has(role):socket_points[role]=tr*n.mesh.get_aabb().get_center()
  if c.get("optional_components",{}).has(role) and not c.optional_components[role]:
   n.get_parent().remove_child(n);n.free();continue
  if role in ["antenna","head_strap"] and not bool(c.get("attachments",{}).get("device_"+role,false)):
   n.get_parent().remove_child(n);n.free();continue
  if not assemblies.has(role):assemblies[role]=[]
  assemblies[role].append(str(r.get_path_to(n)))
  var selected=str(c.get("materials",{}).get(role,""));var originals=[]
  for i in n.mesh.get_surface_count():
   var mat:Material=n.get_active_material(i)
   if not mat is StandardMaterial3D:continue
   var source_name=str(mat.get_meta("authored_source_material",mat.resource_name)).to_lower()
   var apply_selected=false
   if role=="housing":apply_selected=source_name.contains("anodized") or source_name.contains("polymer") or source_name.contains("satin") or source_name.contains("optical rim coating")
   elif role in ["power","functional_module"] and source_name.contains("crystal"):apply_selected=true
   elif role=="lens" and selected in ["glass","tempered_glass"]:
    mat=mat.duplicate();mat.roughness=.1 if selected=="glass" else .16;n.set_surface_override_material(i,mat)
   if apply_selected and not selected.is_empty():
    mat=M.make(selected,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1))).duplicate();n.set_surface_override_material(i,mat);n.set_meta("material_id",selected)
   if role=="housing" and source_name.contains("optical rim coating") and not selected.is_empty():
    mat=mat.duplicate();mat.roughness=maxf(mat.roughness,.43);mat.metallic_specular=.35;mat.albedo_color=mat.albedo_color.darkened(.35);mat.set_meta("custom_surface",true);n.set_surface_override_material(i,mat)
   if source_name.contains("crystal") and selected.begins_with("crystal_"):
    var palette={"crystal_prismatic":Color(.55,.67,.70,.80),"crystal_red":Color(.47,.17,.12,.84),"crystal_blue":Color(.16,.36,.55,.81),"crystal_green":Color(.20,.40,.29,.83),"crystal_yellow":Color(.57,.43,.19,.84),"crystal_purple":Color(.37,.23,.48,.82)}
    mat=mat.duplicate();mat.albedo_color=palette.get(selected,Color(.55,.67,.70,.80));mat.albedo_texture=null;mat.normal_enabled=false;mat.normal_texture=null;mat.roughness_texture=null;mat.metallic=0;mat.roughness=.18+.18*(1.0-float(c.get("condition",1)));mat.metallic_specular=.65;mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_DEPTH_PRE_PASS;mat.emission_enabled=false
    mat.set_meta("custom_surface",true);n.set_surface_override_material(i,mat)
   if (role in ["emitter","secondary_emitter"] and (source_name.contains("led") or source_name.contains("lens"))) or (light and role=="lens" and mat.transparency==BaseMaterial3D.TRANSPARENCY_DISABLED):
    mat=mat.duplicate();mat.emission_enabled=true;mat.emission=Color(.78,.72,.51);mat.emission_energy_multiplier=float(c.get("parameters",{}).get("glow",.12));n.set_surface_override_material(i,mat)
   originals.append(mat)
  n.set_meta("_studio_material_refs",originals)
 # Optional hardware is actual seated exterior geometry with a compatible mount.
 for node in r.find_children("*","MeshInstance3D",true,false):
  var extra=node.get_meta("extras",{})
  if not extra.has("contact_target"):continue
  for candidate in r.find_children("*","MeshInstance3D",true,false):
   if str(candidate.get_meta("extras",{}).get("original_part_name",""))==str(extra.contact_target):
    contacts.append({"id":str(node.name)+" seated contact","point":extra.contact_point,"target_path":str(r.get_path_to(candidate)),"max_gap_m":.003})
 for id in ["antenna","head_strap"]:
  if (id=="antenna" and profile=="radio") or (id=="head_strap" and profile=="headlamp"):
   var point:Vector3=socket_points.get(id,Vector3.ZERO)
   sockets.append({"id":id,"category":id,"position":[point.x,point.y,point.z],"rotation":[0,0,0],"max_size":1.0,"max_weight":.5,"interface":"authored fitted assembly; original per-part transforms preserved"})
 var largest:MeshInstance3D=null;var box=AABB();var volume=-1.0
 for node in r.find_children("*","MeshInstance3D",true,false):
  if str(node.get_meta("component_id",""))!="housing":continue
  var tr:Transform3D=node.transform;var parent=node.get_parent()
  while parent!=r and parent is Node3D:tr=parent.transform*tr;parent=parent.get_parent()
  var bounds:AABB=tr*node.mesh.get_aabb()
  if bounds.get_volume()>volume:largest=node;box=bounds;volume=bounds.get_volume()
 if largest!=null:
  var mount_point=_rear_surface(largest,r,box)
  sockets.append({"id":"mount","category":"mount","position":[mount_point.x,mount_point.y,mount_point.z],"rotation":[0,0,0],"max_size":box.size.x*.5,"max_weight":1.0})
 if largest!=null and bool(c.get("attachments",{}).get("device_mount",false)):
  var center=_rear_surface(largest,r,box);var rear=center.z
  var mount=G.mesh_node(r,G.rounded_box(Vector3(box.size.x*.45,minf(.035,box.size.y*.5),.008),.001),"Mounted rear bracket",M.make("steel"),"steel")
  mount.position=Vector3(center.x,center.y,rear-.003);mount.set_meta("component_id","mount")
  assemblies["mount"]=[str(mount.name)]
  contacts.append({"id":"rear mount seating","point":[center.x,center.y,rear],"target_path":str(r.get_path_to(largest)),"max_gap_m":.001})
 r.set_meta("intended_contacts",contacts)
 r.set_meta("assemblies",assemblies);r.set_meta("complete",true);r.set_meta("sockets",sockets)
 r.set_meta("seed_behavior","Fixed engineered exterior; seed varies material wear only, never internal mechanisms.")
 r.set_meta("warnings",["Original authored exterior assembly. Housing material families share compatible engineered shell geometry. Size scales the complete assembly; no unsupported emitter counts or electrical claims.","Crystal appearance is configurable fictional game art, not an assigned canonical power."])
 return G.finish(r)

static func _rear_surface(node:MeshInstance3D,root:Node3D,box:AABB)->Vector3:
 var tr:Transform3D=node.transform;var parent=node.get_parent()
 while parent!=root and parent is Node3D:tr=parent.transform*tr;parent=parent.get_parent()
 var start=box.get_center();start.z=box.position.z-.01
 var end=box.get_center();var closest=end;var distance=INF
 for surface in node.mesh.get_surface_count():
  var a=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
  if ix.is_empty():
   for index in v.size():ix.append(index)
  for j in range(0,ix.size(),3):
   var a0=tr*v[ix[j]];var b0=tr*v[ix[j+1]];var c0=tr*v[ix[j+2]]
   var normal=(b0-a0).cross(c0-a0).normalized();var direction=end-start;var denominator=normal.dot(direction)
   if absf(denominator)<1e-12:continue
   var t=normal.dot(a0-start)/denominator
   if t<0 or t>1:continue
   var hit=start+direction*t
   if (b0-a0).cross(hit-a0).dot(normal)<-1e-10 or (c0-b0).cross(hit-b0).dot(normal)<-1e-10 or (a0-c0).cross(hit-c0).dot(normal)<-1e-10:continue
   if start.distance_squared_to(hit)<distance:
    closest=hit;distance=start.distance_squared_to(hit)
 return closest
