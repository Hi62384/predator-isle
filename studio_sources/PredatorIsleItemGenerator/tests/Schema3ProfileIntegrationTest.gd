extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[];var records=[]
func _init():call_deferred("run")
func run():
 var families=["blade_weapon","axe","pickaxe","hammer_club","digging_tool","spear_staff","shield","armor_cloth_padded","armor_leather","armor_bone_chitin","armor_rigid_plated","armor_technical_protection"]
 for family in families:
  for p in R.profiles(family):
   var cfg=R.default_config(family,p.id);var result=G.generate(cfg)
   if result.root==null or result.status!="ready":errors.append([family,p.id,result.status,result.validation])
   records.append({"family":family,"profile":p.id,"status":result.status,"triangles":result.triangles})
   if result.root!=null:result.root.free()
 for profile in R.profiles("spear_staff"):
  for enabled in [false,true]:
   var cfg=R.default_config("spear_staff",profile.id);cfg.components.point.enabled=enabled
   var result=G.generate(cfg)
   if result.root==null or result.status!="ready":errors.append(["conditional point",profile.id,enabled,result.validation])
   elif result.root.has_meta("assemblies"):
    var assembly=result.root.get_meta("assemblies")
    if assembly.has("point")!=enabled or assembly.has("connection")!=enabled:errors.append(["point assembly mismatch",profile.id,enabled])
   if result.root!=null:result.root.free()
 var inactive=R.default_config("spear_staff","staff");inactive.components.point.enabled=false
 if G.design_plan(inactive).backend.active_component_materials.has("connection"):errors.append("Inactive staff connection contributes stats")
 inactive.components.point.enabled=true;inactive.components.connection.enabled=false
 if G.validate(inactive).valid:errors.append("Point without required connection accepted")
 var bare=R.default_config("axe","felling");bare.components.connection.material_id="steel"
 var base=G.generate(bare);var dressed=bare.duplicate(true);dressed.attachments.carrying_loop=true;var dressed_result=G.generate(dressed)
 if base.root==null or dressed_result.root==null:errors.append("Attachment mass fixture failed generation")
 else:
  var delta=float(S._component_volumes(dressed_result.root,1000).mass)-float(S._component_volumes(base.root,1000).mass)
  var mass=0.0;var count=0
  for child in dressed_result.root.find_children("*","MeshInstance3D",true,false):
   if "Lanyard" in str(child.name):
    count+=1;mass+=float(S._component_volumes(child,1000).mass)
    if child.get_meta("material_id","")!="leather":errors.append("Metal connection did not select leather loop")
  if count!=2 or mass<=0 or absf(delta-mass)>.000001:errors.append(["Rendered attachment mass mismatch",count,delta,mass])
 if base.root!=null:base.root.free()
 if dressed_result.root!=null:dressed_result.root.free()
 var attachments=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/attachments.json"));var by_id={}
 for a in attachments:by_id[a.id]=a
 for family in families:
  for p in R.profiles(family):
   if p.get("visually_verified",false):errors.append("Premature visual approval: "+family+"/"+p.id)
   for a in p.attachments:
    if a.available and (not by_id.has(a.id) or by_id[a.id].visual_model==null):errors.append("Missing available attachment model "+a.id)
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_profile_integration.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":records,"errors":errors},"\t"));print("SCHEMA3_PROFILE_INTEGRATION ",records.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
