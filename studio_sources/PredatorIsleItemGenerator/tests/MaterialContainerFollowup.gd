extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_followup_exports")
 var cases=[]
 for profile in ["primitive","sinew","insect_silk","synthetic","cable"]:cases.append(["rope_cordage",profile])
 cases.append_array([["backpack_bag","small_backpack"],["water_container","waterskin"],["water_container","bottle"],["water_container","jug"],["cooking_vessel","bowl"]])
 var records=[]
 for pair in cases:
  var cfg=R.default_config(pair[0],pair[1]);var generated=G.generate(cfg)
  if generated.get("root")==null:errors.append([pair,generated]);continue
  var material_ids=[]
  for node in generated.root.find_children("*","MeshInstance3D",true,false):
   var mat=node.get_active_material(0)
   if mat is StandardMaterial3D:material_ids.append({"node":str(node.name),"component":node.get_meta("component_id",""),"material":mat.get_meta("material_id",""),"roughness":mat.roughness})
  if pair[1]=="waterskin":
   if cfg.components.vessel.material_id!="leather":errors.append("waterskin default not leather")
   var found=false
   for row in material_ids:
    if row.node=="HollowVessel":
     found=true
     if row.material!="leather":errors.append(["waterskin actual material",row])
   if not found:errors.append("waterskin actual vessel missing")
  var result=E.export_mesh(generated.root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_followup_exports/"+pair[1]+".glb")
  if result.has("error"):errors.append(result)
  records.append({"family":pair[0],"profile":pair[1],"config":cfg,"materials":material_ids});generated.root.free()
 if M.make("stainless_steel",1,731,1).roughness<.38:errors.append("stainless default too mirrored")
 var maps={}
 for id in ["sinew_cord","insect_silk_rope","synthetic_rope","steel_cable"]:
  var mat=M.make(id,1,731,1);var digest=mat.albedo_texture.get_image().get_data().hex_encode().sha256_text()
  if maps.has(digest):errors.append(["identical cord maps",id,maps[digest]])
  maps[digest]=id
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/material_container_followup.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"\t"));print("MATERIAL_CONTAINER_FOLLOWUP errors=",errors);quit(0 if errors.is_empty() else 1)
