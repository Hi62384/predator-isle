extends RefCounted
## Removable exterior accessories. Feed modules are visual-only original assemblies.
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/generation/ProceduralGeometry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
static func volume(mesh:Mesh)->float:
 var value=0.0
 for surface in mesh.get_surface_count():
  var a=mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX]
  for i in range(0,ix.size(),3):value+=v[ix[i]].dot(v[ix[i+1]].cross(v[ix[i+2]]))/6
 return absf(value)
static func part(r:Node3D,c:Dictionary,mesh:Mesh,name:String,material:String)->MeshInstance3D:
 var n=G.mesh_node(r,mesh,name,M.make(material,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1))),material);n.set_meta("attachment_part",true);n.set_meta("volume_m3",volume(mesh));return n
static func active(c:Dictionary,id:String)->bool:return bool(c.get("attachments",{}).get(id,false))
static func root_for(root:Node3D,id:String,socket:String)->Node3D:
 var group=Node3D.new();group.name=id;group.set_meta("attachment_id",id);group.set_meta("socket_id",socket);group.set_meta("removable",true);root.add_child(group);return group
static func apply(root:Node3D,c:Dictionary,bow:bool,mount:Vector3,compound:bool=false)->void:
 var sockets=[]
 var target="ContouredRiserSpine" if bow and compound else "BowStaveBody" if bow else "ShapedChassis" if compound else "ShapedStockBody"
 var contacts:Array=root.get_meta("intended_contacts",[])
 for id in ["bow_sight","crossbow_sight","bow_stabilizer","archery_quiver","arrow_feed_magazine","bolt_magazine"]:
  if active(c,id):contacts.append({"id":id+"_body_mount","point":[mount.x,mount.y,mount.z],"target_path":target,"max_gap_m":.030})
 root.set_meta("intended_contacts",contacts)
 var sight_id="bow_sight" if bow else "crossbow_sight"
 var sight_socket="compound_sight_mount" if compound else "archery_sight_mount"
 sockets.append({"id":sight_socket,"position":[mount.x,mount.y,mount.z],"compatible":[sight_id]})
 if active(c,sight_id):
  var a=root_for(root,sight_id,sight_socket);var center=mount+Vector3(-.065,.10,.018) if bow else mount+Vector3(0,.065,.035)
  part(a,c,G.tube([mount,center],.0045,8),"SeatedSightBracket","aluminum_alloy")
  var ring=part(a,c,G.pipe([Vector3(0,-.005,0),Vector3(0,.005,0)],.022,.0035,24),"SightHousing","aluminum_alloy");ring.rotation.z=PI*.5 if bow else 0;ring.rotation.x=0 if bow else PI*.5;ring.position=center
  var pin=part(a,c,G.tube([center+Vector3(0,-.019,0),center],.0013,6),"SightPin","steel")
 if bow:
  sockets.append({"id":"stabilizer_mount","position":[mount.x,mount.y-.065,mount.z],"compatible":["bow_stabilizer"]})
  if active(c,"bow_stabilizer"):
   var a=root_for(root,"bow_stabilizer","stabilizer_mount");var base=mount+Vector3(0,-.065,0)
   part(a,c,G.tube([base,base+Vector3(.24,0,0)],.007,10),"StabilizerShaft","carbon_fiber_composite")
   part(a,c,G.tube([base+Vector3(.20,0,0),base+Vector3(.27,0,0)],.016,16),"DampedEndWeight","natural_rubber")
  sockets.append({"id":"archery_quiver_mount","position":[mount.x,mount.y,mount.z],"compatible":["archery_quiver"]})
  if active(c,"archery_quiver"):
   var a=root_for(root,"archery_quiver","archery_quiver_mount");var base=mount+Vector3(0,-.17,-.09)
   part(a,c,G.pipe([base,base+Vector3(0,.37,0)],.034,.003,24),"OpenQuiverBody","leather")
   part(a,c,G.tube([base,base+Vector3(0,.008,0)],.034,24),"QuiverHeel","leather")
   for dy in [-.07,.08]:part(a,c,G.tube([mount+Vector3(0,dy,0),mount+Vector3(0,dy,-.061)],.004,8),"QuiverMount"+str(dy),"steel")
 var feed_id="arrow_feed_magazine" if bow else "bolt_magazine"
 sockets.append({"id":"projectile_feed_mount","position":[mount.x,mount.y,mount.z],"compatible":[feed_id],"visual_only":true})
 if active(c,feed_id):
  var settings:Dictionary=c.get("attachment_settings",{}).get(feed_id,{})
  var capacity=int(settings.get("capacity",4 if bow else 6));var allowed=[2,4,6] if bow else [2,6,12]
  if capacity not in allowed:return
  var file=("arrow_feed_" if bow else "bolt_feed_")+str(capacity)
  var scene=load("res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+file+".tscn") as PackedScene
  if scene==null:return
  var a=root_for(root,feed_id,"projectile_feed_mount");a.set_meta("capacity",capacity);a.set_meta("feed_simulation",false);a.set_meta("animation_clips",false)
  var model=scene.instantiate() as Node3D;model.name="AuthoredFeedModule";a.add_child(model)
  var offset=float(settings.get("mount_offset",0));model.position=mount+Vector3(-.09,.11+offset,.055) if bow else mount+Vector3(0,.034+offset,-.02)
  for n in model.find_children("*","MeshInstance3D",true,false):
   var material=str(n.get_meta("default_material","steel"));n.material_override=M.make(material,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1)));n.set_meta("material_id",material);n.set_meta("attachment_part",true);n.set_meta("volume_m3",volume(n.mesh))
  var destination=model.position+(Vector3(.19,0,0) if bow else Vector3(0,0,.14))
  if bow:
   part(a,c,G.tube([mount,destination],.007,10),"SeatedFeedMount","aluminum_alloy")
  else:
   # Broad exterior saddle/transition meets the actual stock surface and floor.
   # No internal feeding mechanism is represented.
   var support=part(a,c,G.profile(PackedVector2Array([Vector2(.025,-.032),Vector2(-.19,-.032),Vector2(-.19,.0295+offset),Vector2(.005,.0295+offset)]),.036,.0015),"SeatedFeedMount","aluminum_alloy")
   support.rotation.y=PI*.5;support.position=mount
   var saddle=part(a,c,G.rounded_box(Vector3(.052,.014,.12),.003),"HousingMountingSaddle","hard_polymer");saddle.position=mount+Vector3(0,-.024,.065)
 root.set_meta("sockets",sockets)
static func reload_component(root:Node3D,c:Dictionary,mount:Vector3)->void:
 var options:Dictionary=c.get("optional_components",{});var id="lever_reload" if options.get("lever_reload",false) else "crank_reload" if options.get("crank_reload",false) else ""
 if id.is_empty():return
 var scene=load("res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+id+"_exterior.tscn") as PackedScene
 if scene==null:return
 var component=scene.instantiate() as Node3D;component.name="LeverReloadComponent" if id=="lever_reload" else "CrankReloadComponent";component.position=mount;component.set_meta("component_id",id);root.add_child(component)
 var material=str(c.get("materials",{}).get(id,"steel"))
 for n in component.find_children("*","MeshInstance3D",true,false):
  n.material_override=M.make(material,float(c.get("condition",1)),int(c.get("seed",731)),float(c.get("quality",1)));n.set_meta("component_id",id);n.set_meta("material_id",material);n.set_meta("volume_m3",volume(n.mesh))

static func modules_available(c:Dictionary)->bool:
 for id in ["lever_reload","crank_reload"]:
  if c.get("optional_components",{}).get(id,false):
   var module_path="res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+id+"_exterior.tscn"
   if not ResourceLoader.exists(module_path) or not load(module_path) is PackedScene:return false
 for id in ["arrow_feed_magazine","bolt_magazine"]:
  if active(c,id):
   var bow=id=="arrow_feed_magazine";var capacity=int(c.get("attachment_settings",{}).get(id,{}).get("capacity",4 if bow else 6))
   var path="res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/"+("arrow_feed_" if bow else "bolt_feed_")+str(capacity)+".tscn"
   if not ResourceLoader.exists(path) or not load(path) is PackedScene:return false
 return true
