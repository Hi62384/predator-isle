extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const I=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
var errors=[];var records=[]
func _init():call_deferred("run")
func run():
 var count=0
 for family in ["storage_container","water_container","cooking_vessel"]:
  for p in R.profiles(family):
   count+=1
   for component in p.components:
    if component.has("material_source"):continue
    for material in component.materials:
     var option=R.default_config(family,p.id);option.components[component.id].material_id=material;option.components[component.id].enabled=true
     var check=I.validate(option)
     if not check.valid:errors.append([family,p.id,component.id,material,"public option validation",check.errors])
   for equipped in [false,true]:
    var config=R.default_config(family,p.id);config.quality=.85;config.condition=.92
    if equipped:
     for component in p.components:
      if not component.required:config.components[component.id].enabled=true
    var result=I.generate(config)
    if result.root==null:errors.append([family,p.id,equipped,result.status,result.validation]);continue
    var root=result.root;var contacts=C.validate(root)
    if not contacts.passed:errors.append([family,p.id,equipped,"contacts",contacts.failures])
    if not root.get_meta("complete",false):errors.append([family,p.id,"incomplete"])
    if float(root.get_meta("capacity_litres",0))<=0:errors.append([family,p.id,"capacity missing"])
    if not equipped:
     var ex=E.export_mesh(root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/container_exports/"+p.id+".glb")
     if ex.has("error"):errors.append([family,p.id,"export",ex])
    records.append({"family":family,"profile":p.id,"equipped":equipped,"triangles":result.triangles,"generation_ms":result.generation_ms,"capacity_litres":root.get_meta("capacity_litres",0)})
    root.free()
   for a in p.attachments:
    if a.get("available",false):continue
    var invalid=R.default_config(family,p.id);invalid.attachments[a.id]=true
    if I.validate(invalid).valid:errors.append([family,p.id,"unavailable accessory accepted",a.id])
 if count!=17:errors.append(["profile count",count])
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/container_public_integration.json",FileAccess.WRITE);f.store_string(JSON.stringify({"profiles":count,"records":records,"errors":errors,"pipeline":"Public ItemGenerator schema3 -> MeshExporter"},"\t"))
 print("CONTAINER_PUBLIC ",count," errors ",errors);quit(0 if errors.is_empty() else 1)
