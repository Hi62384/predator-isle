extends SceneTree
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ContainerFamilyProfiles.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const Export=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 var families=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/container_family_profiles.json")).families
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/container_exports")
 var manifest=[]
 for family in families:
  for profile in families[family]:
   var c={"profile_id":profile.id,"parameters":{},"materials":{},"optional_components":{},"attachments":{},"seed":731,"quality":.85,"condition":.92,"lod":1}
   for spec in profile.parameters:c.parameters[spec.id]=spec.default
   for component in profile.components:
    c.materials[component.backend_material]=component.default_material
    if not component.required:c.optional_components[component.id]=component.enabled_default
   for component in profile.components:
    if component.has("material_source"):c.materials[component.backend_material]=c.materials[component.material_source]
   var root=S.generate({"id":profile.backend_id},c);M.apply_workmanship(root,c)
   var path="res://studio_sources/PredatorIsleItemGenerator/reports/revision/container_exports/"+profile.id+".glb";var result=Export.export_mesh(root,path)
   manifest.append({"profile":profile.id,"file":path,"capacity_litres":root.get_meta("capacity_litres",0),"pipeline":"ContainerFamilyProfiles.generate + actual MaterialLibrary postpass"});root.free()
   if result.has("error"):push_error(str(result));quit(1);return
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/container_exports/manifest.json",FileAccess.WRITE);f.store_string(JSON.stringify(manifest,"\t"))
 print("CONTAINER_VISUAL_EXPORT_COMPLETE");quit()
