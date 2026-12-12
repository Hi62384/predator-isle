extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/GenerationBackend.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 var data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/blade_axe_profiles.json"));var failed=false
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/blade_realism_exports")
 for name in ["knife","machete","longsword","stone_knife"]:
  for profile in data.blade_weapon:
   if profile.id!=("knife" if name=="stone_knife" else name):continue
   var cfg=R.default_config(profile.backend_id);cfg.profile_id=profile.id;cfg.parameters={};cfg.materials={"head":"flint" if name=="stone_knife" else "steel","handle":"hardwood","fittings":"leather" if name=="stone_knife" else "steel","wrap":"leather"};cfg.optional_components={};cfg.attachments={};cfg.lod=1
   for spec in profile.parameters:cfg.parameters[spec.id]=spec.default
   for c in profile.components:
    if not c.required:cfg.optional_components[c.id]=c.enabled_default
   var output=P.generate(cfg,R.get_blueprint(profile.backend_id));var root=output.root
   if root==null or output.status!="ready":failed=true;print(output.validation);continue
   var blade=root.get_node("ProfileBlade")
   if name!="stone_knife" and str(blade.get_active_material(0).get_meta("finish_zone",""))!="ground_blade":failed=true;print("Missing public blade finish ",name)
   var result=E.export_mesh(root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/blade_realism_exports/"+name+".glb");root.free()
   if result.has("error"):failed=true;print(result)
 print("BLADE_REALISM_EXPORT_COMPLETE");quit(1 if failed else 0)
